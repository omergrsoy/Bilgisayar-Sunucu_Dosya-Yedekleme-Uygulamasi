using System;

namespace BackupSystem.Server.Models
{
    public class BackupRecord
    {
        public int Id { get; set; }
        public int MachineId { get; set; }
        public Machine? Machine { get; set; }
        public DateTime BackupDate { get; set; }
        public string? FileName { get; set; }
        public double FileSize { get; set; }
        public string? Status { get; set; }
        public string? BackupType { get; set; }
        public DateTime? CompletedDate { get; set; }
        public string? Duration { get; set; }
        public int FileCount { get; set; }
        public int ErrorCount { get; set; }
        public string? Logs { get; set; }
    }
}
