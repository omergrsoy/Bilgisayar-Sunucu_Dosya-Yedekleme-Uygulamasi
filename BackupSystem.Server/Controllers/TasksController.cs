using BackupSystem.Server.Data;
using BackupSystem.Server.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace BackupSystem.Server.Controllers
{
    [Authorize]
    public class TasksController : Controller
    {
        private readonly AppDbContext _context;
        private readonly UserManager<IdentityUser> _userManager;

        public TasksController(AppDbContext context, UserManager<IdentityUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // GELİŞMİŞ FİLTRELEME İLE GÜNCELLENEN INDEX METODU
        public async Task<IActionResult> Index(string searchMachine, string searchUser)
        {
            var user = await _userManager.GetUserAsync(User);
            bool isAdmin = await _userManager.IsInRoleAsync(user, "Admin");

            var query = _context.Machines.Include(m => m.Backups).AsQueryable();

            if (!isAdmin)
            {
                query = query.Where(m => m.UserId == user.Id);
            }

            // Makine Adı Filtresi
            if (!string.IsNullOrEmpty(searchMachine))
                query = query.Where(m => m.Name.Contains(searchMachine));

            // Kullanıcı ve Rol Eşleştirmesi (Arayüzde rozetler için)
            var users = _userManager.Users.ToList();
            var userDict = new Dictionary<string, (string Username, string Role)>();

            foreach (var u in users)
            {
                var roles = await _userManager.GetRolesAsync(u);
                userDict[u.Id] = (u.UserName, roles.FirstOrDefault() ?? "Kullanıcı");
            }

            // Kullanıcı Adı Filtresi
            if (!string.IsNullOrEmpty(searchUser))
            {
                var matchingUserIds = userDict
                    .Where(kvp => kvp.Value.Username.Contains(searchUser, System.StringComparison.OrdinalIgnoreCase))
                    .Select(kvp => kvp.Key).ToList();
                query = query.Where(m => matchingUserIds.Contains(m.UserId));
            }

            ViewBag.SearchMachine = searchMachine;
            ViewBag.SearchUser = searchUser;
            ViewBag.UserDict = userDict;

            var machines = await query.ToListAsync();
            return View(machines);
        }

        // Görev Düzenleme Sayfasını Getir
        public async Task<IActionResult> Edit(int id)
        {
            var machine = await _context.Machines.FindAsync(id);
            if (machine == null) return NotFound();

            string? driveLetter = System.IO.Path.GetPathRoot(System.IO.Directory.GetCurrentDirectory());
            System.IO.DriveInfo drive = new System.IO.DriveInfo(driveLetter); // satır içi ( tek satırlık ) using komutu
            ViewBag.FreeSpaceGB = drive.IsReady ? System.Math.Round(drive.AvailableFreeSpace / (1024.0 * 1024 * 1024), 1) : 500;

            return View(machine);
        }

        // Görev Düzenleme İşlemini Kaydet
        [HttpPost]
        public async Task<IActionResult> Edit(int id, Machine machine)
        {
            if (id != machine.Id) return NotFound();
            ModelState.Remove("Backups");

            if (ModelState.IsValid)
            {
                var existingMachine = await _context.Machines.AsNoTracking().FirstOrDefaultAsync(m => m.Id == id);
                if (existingMachine != null)
                {
                    machine.LastHeartbeat = existingMachine.LastHeartbeat;
                    machine.UserId = existingMachine.UserId; // Sahibini değiştirilmekten koru
                }

                _context.Machines.Update(machine);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }

            // Hata olursa kotayı tekrar hesapla
            string? driveLetter = System.IO.Path.GetPathRoot(System.IO.Directory.GetCurrentDirectory());
            System.IO.DriveInfo drive = new System.IO.DriveInfo(driveLetter);
            ViewBag.FreeSpaceGB = drive.IsReady ? System.Math.Round(drive.AvailableFreeSpace / (1024.0 * 1024 * 1024), 1) : 500;

            return View(machine);
        }
    }
}