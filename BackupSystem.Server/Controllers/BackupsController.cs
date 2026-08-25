using BackupSystem.Server.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Linq;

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

        public async Task<IActionResult> Index(string searchMachine, string searchUser, string typeFilter, string statusFilter, DateTime? startDate, DateTime? endDate)
        {
            var currentUser = await _userManager.GetUserAsync(User);
            bool isAdmin = await _userManager.IsInRoleAsync(currentUser, "Admin");

            var query = _context.Backups.Include(b => b.Machine).AsQueryable();

            // ROL KONTROLÜ: Admin değilse sadece kendi makinelerinin yedeklerini görsün
            if (!isAdmin)
            {
                query = query.Where(b => b.Machine != null && b.Machine.UserId == currentUser.Id);
            }

            // FİLTRELEME İŞLEMLERİ
            if (!string.IsNullOrEmpty(searchMachine))
                query = query.Where(b => b.Machine != null && b.Machine.Name.Contains(searchMachine));

            if (!string.IsNullOrEmpty(typeFilter))
                query = query.Where(b => b.BackupType == typeFilter);

            if (!string.IsNullOrEmpty(statusFilter))
                query = query.Where(b => b.Status == statusFilter);

            if (startDate.HasValue)
                query = query.Where(b => b.BackupDate >= startDate.Value);

            if (endDate.HasValue)
                query = query.Where(b => b.BackupDate <= endDate.Value);

            var backups = await query.OrderByDescending(b => b.BackupDate).ToListAsync();

            var users = _userManager.Users.ToList();
            var userDict = new Dictionary<string, (string Username, string Role)>();

            foreach (var u in users)
            {
                var roles = await _userManager.GetRolesAsync(u);
                var role = roles.FirstOrDefault() ?? "Kullanıcı";
                userDict[u.Id] = (u.UserName, role);
            }

            // 4. KULLANICI ADINA GÖRE FİLTRELEME
            if (!string.IsNullOrEmpty(searchUser))
            {
                var matchingUserIds = userDict
                    .Where(kvp => kvp.Value.Username.Contains(searchUser, StringComparison.OrdinalIgnoreCase))
                    .Select(kvp => kvp.Key).ToList();

                backups = backups.Where(b => b.Machine != null && matchingUserIds.Contains(b.Machine.UserId)).ToList();
            }

            ViewBag.SearchMachine = searchMachine;
            ViewBag.SearchUser = searchUser;
            ViewBag.TypeFilter = typeFilter;
            ViewBag.StatusFilter = statusFilter;
            ViewBag.StartDate = startDate?.ToString("yyyy-MM-dd");
            ViewBag.EndDate = endDate?.ToString("yyyy-MM-dd");
            ViewBag.UserDict = userDict; // Modal'da basmak için Dictionary'i View'a yolluyoruz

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