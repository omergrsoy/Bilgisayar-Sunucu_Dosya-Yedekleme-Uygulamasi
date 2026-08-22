namespace BackupSystem.Server.Models
{
    public class SystemSetting
    {
        public int Id { get; set; }
        public bool IsMaintenanceMode { get; set; } = false;
        public int ChunkCount { get; set; } = 2;
        public int BandwidthLimit { get; set; }
        public string BandwidthUnit { get; set; } = "mbps";
        public int StorageLimitGB { get; set; } = 20;
        #region 
        public int ChunkSizeMB { get; set; } = 10;
        public int MaxUploadSpeedMB { get; set; } = 5;
        #endregion
    }
}