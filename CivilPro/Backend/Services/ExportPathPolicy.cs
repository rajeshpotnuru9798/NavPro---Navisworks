using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace CivilPro.Export
{
    // No Autodesk dependencies: independently testable output safety rules.
    public sealed class ExportPathPolicy
    {
        private readonly string folder;
        private readonly HashSet<string> sources;
        private readonly HashSet<string> reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly ExportCollision collision;
        public ExportPathPolicy(string folder, IEnumerable<string> sources, ExportCollision collision)
        {
            this.folder = Path.GetFullPath(folder);
            this.sources = new HashSet<string>(sources.Where(s => !string.IsNullOrEmpty(s)).Select(Path.GetFullPath), StringComparer.OrdinalIgnoreCase);
            this.collision = collision;
        }
        public static string SafeName(string name)
        {
            name = Regex.Replace(name ?? "", "[<>:\"/\\\\|?*\\x00-\\x1f]", "_").Trim().TrimEnd('.', ' ');
            if (name.Length == 0) name = "Export";
            if (Regex.IsMatch(name.Split('.')[0], "^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])$", RegexOptions.IgnoreCase)) name = "_" + name;
            return name.Length > 110 ? name.Substring(0, 110) : name;
        }
        public string Reserve(string name, string extension)
        {
            if (extension != ".dwg" && extension != ".pdf" && extension != ".csv") throw new ArgumentException("Unsupported output type.");
            string stem = SafeName(name), path = Path.Combine(folder, stem + extension);
            // Never replace any selected source, even if Replace was requested.
            if (sources.Contains(path)) throw new IOException("Output would overwrite a source drawing: " + path);
            bool exists = File.Exists(path) || reserved.Contains(path);
            if (exists && collision == ExportCollision.Skip) return null;
            if (reserved.Contains(path) || (exists && collision == ExportCollision.KeepBoth))
            {
                int index = 2;
                do { path = Path.Combine(folder, stem + " (" + index++ + ")" + extension); }
                while (File.Exists(path) || sources.Contains(path) || reserved.Contains(path));
            }
            reserved.Add(path);
            return path;
        }
        public static string StagingPath(string destination)
        {
            return Path.Combine(Path.GetDirectoryName(destination), ".civilpro-" + Guid.NewGuid().ToString("N") + Path.GetExtension(destination));
        }
        public void Commit(string staged, string destination)
        {
            destination = Path.GetFullPath(destination);
            if (sources.Contains(destination) || !reserved.Contains(destination)) throw new IOException("Unapproved output destination.");
            if (!File.Exists(staged) || new FileInfo(staged).Length == 0) throw new IOException("Export did not create a nonempty file.");
            string backup = null;
            if (File.Exists(destination))
            {
                if (collision != ExportCollision.ReplaceWithBackup) throw new IOException("Destination appeared during export; not overwritten.");
                string backupFolder = Path.Combine(folder, ".CivilProBackups");
                Directory.CreateDirectory(backupFolder);
                backup = Path.Combine(backupFolder, Guid.NewGuid().ToString("N") + "-" + Path.GetFileName(destination));
                File.Move(destination, backup);
            }
            try { File.Move(staged, destination); }
            catch { if (backup != null && !File.Exists(destination)) File.Move(backup, destination); throw; }
        }
    }
}
