using BackupSystem.Server.Data;
using BackupSystem.Server.Models;
using BackupSystem.Server.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

namespace BackupSystem.Server.Controllers
{
    [Authorize]
    public class SettingsController : Controller
    {
        private readonly AppDbContext _context;
        private readonly UserManager<IdentityUser> _userManager;
        private readonly IConfiguration _configuration;

        public SettingsController(AppDbContext context, UserManager<IdentityUser> userManager, IConfiguration configuration)
        {
            _context = context;
            _userManager = userManager;
            _configuration = configuration;
        }

        public async Task<IActionResult> Index()
        {
            var user = await _userManager.GetUserAsync(User);

            // Sistem ayarları
            var settings = _context.SystemSettings.FirstOrDefault(); //Veritabanından
            if (settings == null)
            {
                settings = new SystemSetting();
                _context.SystemSettings.Add(settings);
                _context.SaveChanges();
            }

            // Fiziksel Diskin Toplam Kapasitesi
            string? driveLetter = Path.GetPathRoot(Directory.GetCurrentDirectory());
            DriveInfo drive = new DriveInfo(driveLetter);
            double totalStorage = drive.IsReady ? drive.TotalSize / (1024.0 * 1024 * 1024) : 0;

            var model = new SettingsViewModel
            {
                SystemSettings = settings,
                Is2FAEnabled = await _userManager.GetTwoFactorEnabledAsync(user),
                TotalStorageGB = System.Math.Round(totalStorage, 1),
                CurrentEmail = user.Email,
                CurrentUsername = user.UserName,
                CurrentPassword = user.PasswordHash,
                FtpServer = _configuration["FtpSettings:Server"] ?? "",
                FtpUsername = _configuration["FtpSettings:Username"] ?? "",
                FtpPassword = _configuration["FtpSettings:Password"] ?? ""
            };

            return View(model);
        }

        [HttpPost]
        [Authorize]
        public IActionResult SaveSystemSettings([Bind(Prefix = "SystemSettings")]SystemSetting model)
        {
            var settings = _context.SystemSettings.FirstOrDefault();
            if (settings != null)
            {
                settings.IsMaintenanceMode = model.IsMaintenanceMode;
                settings.ChunkCount = model.ChunkCount;
                settings.BandwidthLimit = model.BandwidthLimit;
                settings.BandwidthUnit = model.BandwidthUnit;
                settings.StorageLimitGB = model.StorageLimitGB;
                _context.SaveChanges();
                TempData["Message"] = "Sistem ayarları kaydedildi.";
            }
            return RedirectToAction("Index");
        }

        [HttpPost]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> SaveFtpSettings(string FtpServer, string FtpUsername, string FtpPassword)
        {
            // appsettings.json dosyasını dinamik olarak bulup güncelleyen Mimari!
            var filePath = Path.Combine(Directory.GetCurrentDirectory(), "appsettings.json");
            var json = await System.IO.File.ReadAllTextAsync(filePath);
            var jsonObj = JsonNode.Parse(json);

            if (jsonObj["FtpSettings"] == null) jsonObj["FtpSettings"] = new JsonObject();
            jsonObj["FtpSettings"]["Server"] = FtpServer;
            jsonObj["FtpSettings"]["Username"] = FtpUsername;
            jsonObj["FtpSettings"]["Password"] = FtpPassword;

            await System.IO.File.WriteAllTextAsync(filePath, jsonObj.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));

            TempData["Message"] = "FTP yapılandırması güncellendi.";
            return RedirectToAction("Index");
        }

        [HttpPost]
        public async Task<IActionResult> UpdateProfile(string newEmail, string newUsername)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user != null)
            {
                await _userManager.SetUserNameAsync(user, newUsername);
                var token = await _userManager.GenerateChangeEmailTokenAsync(user, newEmail);
                await _userManager.ChangeEmailAsync(user, newEmail, token);

                TempData["Message"] = "Kullanıcı profiliniz güncellendi.";
            }
            return RedirectToAction("Index");
        }

        [HttpPost]
        public async Task<IActionResult> UpdatePassword(string currentPassword, string newPassword)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user != null)
            {
                var result = await _userManager.ChangePasswordAsync(user, currentPassword, newPassword);
                if (result.Succeeded)
                {
                    TempData["Message"] = "Şifreniz başarıyla değiştirildi!";
                }
                else
                {
                    TempData["Error"] = "Şifre değiştirilemedi. Mevcut şifrenizi doğru girdiğinizden (veya yeni şifrenin kurallara uyduğundan) emin olun.";
                }
            }
            return RedirectToAction("Index");
        }
    }
}