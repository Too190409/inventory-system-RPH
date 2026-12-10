using System;
using System.IO;
using Newtonsoft.Json;
using AdvancedInventory.Core.Domain;
namespace AdvancedInventory.Core.Persistence
{
    public sealed class InventorySaveDocument
    {
        public int SchemaVersion { get; set; } = 1;
        public DateTime SavedUtc { get; set; } = DateTime.UtcNow;
        public InventoryContainer Container { get; set; }
    }

    public sealed class JsonInventoryStore
    {
        private readonly object _gate = new object();
        private readonly JsonSerializerSettings _settings = new JsonSerializerSettings
        {
            Formatting = Formatting.Indented,
            NullValueHandling = NullValueHandling.Include
        };

        public void Save(string filePath, InventoryContainer container)
        {
            if (string.IsNullOrWhiteSpace(filePath)) throw new ArgumentException("Save path is required.", nameof(filePath));
            if (container == null) throw new ArgumentNullException(nameof(container));
            container.ValidateStructure();
            lock (_gate)
            {
                var fullPath = Path.GetFullPath(filePath);
                Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
                var tempPath = fullPath + ".tmp";
                var backupPath = fullPath + ".bak";
                var json = JsonConvert.SerializeObject(new InventorySaveDocument
                {
                    SchemaVersion = 1, SavedUtc = DateTime.UtcNow, Container = container.Clone()
                }, _settings);

                using (var stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
                using (var writer = new StreamWriter(stream))
                {
                    writer.Write(json);
                    writer.Flush();
                    stream.Flush(true);
                }

                if (!File.Exists(fullPath)) File.Move(tempPath, fullPath);
                else
                {
                    try { File.Replace(tempPath, fullPath, backupPath, true); }
                    catch (PlatformNotSupportedException)
                    {
                        CopyBackup(fullPath, backupPath);
                        File.Delete(fullPath);
                        File.Move(tempPath, fullPath);
                    }
                    catch (IOException)
                    {
                        CopyBackup(fullPath, backupPath);
                        File.Delete(fullPath);
                        File.Move(tempPath, fullPath);
                    }
                }
            }
        }

        public InventoryContainer Load(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath)) throw new ArgumentException("Save path is required.", nameof(filePath));
            lock (_gate)
            {
                var fullPath = Path.GetFullPath(filePath);
                if (!File.Exists(fullPath)) return null;
                try { return ReadValidated(fullPath); }
                catch
                {
                    var quarantine = fullPath + ".corrupt-" + DateTime.UtcNow.ToString("yyyyMMddHHmmss");
                    File.Move(fullPath, quarantine);
                    var backup = fullPath + ".bak";
                    if (File.Exists(backup))
                    {
                        var restored = ReadValidated(backup);
                        File.Copy(backup, fullPath, true);
                        return restored;
                    }
                    throw new InvalidDataException("Save was corrupt and no valid backup was available.", new FileNotFoundException(quarantine));
                }
            }
        }

        private static InventoryContainer ReadValidated(string path)
        {
            var document = JsonConvert.DeserializeObject<InventorySaveDocument>(File.ReadAllText(path));
            if (document == null || document.SchemaVersion != 1 || document.Container == null)
                throw new InvalidDataException("Unsupported or invalid inventory save.");
            document.Container.ValidateStructure();
            return document.Container;
        }

        private static void CopyBackup(string source, string backup)
        {
            if (File.Exists(backup)) File.Delete(backup);
            File.Copy(source, backup, true);
        }
    }
}
