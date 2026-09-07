using BackupSystem.Server.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace BackupSystem.Server.Controllers
{
    [Authorize]
    public class BackupsController : Controller
    {
        private readonly AppDbContext _context;
        private readonly UserManager<IdentityUser> _userManager;

        public BackupsController(AppDbContext context, UserManager<IdentityUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // GELİŞMİŞ FİLTRELEME VE ROL KONTROLÜ
        public async Task<IActionResult> Index(string searchMachine, string typeFilter, string statusFilter)
        {
            var user = await _userManager.GetUserAsync(User);
            bool isAdmin = await _userManager.IsInRoleAsync(user, "Admin");

            // Tüm yedekleri ve bağlı olduğu makineleri çekiyoruz
            var query = _context.Backups.Include(b => b.Machine).AsQueryable();

            // Eğer Admin değilse, sadece KENDİ makinelerinin yedeklerini görebilsin
            if (!isAdmin)
            {
                query = query.Where(b => b.Machine.UserId == user.Id);
            }

            // FİLTRELEME İŞLEMLERİ
            if (!string.IsNullOrEmpty(searchMachine))
                query = query.Where(b => b.Machine.Name.Contains(searchMachine));

            if (!string.IsNullOrEmpty(typeFilter))
                query = query.Where(b => b.BackupType == typeFilter);

            if (!string.IsNullOrEmpty(statusFilter))
                query = query.Where(b => b.Status == statusFilter);

            // Arayüzdeki (View) inputların değerini korumak için ViewBag'e atıyoruz
            ViewBag.SearchMachine = searchMachine;
            ViewBag.TypeFilter = typeFilter;
            ViewBag.StatusFilter = statusFilter;

            // En yeniden eskiye doğru sırala ve gönder
            var backups = await query.OrderByDescending(b => b.BackupDate).ToListAsync();
            ViewBag.SystemLogs = await _context.SystemLogs
                                   .Where(l => l.LogLevel == "Success" || l.LogLevel == "Error")
                                   .ToListAsync();

            var users = _userManager.Users.ToList();
            var userDict = new Dictionary<string, (string Item1, string Item2)>();
            foreach (var u in users)
            {
                var roles = await _userManager.GetRolesAsync(u);
                userDict[u.Id] = (u.UserName, roles.FirstOrDefault() ?? "Kullanıcı");
            }
            ViewBag.UserDict = userDict;

            return View(backups);
        }
        // YEDEK DOSYASI İNDİRME METODU
        // YEDEK DOSYASI İNDİRME VE ŞİFRE ÇÖZME METODU
        // YEDEK DOSYASI İNDİRME VE ŞİFRE ÇÖZME METODU
        public IActionResult Download(int id)
        {
            var backup = _context.Backups.Find(id);
            if (backup == null) return NotFound("Yedek kaydı bulunamadı.");

            var filePath = System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), "wwwroot", "backups", backup.FileName);
            if (!System.IO.File.Exists(filePath)) return NotFound("Fiziksel dosya sunucuda bulunamadı.");

            // Agent tarafında kullandığımız şifrenin ve vektörün BİREBİR AYNISI
            byte[] key = System.Text.Encoding.UTF8.GetBytes("YedeklemeSistemiStajProjesi12345");
            byte[] iv = System.Text.Encoding.UTF8.GetBytes("1234567890123456");

            var aes = System.Security.Cryptography.Aes.Create();
            aes.Key = key;
            aes.IV = iv;

            // Dosyayı fiziksel diskten okumak için açıyoruz
            var fileStream = new System.IO.FileStream(filePath, System.IO.FileMode.Open, System.IO.FileAccess.Read);

            // Okunan şifreli veriyi anında (stream üzerinden) çözen mekanizma
            var cryptoStream = new System.Security.Cryptography.CryptoStream(fileStream, aes.CreateDecryptor(), System.Security.Cryptography.CryptoStreamMode.Read);

            // 1. Veritabanında ".enc" olarak kayıtlı ise ".enc" kısmını temizle
            string downloadName = backup.FileName.EndsWith(".enc", StringComparison.OrdinalIgnoreCase)
                ? backup.FileName.Substring(0, backup.FileName.Length - 4)
                : backup.FileName;

            // 2. KESİN ÇÖZÜM: Dosya adının sonu ".zip" ile bitmiyorsa uzantıyı zorla ekle
            if (!downloadName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                downloadName += ".zip";
            }

            // cryptoStream'i File() metoduna veriyoruz. ASP.NET Core dosya inerken şifreyi çözecektir.
            return File(cryptoStream, "application/zip", downloadName);
        }

        [HttpPost]
        public async Task<IActionResult> Delete(int id)
        {
            var backup = await _context.Backups.FindAsync(id);
            if (backup != null)
            {
                var filePath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "backups", backup.FileName);
                if (System.IO.File.Exists(filePath)) System.IO.File.Delete(filePath);

                _context.Backups.Remove(backup);
                await _context.SaveChangesAsync();
            }
            return RedirectToAction(nameof(Index));
        }

    }
}