using BackupSystem.Server.Models;

namespace BackupSystem.Server.ViewModels
{
    public class SettingsViewModel
    {
        public SystemSetting? SystemSettings { get; set; }
        public bool Is2FAEnabled { get; set; }
        public double TotalStorageGB { get; set; }

        public string? CurrentEmail { get; set; }
        public string? CurrentUsername { get; set; }
        public string? CurrentPassword { get; set; }
        public string? FtpServer { get; set; }
        public string? FtpUsername { get; set; }
        public string? FtpPassword { get; set; }
    }
}