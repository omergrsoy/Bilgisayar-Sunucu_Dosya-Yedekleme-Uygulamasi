using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using BackupSystem.Agent.Helpers;

namespace BackupSystem.Agent
{
    public class Worker : BackgroundService
    {
        private readonly ILogger<Worker> _logger;
        private readonly IConfiguration _configuration;
        private readonly HttpClient _httpClient;

        public Worker(ILogger<Worker> logger, IConfiguration configuration)
        {
            _logger = logger;
            _configuration = configuration;
            _httpClient = new HttpClient();
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            var serverUrl = _configuration["AgentSettings:ServerBaseUrl"];
            var machineId = int.Parse(_configuration["AgentSettings:MachineId"]);

            _logger.LogInformation($"Agent başlatıldı. Hedef Sunucu: {serverUrl} - Makine ID: {machineId}");

            while (!stoppingToken.IsCancellationRequested)
            {
                // 1. GÖREV: Heartbeat Gönderimi
                await SendHeartbeatAsync(serverUrl, machineId, stoppingToken);

                // 2. GÖREV: Yedekleme ve Upload İşlemi
                /*await TakeBackupAndUploadAsync(serverUrl, machineId, stoppingToken);
                */

                // Gerçek senaryoda bu süre saatlik/günlük olmalıdır. 
                // Test için şimdilik 30 saniyede bir (30000 ms) çalışacak şekilde ayarladık.
                await Task.Delay(5000, stoppingToken);
            }
        }

        private async Task SendHeartbeatAsync(string serverUrl, int machineId, CancellationToken stoppingToken)
        {
            try
            {
                var heartbeatUrl = $"{serverUrl}/api/agent/heartbeat/{machineId}";
                var response = await _httpClient.PostAsync(heartbeatUrl, null, stoppingToken);

                if (response.IsSuccessStatusCode)
                {
                    // Sunucudan gelen JSON cevabını okuyoruz
                    var responseString = await response.Content.ReadAsStringAsync(stoppingToken);
                    using var jsonDoc = JsonDocument.Parse(responseString);
                    var root = jsonDoc.RootElement;

                    bool forceBackup = false;
                    string? backupType = "Tam";
                    DateTime? lastBackupDate = null;
                    DateTime? referenceDate = null;
                    string? excludedExtensions = "";
                    string? excludedFolders = "";
                    int chunkCount = 100;
                    int bandwidthLimit = 0;
                    string bandwidthUnit = "mbps";  

                    if (root.TryGetProperty("chunkCount", out var chunkProp))
                        chunkCount = chunkProp.GetInt32();

                    if (root.TryGetProperty("bandwidthLimit", out var limitProp))
                        bandwidthLimit = limitProp.GetInt32();

                    if (root.TryGetProperty("bandwidthUnit", out var unitProp) && unitProp.ValueKind != JsonValueKind.Null)
                        bandwidthUnit = unitProp.GetString();

                    if (root.TryGetProperty("forceBackup", out var forceProp)) 
                        forceBackup = forceProp.GetBoolean();

                    if (root.TryGetProperty("backupType", out var typeProp) && typeProp.ValueKind != System.Text.Json.JsonValueKind.Null)
                        backupType = typeProp.GetString();

                    if (root.TryGetProperty("lastBackupDate", out var dateProp) && dateProp.ValueKind != System.Text.Json.JsonValueKind.Null)
                    {
                        lastBackupDate = dateProp.GetDateTime();
                    }

                    if (root.TryGetProperty("excludedExtensions", out var extProp) && extProp.ValueKind != System.Text.Json.JsonValueKind.Null)
                        excludedExtensions = extProp.GetString();

                    if (root.TryGetProperty("excludedFolders", out var folderProp) && folderProp.ValueKind != System.Text.Json.JsonValueKind.Null)
                        excludedFolders = folderProp.GetString();

                    if (forceBackup)
                    {
                        _logger.LogWarning($"⚠️ SUNUCUDAN [{backupType}] YEDEKLEME EMRİ ALINDI!");
                        // Metoda excludedExtensions'ı da parametre olarak gönderiyoruz
                        await TakeBackupAndUploadAsync(serverUrl, machineId, backupType, lastBackupDate, excludedExtensions, excludedFolders, chunkCount, bandwidthLimit, bandwidthUnit, stoppingToken);
                    }
                }
                else
                {
                    _logger.LogWarning($"[{DateTime.Now:HH:mm:ss}] Sunucuya ulaşılamadı. Durum: {response.StatusCode}");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError($"Heartbeat hatası: {ex.Message}");
            }
        }

        private async Task TakeBackupAndUploadAsync(string serverUrl, int machineId, string backupType, DateTime? referenceDate, string excludedExtensions, string excludedFolders, int chunkCount, int bandwidthLimit, string bandwidthUnit, CancellationToken stoppingToken)
        {
            var targetDir = _configuration["AgentSettings:TargetDirectory"];
            if (!Directory.Exists(targetDir)) return;

            // Hariç tutulacak uzantıları temiz bir listeye çevir (Örn: ".tmp", ".log")
            var extList = string.IsNullOrEmpty(excludedExtensions)
                ? new List<string>()
                : excludedExtensions.Split(',').Select(e => e.Trim().ToLower()).ToList();

            var folderList = string.IsNullOrEmpty(excludedFolders)
                ? new List<string>()
                : excludedFolders.Split(',').Select(f => f.Trim().ToLower()).ToList();

            var allFiles = Directory.GetFiles(targetDir, "*.*", SearchOption.AllDirectories);

            var filesToBackup = allFiles.Where(filePath =>
            {
                var fileInfo = new FileInfo(filePath);

                // Gizli veya Sistem Dosyası mı?
                if (fileInfo.Attributes.HasFlag(FileAttributes.Hidden) || fileInfo.Attributes.HasFlag(FileAttributes.System))
                    return false;

                // Yasaklı Klasör İçinde mi?
                bool isInExcludedFolder = folderList.Any(folder => filePath.ToLower().Contains($"\\{folder}\\") || filePath.ToLower().Contains($"/{folder}/"));
                if (isInExcludedFolder)
                    return false;

                // Yasaklı Uzantı mı?
                if (extList.Contains(fileInfo.Extension.ToLower()))
                    return false;

                // Artımlı/Fark Yedek Tarih Kontrolü
                if (backupType == "Tam") return true;

                // Artımlı/Fark için Tarih Kontrolü (2 Saniye tolerans payı ile)
                if (referenceDate != null)
                {
                    var safeDate = referenceDate.Value.AddSeconds(-2);
                    if (fileInfo.LastWriteTime <= safeDate && fileInfo.CreationTime <= safeDate)
                        return false;
                }

                return true;
            }).ToList();

            if (!filesToBackup.Any())
            {
                _logger.LogInformation($"ℹ️ [{backupType}] Yedeklemesi: Dosya bulunamadı veya tüm dosyalar filtrelendi.");
                return;
            }

            var tempZipPath = Path.Combine(Path.GetTempPath(), $"backup_{machineId}_{DateTime.Now:yyyyMMddHHmm}.zip");
            var tempEncPath = tempZipPath + ".enc"; // Şifreli Dosya

            int fileCount = filesToBackup.Count;
            int errorCount = 0;

            try
            {
                _logger.LogInformation($"📦 [{backupType}] Yedeklemesi: {fileCount} adet dosya sıkıştırılıyor...");

                using (var zip = ZipFile.Open(tempZipPath, ZipArchiveMode.Create))
                {
                    foreach (var file in filesToBackup)
                    {

                        try
                        {
                            var relativePath = Path.GetRelativePath(targetDir, file);
                            zip.CreateEntryFromFile(file, relativePath);
                        }
                        catch (Exception ex)
                        {
                            _logger.LogWarning($"Dosya okunamadı ve atlandı: {file} - Hata: {ex.Message}");
                            errorCount++;
                        }
                    }
                }

                // Zip dosyasını şifrele. (.enc)
                _logger.LogInformation("🔒 Dosya AES-256 ile şifreleniyor...");
                await EncryptFileAsync(tempZipPath, tempEncPath);

                // Parçalı Yükleme
                _logger.LogInformation("Sıkıştırma ve Şifreleme tamamlandı. Ağ yapılandırması hesaplanıyor...");

                var fileInfo = new FileInfo(tempEncPath);
                long fileSize = fileInfo.Length;

                int chunkSize = (int)Math.Ceiling((double)fileSize / chunkCount);
                if (chunkSize <= 0) chunkSize = 1024 * 1024; // min 1MB

                int totalChunks = (int)Math.Ceiling((double)fileSize / chunkSize);

                long maxUploadSpeedBps = 0; // Sınırsız
                if (bandwidthLimit > 0)
                {
                    long multiplier = 1;
                    switch (bandwidthUnit.ToLower())
                    {
                        case "kbps": multiplier = 1024 / 8; break; // Kilobit -> Bayt
                        case "mbps": multiplier = (1024 * 1024) / 8; break; // Megabit -> Bayt
                        case "gbps": multiplier = (1024 * 1024 * 1024) / 8; break; // Gigabit -> Bayt
                    }
                    maxUploadSpeedBps = bandwidthLimit * multiplier;
                    _logger.LogInformation($"Sınırlandırılmış Ağ Hızı: {bandwidthLimit} {bandwidthUnit} ({maxUploadSpeedBps} Bayt/saniye)");
                }

                string uniqueFileName = $"backup_{machineId}_{backupType}_{DateTime.Now:yyyyMMdd_HHmm}.enc";

                DateTime backupStartTime = DateTime.Now; // Sayaç başlat
                bool isUploadSuccessful = true;
                using (var fileStream = new FileStream(tempEncPath, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var throttledStream = new ThrottledStream(fileStream, maxUploadSpeedBps))
                {
                    for (int i = 0; i < totalChunks; i++)
                    {
                        // Geçici bellek
                        byte[] buffer = new byte[chunkSize];
                        int bytesRead = await throttledStream.ReadAsync(buffer, 0, chunkSize, stoppingToken);

                        if (bytesRead == 0) break; // Okunacak veri kalmadıysa çık

                        using var form = new MultipartFormDataContent();
                        form.Add(new StringContent(machineId.ToString()), "machineId");
                        form.Add(new StringContent(backupType), "backupType");
                        form.Add(new StringContent(uniqueFileName), "fileName");
                        form.Add(new StringContent(i.ToString()), "chunkIndex"); // Kaçıncı parça?
                        form.Add(new StringContent(totalChunks.ToString()), "totalChunks"); // Toplam parça sayısı
                        form.Add(new StringContent(backupStartTime.ToString("O")), "startTime");
                        form.Add(new StringContent(fileCount.ToString()), "fileCount");
                        form.Add(new StringContent(errorCount.ToString()), "errorCount");

                        // Okunan byte'lar forma dosya parçası olarak gidiyor.
                        var chunkContent = new ByteArrayContent(buffer, 0, bytesRead);
                        form.Add(chunkContent, "chunk", uniqueFileName);

                        var uploadUrl = $"{serverUrl}/api/agent/upload-chunk";
                        var response = await _httpClient.PostAsync(uploadUrl, form, stoppingToken);

                        if (response.IsSuccessStatusCode)
                        {
                            // Gönderim yüzdesi
                            int percentage = ((i + 1) * 100) / totalChunks;
                            _logger.LogInformation($"⏳ Yükleniyor... %{percentage} ({i + 1}/{totalChunks} Parça)");
                        }
                        else
                        {
                            // SUNUCUNUN FIRLATTIĞI GERÇEK HATAYI EKRANA YAZDIR:
                            var errorMsg = await response.Content.ReadAsStringAsync();
                            _logger.LogError($"❌ Hata: Yükleme {i + 1}. parçada kesildi! Sunucu Yanıtı: {response.StatusCode} - {errorMsg}");

                            isUploadSuccessful = false; // Başarısız oldu olarak işaretle
                            break;
                        }
                    }
                }

                if (isUploadSuccessful)
                {
                    _logger.LogInformation($"✅ [{backupType}] yedeği sunucuya BAŞARIYLA gönderildi!");
                }

            }
            catch (Exception ex)
            {
                _logger.LogError($"Hata: {ex.Message}");
            }
            finally
            {
                if (File.Exists(tempZipPath)) File.Delete(tempZipPath);
                if (File.Exists(tempEncPath)) File.Delete(tempEncPath);
            }
        }

        private async Task EncryptFileAsync(string inputFile, string outputFile)
        {

            byte[] key = System.Text.Encoding.UTF8.GetBytes("YedeklemeSistemiStajProjesi12345"); // 32 byte
            byte[] iv = System.Text.Encoding.UTF8.GetBytes("1234567890123456"); // 16 byte

            using var aes = System.Security.Cryptography.Aes.Create();
            aes.Key = key;
            aes.IV = iv;

            using var inputFileStream = new FileStream(inputFile, FileMode.Open, FileAccess.Read);
            using var outputFileStream = new FileStream(outputFile, FileMode.Create, FileAccess.Write);

            using var cryptoStream = new System.Security.Cryptography.CryptoStream(outputFileStream, aes.CreateEncryptor(), System.Security.Cryptography.CryptoStreamMode.Write);

            await inputFileStream.CopyToAsync(cryptoStream);
        }
    }
}