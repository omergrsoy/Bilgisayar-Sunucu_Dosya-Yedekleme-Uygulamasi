using System;
using System.Net;
using System.Net.Http;
using System.Net.Mail;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace BackupSystem.Server.Services
{
    public class NotificationService
    {
        private readonly HttpClient _httpClient;

        // Bu değerler Hata Merkezi -> Ayarlar sekmesinden POST ile güncellenebilir.
        public static string SmtpServer = "smtp.gmail.com";
        public static int SmtpPort = 587;
        public static string SmtpUser = "seninmailin@gmail.com";
        public static string SmtpPass = "uygulama_sifresi_buraya";
        public static string AdminEmail = "admin@sirket.com";
        public static int ErrorThreshold = 3; // 3 hatadan sonra mail at

        private const string BotToken = "YOUR_TELEGRAM_BOT_TOKEN";
        private const string ChatId = "YOUR_TELEGRAM_CHAT_ID";

        public NotificationService()
        {
            _httpClient = new HttpClient();
        }

        // TELEGRAM BİLDİRİMİ
        public async Task SendTelegramNotificationAsync(string message)
        {
            try
            {
                if (BotToken == "YOUR_TELEGRAM_BOT_TOKEN") return;
                var url = $"https://api.telegram.org/bot{BotToken}/sendMessage";
                var payload = new { chat_id = ChatId, text = message, parse_mode = "HTML" };
                var json = JsonSerializer.Serialize(payload);
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                await _httpClient.PostAsync(url, content);
            }
            catch (Exception ex) { Console.WriteLine($"Telegram hatası: {ex.Message}"); }
        }

        // E-POSTA (SMTP) BİLDİRİMİ (Gerçekten Çalışan Kod)
        public async Task SendEmailAlertAsync(string subject, string body)
        {
            try
            {
                if (SmtpUser == "seninmailin@gmail.com") return; // Ayarlanmadıysa çık

                using (var client = new SmtpClient(SmtpServer, SmtpPort))
                {
                    client.Credentials = new NetworkCredential(SmtpUser, SmtpPass);
                    client.EnableSsl = true;

                    var mailMessage = new MailMessage
                    {
                        From = new MailAddress(SmtpUser, "Yedekleme Sistemi Alarmı"),
                        Subject = subject,
                        Body = body,
                        IsBodyHtml = true
                    };
                    mailMessage.To.Add(AdminEmail);

                    await client.SendMailAsync(mailMessage);
                }
            }
            catch (Exception ex) { Console.WriteLine($"E-Posta gönderim hatası: {ex.Message}"); }
        }
    }
}