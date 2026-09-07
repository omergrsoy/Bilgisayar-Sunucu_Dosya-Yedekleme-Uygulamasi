using BackupSystem.Server.Data;
using BackupSystem.Server.Models;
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
    public class HomeController : Controller
    {
        private readonly AppDbContext _context;
        private readonly UserManager<IdentityUser> _userManager;

        public HomeController(AppDbContext context, UserManager<IdentityUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index()
        {
            var user = await _userManager.GetUserAsync(User);
            bool isAdmin = await _userManager.IsInRoleAsync(user, "Admin");

            var machinesQuery = _context.Machines.Include(m => m.Backups).AsQueryable();
            if (!isAdmin) machinesQuery = machinesQuery.Where(m => m.UserId == user.Id);

            var machines = await machinesQuery.ToListAsync();

            // 1. KART: Toplam, Çevrimiçi ve Çevrimdışı Makine Sayıları
            ViewBag.TotalMachines = machines.Count;
            ViewBag.OnlineMachines = machines.Count(m => m.IsActive && (DateTime.Now - m.LastHeartbeat).TotalMinutes <= 5);
            ViewBag.OfflineMachines = machines.Count - ViewBag.OnlineMachines;

            // 2. LİSTE: En Uzun Çevrimdışı Olan Makineler (Eskiden Yeniye)
            ViewBag.LongestOffline = machines.Where(m => !m.IsActive || (DateTime.Now - m.LastHeartbeat).TotalMinutes > 5)
                                             .OrderBy(m => m.LastHeartbeat).Take(5).ToList();

            // 3. KART: Ortalama Hata Oranı
            var allBackups = machines.SelectMany(m => m.Backups ?? new List<BackupRecord>()).ToList();
            var totalBackups = allBackups.Count;
            var totalErrors = allBackups.Sum(b => b.ErrorCount);
            ViewBag.ErrorRate = totalBackups > 0 ? Math.Round((double)totalErrors / totalBackups * 100, 1) : 0;
            ViewBag.TotalBackups = totalBackups;
            ViewBag.TotalErrors = totalErrors;

            // 4. LİSTE: En Başarısız (En Çok Hata Alan) Makineler
            ViewBag.MostFailing = machines.OrderByDescending(m => m.Backups?.Sum(b => b.ErrorCount) ?? 0)
                                          .Where(m => m.Backups?.Sum(b => b.ErrorCount) > 0).Take(5).ToList();

            // 5. GRAFİK VERİSİ: Tarihlere göre Yedek Sayısı ve Boyutu
            var chartData = allBackups.GroupBy(b => b.BackupDate.Date)
                                      .OrderBy(g => g.Key).Take(15)
                                      .Select(g => new { Date = g.Key.ToString("dd MMM"), Count = g.Count(), Size = g.Sum(b => b.FileSize) })
                                      .ToList();
            ViewBag.ChartDates = chartData.Select(c => c.Date).ToArray();
            ViewBag.ChartCounts = chartData.Select(c => c.Count).ToArray();
            ViewBag.ChartSizes = chartData.Select(c => c.Size).ToArray();
            ViewBag.TotalBackupSize = Math.Round(allBackups.Sum(b => b.FileSize), 2);

            return View();
        }
    }
}