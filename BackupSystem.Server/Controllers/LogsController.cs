using BackupSystem.Server.Data;
using BackupSystem.Server.Models;
using BackupSystem.Server.Services;
using BackupSystem.Server.ViewModels;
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
    public class LogsController : Controller
    {
        private readonly AppDbContext _context;
        private readonly UserManager<IdentityUser> _userManager;

        public LogsController(AppDbContext context, UserManager<IdentityUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // SADECE LOG KAYITLARI (Info/Bilgi, Yedek Eklendi, Silindi vs.) - Sadece Admin
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Index(string searchMachine, string searchUser, string searchMsg, DateTime? start, DateTime? end)
        {
            var user = await _userManager.GetUserAsync(User);
            bool isAdmin = await _userManager.IsInRoleAsync(user, "Admin");

            var query = _context.SystemLogs.Where(l => l.LogLevel == "Info" || l.LogLevel == "Success").AsQueryable();

            if (!isAdmin)
            {
                var userMachines = await _context.Machines.Where(m => m.UserId == user.Id).Select(m => m.Name).ToListAsync();
                query = query.Where(l => userMachines.Contains(l.MachineName));
            }

            if (!string.IsNullOrEmpty(searchMachine)) query = query.Where(l => l.MachineName.Contains(searchMachine));
            if (!string.IsNullOrEmpty(searchMsg)) query = query.Where(l => l.Message.Contains(searchMsg));
            if (start.HasValue) query = query.Where(l => l.LogDate >= start.Value);
            if (end.HasValue) query = query.Where(l => l.LogDate <= end.Value);

            var allMachines = await _context.Machines.Include(m => m.Backups).ToListAsync();
            var users = _userManager.Users.ToList();
            var machineUserMap = new Dictionary<string, (string Username, string UserId, int MachineId, Machine MachineObj)>();

            // YENİ: Modal için kullanıcı detaylarını tutacağımız liste
            var userDetailsList = new List<UserListViewModel>();

            foreach (var mac in allMachines)
            {
                var owner = users.FirstOrDefault(u => u.Id == mac.UserId);
                if (owner != null)
                {
                    machineUserMap[mac.Name] = (owner.UserName, owner.Id, mac.Id, mac);

                    // Eğer kullanıcı daha önce listeye eklenmediyse ekle
                    if (!userDetailsList.Any(u => u.Id == owner.Id))
                    {
                        var roles = await _userManager.GetRolesAsync(owner);
                        userDetailsList.Add(new UserListViewModel
                        {
                            Id = owner.Id,
                            UserName = owner.UserName,
                            Email = owner.Email,
                            EmailConfirmed = owner.EmailConfirmed,
                            PhoneNumber = owner.PhoneNumber ?? "Belirtilmemiş",
                            PhoneNumberConfirmed = owner.PhoneNumberConfirmed,
                            TwoFactorEnabled = owner.TwoFactorEnabled,
                            Roles = roles.Any() ? roles : new List<string> { "Kullanıcı" },
                            Machines = allMachines.Where(m => m.UserId == owner.Id).ToList()
                        });
                    }
                }
            }

            if (!string.IsNullOrEmpty(searchUser))
            {
                var matchingMachines = machineUserMap.Where(kvp => kvp.Value.Username.Contains(searchUser, StringComparison.OrdinalIgnoreCase)).Select(k => k.Key).ToList();
                query = query.Where(l => matchingMachines.Contains(l.MachineName));
            }

            ViewBag.MachineUserMap = machineUserMap;
            ViewBag.UserDetails = userDetailsList;

            return View(await query.OrderByDescending(l => l.LogDate).ToListAsync());
        }

        // HATA MERKEZİ (Admin Tümünü, Kullanıcı Kendininkini Görür)
        public async Task<IActionResult> Errors(string levelFilter, string searchMachine, DateTime? startDate, DateTime? endDate)
        {
            var user = await _userManager.GetUserAsync(User);
            bool isAdmin = await _userManager.IsInRoleAsync(user, "Admin");

            // Sadece Warning (Uyarı) ve Error (Kritik) kayıtlarını getir!
            var query = _context.SystemLogs
                .Where(l => l.LogLevel == "Error" || l.LogLevel == "Warning").AsQueryable();

            if (!isAdmin)
            {
                var userMachines = _context.Machines.Where(m => m.UserId == user.Id).Select(m => m.Name).ToList();
                query = query.Where(l => userMachines.Contains(l.MachineName));
            }

            // Gelişmiş Filtreleme
            if (!string.IsNullOrEmpty(levelFilter)) query = query.Where(l => l.LogLevel == levelFilter);
            if (!string.IsNullOrEmpty(searchMachine)) query = query.Where(l => l.MachineName.Contains(searchMachine));
            if (startDate.HasValue) query = query.Where(l => l.LogDate >= startDate.Value);
            if (endDate.HasValue) query = query.Where(l => l.LogDate <= endDate.Value);

            ViewBag.LevelFilter = levelFilter;
            ViewBag.SearchMachine = searchMachine;
            ViewBag.StartDate = startDate?.ToString("yyyy-MM-dd");
            ViewBag.EndDate = endDate?.ToString("yyyy-MM-dd");

            var allMachines = await _context.Machines.Include(m => m.Backups).ToListAsync();
            var machineMap = new Dictionary<string, Machine>();
            foreach (var m in allMachines) { machineMap[m.Name] = m; }
            ViewBag.MachineMap = machineMap;

            ViewBag.SmtpSettings = await _context.SmtpSettings.FirstOrDefaultAsync() ?? new SmtpSetting();

            // Modalları sayfada basabilmek için ilgili makineleri View'a taşıyoruz
            var errorLogs = await query.OrderByDescending(l => l.LogDate).ToListAsync();
            var machineNames = errorLogs.Select(e => e.MachineName).Distinct().ToList();
            ViewBag.RelatedMachines = await _context.Machines.Include(m => m.Backups).Where(m => machineNames.Contains(m.Name)).ToListAsync();

            return View(await query.OrderByDescending(l => l.LogDate).ToListAsync());
        }

        // SMTP AYARLARINI KAYDETME (Hata Merkezindeki Ayarlar Sekmesinden Tetiklenir)
        [HttpPost]
        public IActionResult SaveSettings(string smtpServer, int smtpPort, string smtpUser, string smtpPass, string adminEmail, int errorThreshold)
        {
            NotificationService.SmtpServer = smtpServer;
            NotificationService.SmtpPort = smtpPort;
            NotificationService.SmtpUser = smtpUser;
            NotificationService.SmtpPass = smtpPass;
            NotificationService.AdminEmail = adminEmail;
            NotificationService.ErrorThreshold = errorThreshold;

            TempData["Message"] = "SMTP ve Bildirim ayarları başarıyla kaydedildi! Artık bildirim alacaksınız.";
            return RedirectToAction("Errors");
        }

        // MANUEL HATA KAYDI EKLEME
        [HttpPost]
        public async Task<IActionResult> AddManualError(SystemLog log)
        {
            log.LogDate = DateTime.Now;
            if (string.IsNullOrEmpty(log.Details)) log.Details = "Kullanıcı tarafından manuel oluşturuldu.";

            _context.SystemLogs.Add(log);
            await _context.SaveChangesAsync();

            TempData["Message"] = "Yeni hata kaydı sisteme başarıyla işlendi.";
            return RedirectToAction("Errors");
        }

        // TEST-PC HATALARINI TEMİZLEME
        [HttpPost]
        public async Task<IActionResult> ClearTestErrors()
        {
            var testErrors = _context.SystemLogs.Where(l => l.MachineName == "Test-PC").ToList();
            if (testErrors.Any())
            {
                _context.SystemLogs.RemoveRange(testErrors);
                await _context.SaveChangesAsync();
                TempData["Message"] = $"{testErrors.Count} adet Test-PC hatası sistemden temizlendi.";
            }
            return RedirectToAction("Errors");
        }

        [HttpPost]
        public async Task<IActionResult> SaveSmtpSettings(SmtpSetting model)
        {
            var settings = await _context.SmtpSettings.FirstOrDefaultAsync();
            if (settings == null) _context.SmtpSettings.Add(model);
            else
            {
                settings.SmtpServer = model.SmtpServer;
                settings.Port = model.Port;
                settings.SenderEmail = model.SenderEmail;
                settings.SenderPassword = model.SenderPassword; // Gmail'de Uygulama Şifresi olmalı!
                settings.ReceiverEmail = model.ReceiverEmail;
                settings.EnableSsl = model.EnableSsl;
                settings.OfflineThresholdMinutes = model.OfflineThresholdMinutes;
                settings.EnableEmailAlerts = model.EnableEmailAlerts;
                _context.SmtpSettings.Update(settings);
            }
            await _context.SaveChangesAsync();
            TempData["Message"] = "Uyarı ve SMTP ayarları başarıyla kaydedildi.";
            return RedirectToAction("Errors");
        }

    }
}