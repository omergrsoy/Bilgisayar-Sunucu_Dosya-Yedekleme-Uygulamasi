using BackupSystem.Server.Data;
using BackupSystem.Server.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System;
using System.Linq;
using System.Net;
using System.Net.Mail;
using System.Threading;
using System.Threading.Tasks;

namespace BackupSystem.Server.Services
{
    public class MachineMonitorService : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;

        public MachineMonitorService(IServiceScopeFactory scopeFactory)
        {
            _scopeFactory = scopeFactory;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                using (var scope = _scopeFactory.CreateScope())
                {
                    var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var settings = context.SmtpSettings.FirstOrDefault();

                    if (settings != null && settings.EnableEmailAlerts)
                    {
                        var limitDate = DateTime.Now.AddMinutes(-settings.OfflineThresholdMinutes);

                        // Eşiği aşan ve henüz uyarı atılmamış aktif makineleri bul
                        var offlineMachines = context.Machines
                            .Where(m => m.IsActive && m.LastHeartbeat < limitDate && !m.IsOfflineAlertSent)
                            .ToList();

                        foreach (var mac in offlineMachines)
                        {
                            // 1. Hata Merkezine (SystemLogs) Kayıt Ekle
                            var log = new SystemLog
                            {
                                MachineName = mac.Name,
                                LogLevel = "Error",
                                LogDate = DateTime.Now,
                                Message = $"Kritik: {mac.Name} makinesi {settings.OfflineThresholdMinutes} dakikadır çevrimdışı!",
                                Details = "Sistem tarafından otomatik (SMTP Servisi) algılandı."
                            };
                            context.SystemLogs.Add(log);
                            mac.IsOfflineAlertSent = true; // Tekrar atmasın diye kilitliyoruz

                            // 2. SMTP E-Posta Gönderimi
                            try
                            {
                                using var client = new SmtpClient(settings.SmtpServer, settings.Port)
                                {
                                    Credentials = new NetworkCredential(settings.SenderEmail, settings.SenderPassword),
                                    EnableSsl = settings.EnableSsl
                                };
                                var mail = new MailMessage(settings.SenderEmail, settings.ReceiverEmail, "🚨 KRİTİK HATA: Makine Çevrimdışı!", log.Message);
                                client.Send(mail);
                            }
                            catch { /* Hata olursa sunucu çökmesin, logda kaldı zaten */ }
                        }

                        // Yeniden bağlanan makinelerin alert durumunu (kilitlerini) sıfırla
                        var onlineMachines = context.Machines
                            .Where(m => m.LastHeartbeat >= limitDate && m.IsOfflineAlertSent)
                            .ToList();

                        foreach (var mac in onlineMachines) { mac.IsOfflineAlertSent = false; }

                        await context.SaveChangesAsync();
                    }
                }
                // Servis her 1 dakikada bir kontrol eder
                await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
            }
        }
    }
}