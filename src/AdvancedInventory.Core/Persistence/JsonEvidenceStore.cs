using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using AdvancedInventory.Core.Domain;

namespace AdvancedInventory.Core.Persistence
{
    public sealed class JsonEvidenceStore
    {
        private readonly object _gate = new object();

        public List<EvidenceRecord> Load(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath)) throw new ArgumentException("Evidence path is required.", nameof(filePath));
            lock (_gate)
            {
                var fullPath = Path.GetFullPath(filePath);
                if (!File.Exists(fullPath)) return new List<EvidenceRecord>();
                var records = JsonConvert.DeserializeObject<List<EvidenceRecord>>(File.ReadAllText(fullPath));
                if (records == null) throw new InvalidDataException("Evidence save is empty or invalid.");
                return records;
            }
        }

        public void Save(string filePath, IList<EvidenceRecord> records)
        {
            if (string.IsNullOrWhiteSpace(filePath)) throw new ArgumentException("Evidence path is required.", nameof(filePath));
            if (records == null) throw new ArgumentNullException(nameof(records));
            lock (_gate)
            {
                var fullPath = Path.GetFullPath(filePath);
                var directory = Path.GetDirectoryName(fullPath);
                if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                var tempPath = fullPath + ".tmp";
                var backupPath = fullPath + ".bak";
                File.WriteAllText(tempPath, JsonConvert.SerializeObject(records, Formatting.Indented));
                if (!File.Exists(fullPath))
                {
                    File.Move(tempPath, fullPath);
                    return;
                }

                try { File.Replace(tempPath, fullPath, backupPath, true); }
                catch (PlatformNotSupportedException) { ReplaceWithBackup(fullPath, tempPath, backupPath); }
                catch (IOException) { ReplaceWithBackup(fullPath, tempPath, backupPath); }
            }
        }

        private static void ReplaceWithBackup(string fullPath, string tempPath, string backupPath)
        {
            if (File.Exists(backupPath)) File.Delete(backupPath);
            File.Copy(fullPath, backupPath, true);
            var oldPath = fullPath + ".old";
            if (File.Exists(oldPath)) File.Delete(oldPath);
            File.Move(fullPath, oldPath);
            try
            {
                File.Move(tempPath, fullPath);
                if (File.Exists(oldPath)) File.Delete(oldPath);
            }
            catch
            {
                if (!File.Exists(fullPath) && File.Exists(oldPath)) File.Move(oldPath, fullPath);
                throw;
            }
        }
    }
}
