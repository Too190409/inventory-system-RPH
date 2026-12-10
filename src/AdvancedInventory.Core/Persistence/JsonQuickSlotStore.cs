using System;
using System.IO;
using Newtonsoft.Json;
using AdvancedInventory.Core.Domain;

namespace AdvancedInventory.Core.Persistence
{
    public sealed class JsonQuickSlotStore
    {
        private readonly object _gate = new object();

        public QuickSlotBindings Load(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath)) throw new ArgumentException("Quick-slot path is required.", nameof(filePath));
            lock (_gate)
            {
                var fullPath = Path.GetFullPath(filePath);
                if (!File.Exists(fullPath)) return new QuickSlotBindings();
                var bindings = JsonConvert.DeserializeObject<QuickSlotBindings>(File.ReadAllText(fullPath));
                if (bindings == null) throw new InvalidDataException("Quick-slot save is empty or invalid.");
                bindings.Validate();
                return bindings;
            }
        }

        public void Save(string filePath, QuickSlotBindings bindings)
        {
            if (string.IsNullOrWhiteSpace(filePath)) throw new ArgumentException("Quick-slot path is required.", nameof(filePath));
            if (bindings == null) throw new ArgumentNullException(nameof(bindings));
            bindings.Validate();
            lock (_gate)
            {
                var fullPath = Path.GetFullPath(filePath);
                var directory = Path.GetDirectoryName(fullPath);
                if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                var tempPath = fullPath + ".tmp";
                var backupPath = fullPath + ".bak";
                File.WriteAllText(tempPath, JsonConvert.SerializeObject(bindings, Formatting.Indented));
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
