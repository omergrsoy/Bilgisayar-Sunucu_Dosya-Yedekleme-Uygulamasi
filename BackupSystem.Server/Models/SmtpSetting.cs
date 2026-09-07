using BackupSystem.Server.Models;
using System.ComponentModel.DataAnnotations;

namespace BackupSystem.Server.Models
{
    public class SmtpSetting
    {
        [Key]
        public int Id { get; set; }
        public string? SmtpServer { get; set; } = "smtp.gmail.com";
        public int Port { get; set; } = 587;
        public string? SenderEmail { get; set; }
        public string? SenderPassword { get; set; }
        public string? ReceiverEmail { get; set; }
        public bool EnableSsl { get; set; } = true;
        public int OfflineThresholdMinutes { get; set; } = 15; // Çevrimdışı kalma eşiği
        public bool EnableEmailAlerts { get; set; } = false;
    }
}