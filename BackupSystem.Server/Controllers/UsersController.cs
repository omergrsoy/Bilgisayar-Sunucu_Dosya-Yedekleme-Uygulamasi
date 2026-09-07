using BackupSystem.Server.Data;
using BackupSystem.Server.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace BackupSystem.Server.Controllers
{
    [Authorize(Roles = "Admin")] // Sadece Admin girebilir kuralımız hala geçerli!
    public class UsersController : Controller
    {
        private readonly UserManager<IdentityUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly AppDbContext _context;

        public UsersController(UserManager<IdentityUser> userManager, RoleManager<IdentityRole> roleManager, AppDbContext context)
        {
            _userManager = userManager;
            _roleManager = roleManager;
            _context = context;
        }

        // GELİŞMİŞ FİLTRELEME METODU
        public async Task<IActionResult> Index(string searchName, string searchEmail, string searchPhone, string roleFilter, string twoFactorFilter)
        {
            var users = _userManager.Users.ToList();
            var model = new List<UserListViewModel>();

            // Sistemdeki tüm makineleri çek (Kullanıcılarla eşleştirmek için)
            var allMachines = await _context.Machines.Include(m => m.Backups).ToListAsync();

            foreach (var user in users)
            {
                var roles = await _userManager.GetRolesAsync(user);
                var assignedRoles = roles.Any() ? roles : new List<string> { "Kullanıcı" };
                model.Add(new UserListViewModel
                {
                    Id = user.Id,
                    UserName = user.UserName,
                    Email = user.Email,
                    EmailConfirmed = user.EmailConfirmed,
                    PhoneNumber = user.PhoneNumber ?? "Belirtilmemiş",
                    PhoneNumberConfirmed = user.PhoneNumberConfirmed,
                    TwoFactorEnabled = user.TwoFactorEnabled,
                    Roles = assignedRoles,
                    Machines = allMachines.Where(m => m.UserId == user.Id).ToList()
                });
            }

            // 1. Kullanıcı Adı Filtresi
            if (!string.IsNullOrEmpty(searchName))
                model = model.Where(u => !string.IsNullOrEmpty(u.UserName) && u.UserName.Contains(searchName, System.StringComparison.OrdinalIgnoreCase)).ToList();

            // 2. E-Posta Filtresi
            if (!string.IsNullOrEmpty(searchEmail))
                model = model.Where(u => !string.IsNullOrEmpty(u.Email) && u.Email.Contains(searchEmail, System.StringComparison.OrdinalIgnoreCase)).ToList();

            // 3. Telefon Filtresi
            if (!string.IsNullOrEmpty(searchPhone))
                model = model.Where(u => u.PhoneNumber.Contains(searchPhone)).ToList();

            // 4. Rol Filtresi
            if (!string.IsNullOrEmpty(roleFilter))
                model = model.Where(u => u.Roles.Contains(roleFilter)).ToList();

            // 5. 2FA Filtresi
            if (!string.IsNullOrEmpty(twoFactorFilter))
            {
                bool is2fa = twoFactorFilter == "Aktif";
                model = model.Where(u => u.TwoFactorEnabled == is2fa).ToList();
            }

            ViewBag.SearchName = searchName; ViewBag.SearchEmail = searchEmail;
            ViewBag.SearchPhone = searchPhone; ViewBag.RoleFilter = roleFilter;
            ViewBag.TwoFactorFilter = twoFactorFilter;

            return View(model);
        }

        // 2. YENİ KULLANICI EKLE EKRANI
        public IActionResult Create() => View();

        [HttpPost]
        public async Task<IActionResult> Create(CreateUserViewModel model)
        {
            if (ModelState.IsValid)
            {
                // Güvenlik: Eğer 'Kullanici' adında bir rol veritabanında yoksa, otomatik oluştur
                if (!await _roleManager.RoleExistsAsync("Kullanici"))
                    await _roleManager.CreateAsync(new IdentityRole("Kullanici"));

                var user = new IdentityUser { UserName = model.Email, Email = model.Email };
                var result = await _userManager.CreateAsync(user, model.Password);

                if (result.Succeeded)
                {
                    // Seçilen rolü (Admin veya Kullanici) kullanıcıya ata
                    await _userManager.AddToRoleAsync(user, model.Role);
                    TempData["Message"] = "Kullanıcı başarıyla oluşturuldu.";
                    return RedirectToAction("Index");
                }

                // Şifre kurallarına uyulmazsa hataları ekrana bas (Örn: En az 1 büyük harf vs.)
                foreach (var error in result.Errors)
                    ModelState.AddModelError("", error.Description);
            }
            return View(model);
        }

        // 3. KULLANICI SİLME
        [HttpPost]
        public async Task<IActionResult> Delete(string id)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user != null)
            {
                // Sistemi kilitlememek için kendi kendini silmeyi engelliyoruz
                if (user.Email == User.Identity.Name)
                {
                    TempData["Error"] = "Kendi hesabınızı silemezsiniz!";
                    return RedirectToAction("Index");
                }

                await _userManager.DeleteAsync(user);
                TempData["Message"] = "Kullanıcı başarıyla silindi.";
            }
            return RedirectToAction("Index");
        }
    }
}