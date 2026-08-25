using BackupSystem.Server.Data;
using BackupSystem.Server.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading.Tasks;
using System.IO;

namespace BackupSystem.Server.Controllers
{
    [Authorize]
    public class MachinesController : Controller
    {
        private readonly AppDbContext _context;
        private readonly UserManager<IdentityUser> _userManager;
        public MachinesController(AppDbContext context, UserManager<IdentityUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }
        public async Task<IActionResult> Index(string searchName, string osFilter, string statusFilter)
        {
            var user = await _userManager.GetUserAsync(User);
            bool isAdmin = await _userManager.IsInRoleAsync(user, "Admin");

            var query = _context.Machines.Include(m => m.Backups).AsQueryable();

            if (!isAdmin) query = query.Where(m => m.UserId == user.Id);

            if (!string.IsNullOrEmpty(searchName)) 
                query = query.Where(m => m.Name.Contains(searchName));

            if (!string.IsNullOrEmpty(osFilter)) 
                query = query.Where(m => m.OSType == osFilter);

            if (!string.IsNullOrEmpty(statusFilter))
            {
                var offlineLimit = DateTime.Now.AddMinutes(-5);
                if (statusFilter == "online") query = query.Where(m => m.IsActive && m.LastHeartbeat >= offlineLimit);
                else if (statusFilter == "offline") query = query.Where(m => !m.IsActive || m.LastHeartbeat < offlineLimit);
            }

            ViewBag.SearchName = searchName;
            ViewBag.OsFilter = osFilter;
            ViewBag.StatusFilter = statusFilter;

            var machines = await query.ToListAsync();

            // SUNUCUNUN (KENDİ BİLGİSAYARININ) BOŞ ALANINI HESAPLA
            string? driveLetter = Path.GetPathRoot(Directory.GetCurrentDirectory());
            DriveInfo drive = new DriveInfo(driveLetter);
            double freeSpaceGB = drive.IsReady ? Math.Round(drive.AvailableFreeSpace / (1024.0 * 1024 * 1024), 1) : 500;
            ViewBag.FreeSpaceGB = freeSpaceGB; // Arayüze gönder

            // KULLANILAN ALANLARI YEDEKLERE GÖRE DİNAMİK DOLDUR
            foreach (var m in machines)
            {
                if (m.Backups != null && m.Backups.Any())
                {
                    // Yedek boyutları MB cinsinden olduğu için 1024'e bölüp GB'a çeviriyoruz
                    double totalMB = m.Backups.Sum(b => b.FileSize);
                    m.UsedStorageGB = Math.Round(totalMB / 1024.0, 2);
                }
                else
                {
                    m.UsedStorageGB = 0;
                }
            }

            // Hesaplanan değerleri veritabanına da kaydet ki güncel kalsın
            await _context.SaveChangesAsync();

            var users = _userManager.Users.ToList();
            var userDict = new Dictionary<string, (string Username, string Role)>();
            foreach (var u in users)
            {
                var roles = await _userManager.GetRolesAsync(u);
                var role = roles.FirstOrDefault() ?? "Kullanıcı";
                userDict[u.Id] = (u.UserName, role);
            }
            ViewBag.UserDict = userDict;

            return View(machines);
        }
        public IActionResult Create()
        {
            string? driveLetter = Path.GetPathRoot(Directory.GetCurrentDirectory());
            DriveInfo drive = new DriveInfo(driveLetter);
            ViewBag.FreeSpaceGB = drive.IsReady ? Math.Round(drive.AvailableFreeSpace / (1024.0 * 1024 * 1024), 1) : 500;

            return View();
        }

        [HttpPost]
        public async Task<IActionResult> Create(Machine machine)
        {
            if (ModelState.IsValid)
            {
                var currentUser = await _userManager.GetUserAsync(User);
                machine.UserId = currentUser?.Id;

                _context.Machines.Add(machine);
                _context.SaveChanges();

                // Başarıyla eklendikten sonra listeleme (Index) sayfasına yönlendiriyoruz
                return RedirectToAction(nameof(Index));
            }
            return View(machine);
        }

        // 4. DÜZENLEME EKRANINI GETİRME
        public IActionResult Edit(int id)
        {
            var machine = _context.Machines.Find(id);
            if (machine == null)
            {
                return NotFound();
            }
            return View(machine);
        }

        // 5. DÜZENLEME İŞLEMİNİ KAYDETME
        [HttpPost]
        public IActionResult Edit(int id, Machine machine)
        {
            if (id != machine.Id) return NotFound();

            ModelState.Remove("Backups");

            if (ModelState.IsValid)
            {
                // Veritabanındaki eski kaydı bulup LastHeartbeat'i koruyoruz
                var existingMachine = _context.Machines.AsNoTracking().FirstOrDefault(m => m.Id == id);
                if (existingMachine != null)
                {
                    machine.LastHeartbeat = existingMachine.LastHeartbeat;
                }

                _context.Machines.Update(machine);
                _context.SaveChanges();
                return RedirectToAction(nameof(Index));
            }
            return View(machine);
        }

        // 6. SİLME İŞLEMİ (Doğrudan veritabanından siler ve listeye döner)
        public IActionResult Delete(int id)
        {
            var machine = _context.Machines.Find(id);
            if (machine != null)
            {
                _context.Machines.Remove(machine);
                _context.SaveChanges();
            }
            return RedirectToAction(nameof(Index));
        }

        // 7. MANUEL YEDEKLEME TETİKLEYİCİ
        public IActionResult RequestBackup(int id, string type)
        {
            var machine = _context.Machines.Find(id);
            if (machine != null)
            {
                machine.IsBackupRequested = true;
                machine.RequestedBackupType = type; // Seçilen tipi (Tam, Artımlı, Fark) kaydediyoruz
                _context.SaveChanges();
                TempData["Message"] = $"{machine.Name} makinesi için '{type}' yedekleme emri kuyruğa alındı.";
            }
            return RedirectToAction(nameof(Index));
        }

        // --- DUPLICATI TARZI DOSYA GEZGİNİ API'Sİ ---
        [HttpGet]
        public IActionResult GetLocalDirectories(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path))
                {
                    // Yol boşsa Sürücüleri (C:\, D:\ vb.) döndür
                    var drives = System.IO.DriveInfo.GetDrives()
                        .Where(d => d.IsReady)
                        .Select(d => d.Name)
                        .ToList();
                    return Json(drives);
                }
                else
                {
                    // Belirtilen yolun içindeki alt klasörleri döndür
                    var directories = System.IO.Directory.GetDirectories(path)
                        .Select(d => System.IO.Path.GetFileName(d))
                        .ToList();
                    return Json(directories);
                }
            }
            catch (UnauthorizedAccessException)
            {
                return BadRequest("Bu klasöre erişim izni yok.");
            }
            catch (Exception ex)
            {
                return BadRequest(ex.Message);
            }
        }





    }
}
