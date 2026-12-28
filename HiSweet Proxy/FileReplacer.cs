using System;
using System.Collections.Generic;
using System.Text;

namespace HiSweet_Proxy
{
    internal class FileReplacer
    {
        public static HiSuitePatcher.PatchStatus BackUpFile(string filename)
        {
            if (string.IsNullOrEmpty(filename) || !File.Exists(filename))
                return HiSuitePatcher.PatchStatus.Failed;

            try
            {
                string? dir = Path.GetDirectoryName(filename);
                string backupName = Path.GetFileNameWithoutExtension(filename) + "_o" + Path.GetExtension(filename);
                string backupPath = Path.Combine(dir ?? "", backupName);

                if (!File.Exists(backupPath))
                {
                    File.Copy(filename, backupPath, true);   // true = overwrite if it exists
                }
                return HiSuitePatcher.PatchStatus.Success;
            }
            catch (IOException) { return HiSuitePatcher.PatchStatus.AccessDenied; }
            catch (UnauthorizedAccessException) { return HiSuitePatcher.PatchStatus.AccessDenied; }
        }

        public static HiSuitePatcher.PatchStatus ReStoreBackup(string originalname)
        {
            if (string.IsNullOrEmpty(originalname))
                return HiSuitePatcher.PatchStatus.Failed;

            try
            {
                string? dir = Path.GetDirectoryName(originalname);
                string backupName = Path.GetFileNameWithoutExtension(originalname) + "_o" + Path.GetExtension(originalname);
                string backupPath = Path.Combine(dir ?? "", backupName);

                if (!File.Exists(backupPath))
                    return HiSuitePatcher.PatchStatus.Success;   // no backup to restore from

                File.Copy(backupPath, originalname, true);       // overwrite the patched file
                return HiSuitePatcher.PatchStatus.Success;
            }
            catch (IOException) { return HiSuitePatcher.PatchStatus.AccessDenied; }
            catch (UnauthorizedAccessException) { return HiSuitePatcher.PatchStatus.AccessDenied; }
        }

        public static HiSuitePatcher.PatchStatus ReplaceFileBytes(string filename, List<byte[]> Seek, List<byte[]> Replace)
        {
            try
            {
                if (Seek == null || Replace == null || Seek.Count != Replace.Count)
                    return HiSuitePatcher.PatchStatus.Failed;

                // Quick lookup so most bytes are skipped with one array access
                var isFirstByte = new bool[256];
                foreach (var s in Seek)
                {
                    if (s == null || s.Length == 0)
                        return HiSuitePatcher.PatchStatus.Failed;

                    isFirstByte[s[0]] = true;
                }

                byte[] data = File.ReadAllBytes(filename);
                var output = new MemoryStream(data.Length + 1024);
                ReadOnlySpan<byte> span = data;

                int copyFrom = 0;   // start of the not-yet-copied region
                int i = 0;
                bool changed = false;

                while (i < data.Length)
                {
                    if (!isFirstByte[data[i]]) { i++; continue; }

                    int match = -1;
                    for (int k = 0; k < Seek.Count; k++)
                    {
                        var pattern = Seek[k];
                        if (pattern.Length <= data.Length - i &&
                            span.Slice(i, pattern.Length).SequenceEqual(pattern))
                        {
                            match = k;
                            break;
                        }
                    }

                    if (match < 0) { i++; continue; }

                    output.Write(data, copyFrom, i - copyFrom);   // untouched bytes before the match
                    output.Write(Replace[match], 0, Replace[match].Length);
                    i += Seek[match].Length;
                    copyFrom = i;
                    changed = true;
                }

                if (!changed) return HiSuitePatcher.PatchStatus.Success;   // nothing found, file left untouched

                output.Write(data, copyFrom, data.Length - copyFrom);   // tail

                using (var fs = new FileStream(filename, FileMode.Create, FileAccess.Write))
                    fs.Write(output.GetBuffer(), 0, (int)output.Length);

                return HiSuitePatcher.PatchStatus.Success;
            }
            catch
            {

            }

            return HiSuitePatcher.PatchStatus.AccessDenied;
        }
    }
}
