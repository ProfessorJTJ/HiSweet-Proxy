using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Text;

namespace HiSweet_Proxy
{
    internal class HiSuitePatcher
    {
        public struct Patch
        {
            public string Filename;
            public List<byte[]> Seek;
            public List<byte[]> Replace;
        }

        public class Suite_Patch
        {
            public required string[] Versions;

            public required List<Patch> Patches;
        }


        private List<Suite_Patch> patched = new List<Suite_Patch>();

        public HiSuitePatcher()
        {
            // 14.0.0.380
            AppendHiSuite1400380();

            // 17.0.0.100
            AppendHiSuite1700100();

            // 17.0.0.110
            AppendHiSuite1700110();

            // Custom Patches
            AppendCustomPatches();
        }

        public enum PatchStatus
        {
            UnSupportedVersion,
            AccessDenied,
            HiSuiteNotInstalled,
            HiSuiteCorrupted,
            Failed,
            Success
        }

        public PatchStatus StartPatch(bool isHonor = false)
        {
            string programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);

            string appDir = @"\HiSuite\";
            if (isHonor)
                appDir = @"\HonorSuite\";

            if (!Directory.Exists(programFilesX86 + appDir)) // No HiSuite
                return PatchStatus.HiSuiteNotInstalled;

            string hiSuiteDir = programFilesX86 + appDir;

            if (!File.Exists(hiSuiteDir + "RunInfo.ini")) // No version file
                return PatchStatus.HiSuiteCorrupted;

            string versionFile = File.ReadAllText(hiSuiteDir + "RunInfo.ini");

            var patch_Define = patched.FirstOrDefault(t =>
            {
                foreach(string versionNumber in t.Versions)
                {
                    if (versionFile.Contains("version=" + versionNumber))
                        return true;
                }
                return false;
            });

            if (patch_Define == null) // Versio not supported
                return PatchStatus.UnSupportedVersion;

            // Take Backup
            for (int i = 0; i < patch_Define.Patches.Count; i++) {
                string fileName = hiSuiteDir + patch_Define.Patches[i].Filename;
                var status = FileReplacer.BackUpFile(fileName);
                if (status != PatchStatus.Success)
                    return status;
            }
            //

            PatchStatus failed = PatchStatus.Success;
            for (int i = 0; i < patch_Define.Patches.Count; i++)
            {
                failed = FileReplacer.ReplaceFileBytes(hiSuiteDir + patch_Define.Patches[i].Filename, patch_Define.Patches[i].Seek, patch_Define.Patches[i].Replace);

                if (failed != PatchStatus.Success) // Patching failed
                {
                    break;
                }
            }

            if (failed != PatchStatus.Success)
            {
                // Restore back backups
                for (int i = 0; i < patch_Define.Patches.Count; i++)
                {
                    string fileName = hiSuiteDir + patch_Define.Patches[i].Filename;
                    FileReplacer.ReStoreBackup(fileName);
                }
                //
                return failed;
            }


            return PatchStatus.Success;
        }


        // 17.0.0.110
        private void AppendHiSuite1700110()
        {
            List<Patch> SuitePatches = new List<Patch>();
            Patch patch = new Patch()
            {
                Filename = "HiSuite.exe",
                Seek = new List<byte[]>()
                {
                    new byte[] { 0xC4, 0x40, 0xC6, 0x85, 0xB2, 0xFD, 0xFF, 0xFF, 0x00 }
                },
                Replace = new List<byte[]>()
                {
                    new byte[] { 0xC4, 0x40, 0xC6, 0x85, 0xB2, 0xFD, 0xFF, 0xFF, 0x01 }
                }
            };
            SuitePatches.Add(patch);

            patch = new Patch()
            {
                Filename = "httpcomponent.dll",
                Seek = new List<byte[]>()
                {
                    new byte[] { 0xE8, 0x2B, 0xFA, 0xFF, 0xFF, 0x6A, 0x00, 0x6A, 0x01 },
                    new byte[] { 0xCF, 0xE8, 0x45, 0x00, 0x00, 0x00, 0x83, 0xF8, 0x01 }
                },
                Replace = new List<byte[]>()
                {
                    new byte[] { 0xE8, 0x2B, 0xFA, 0xFF, 0xFF, 0x6A, 0x00, 0x6A, 0x00 },
                    new byte[] { 0xCF, 0xE8, 0x45, 0x00, 0x00, 0x00, 0x83, 0xF8, 0x05 }
                }
            };
            SuitePatches.Add(patch);

            Suite_Patch suite_Patch = new Suite_Patch()
            {
                Versions = new string[] { "17.0.0.110" },
                Patches = SuitePatches
            };

            patched.Add(suite_Patch);
        }

        // 17.0.0.100
        private void AppendHiSuite1700100()
        {
            List<Patch> SuitePatches = new List<Patch>();
            Patch patch = new Patch()
            {
                Filename = "HiSuite.exe",
                Seek = new List<byte[]>()
                {
                    new byte[] { 0xC4, 0x40, 0xC6, 0x85, 0xB2, 0xFD, 0xFF, 0xFF, 0x00 }
                },
                Replace = new List<byte[]>()
                {
                    new byte[] { 0xC4, 0x40, 0xC6, 0x85, 0xB2, 0xFD, 0xFF, 0xFF, 0x01 }
                }
            };
            SuitePatches.Add(patch);

            patch = new Patch()
            {
                Filename = "httpcomponent.dll",
                Seek = new List<byte[]>()
                {
                    new byte[] { 0xE8, 0x2B, 0xFA, 0xFF, 0xFF, 0x6A, 0x00, 0x6A, 0x01 },
                    new byte[] { 0xCF, 0xE8, 0x45, 0x00, 0x00, 0x00, 0x83, 0xF8, 0x01 }
                },
                Replace = new List<byte[]>()
                {
                    new byte[] { 0xE8, 0x2B, 0xFA, 0xFF, 0xFF, 0x6A, 0x00, 0x6A, 0x00 },
                    new byte[] { 0xCF, 0xE8, 0x45, 0x00, 0x00, 0x00, 0x83, 0xF8, 0x05 }
                }
            };
            SuitePatches.Add(patch);

            Suite_Patch suite_Patch = new Suite_Patch()
            {
                Versions = new string[] { "17.0.0.100" },
                Patches = SuitePatches
            };

            patched.Add(suite_Patch);
        }

        // 14.0.0.380
        private void AppendHiSuite1400380()
        {
            List<Patch> SuitePatches = new List<Patch>();
            Patch patch = new Patch()
            {
                Filename = "HiSuite.exe",
                Seek = new List<byte[]>()
                {
                     new byte[] { 0xC4, 0x40, 0xC6, 0x85, 0xB2, 0xFD, 0xFF, 0xFF, 0x00 }
                },
                Replace = new List<byte[]>()
                {
                    new byte[] { 0xC4, 0x40, 0xC6, 0x85, 0xB2, 0xFD, 0xFF, 0xFF, 0x01 }
                }
            };
            SuitePatches.Add(patch);

            patch = new Patch()
            {
                Filename = "httpcomponent.dll",
                Seek = new List<byte[]>()
                {
                    new byte[] { 0xE8, 0x02, 0xF9, 0xFF, 0xFF, 0x6A, 0x00, 0x6A, 0x01 },
                    new byte[] { 0xCF, 0xE8, 0x3C, 0x00, 0x00, 0x00, 0x83, 0xF8, 0x01 }
                },
                Replace = new List<byte[]>()
                {
                    new byte[] { 0xE8, 0x02, 0xF9, 0xFF, 0xFF, 0x6A, 0x00, 0x6A, 0x00 },
                    new byte[] { 0xCF, 0xE8, 0x3C, 0x00, 0x00, 0x00, 0x83, 0xF8, 0x05 }
                }
            };
            SuitePatches.Add(patch);

            Suite_Patch suite_Patch = new Suite_Patch()
            {
                Versions = new string[] { "14.0.0.380" },
                Patches = SuitePatches
            };

            patched.Add(suite_Patch);
        }

        // Custom Patches
        private void AppendCustomPatches()
        {
            string path = Path.Combine(Application.StartupPath, "custompatches", "patches.json");

            if (!File.Exists(path))
                return; // no custom patches to load

            try
            {
                string json = File.ReadAllText(path);
                JArray root = JArray.Parse(json);

                foreach (JObject versionEntry in root.Children<JObject>())
                {
                    List<string>? version = versionEntry["Version"]?.ToObject<string[]>()?.ToList();
                    if (version == null || version.All(string.IsNullOrWhiteSpace))
                        continue;

                    JArray? patchesArray = versionEntry["Patches"]?.Value<JArray>();

                    if (patchesArray == null)
                        continue;

                    for (int i = 0; i < version.Count; i++)
                    {
                        int indx = patched.FindIndex(t =>
                        {
                            return t.Versions.IndexOf(version[i]) != -1;
                        });

                        if (indx != -1)
                        {
                            version.RemoveAt(i);
                            i--;
                        }
                    }

                    if (version.Count < 1)
                        continue;

                    List<Patch> suitePatches = new List<Patch>();

                    foreach (JObject fileEntry in patchesArray.Children<JObject>())
                    {
                        string? filename = fileEntry["Filename"]?.Value<string>();

                        JArray? seekArray = fileEntry["Seek"]?.Value<JArray>();

                        JArray? replaceArray = fileEntry["Replace"]?.Value<JArray>();

                        if (string.IsNullOrEmpty(filename) || seekArray == null || replaceArray == null ||
                            seekArray.Count != replaceArray.Count)
                        {
                            continue; // skip malformed entry
                        }

#pragma warning disable CS8600 // Converting null literal or possible null value to non-nullable type.
                        List<byte[]> seekBytes = seekArray.Select(t => HexStringToBytes((string)t)).ToList();
                        List<byte[]> replaceBytes = replaceArray.Select(t => HexStringToBytes((string)t)).ToList();
#pragma warning restore CS8600 // Converting null literal or possible null value to non-nullable type.

                        Patch patch = new Patch()
                        {
                            Filename = filename,
                            Seek = seekBytes,
                            Replace = replaceBytes
                        };

                        suitePatches.Add(patch);
                    }

                    if (suitePatches.Count == 0)
                        continue;

                    Suite_Patch suite_Patch = new Suite_Patch()
                    {
                        Versions = version.ToArray(),
                        Patches = suitePatches
                    };

                    patched.Add(suite_Patch);
                }
            }
            catch (Exception exc)
            {
                ExceptionLogger.RegisterException(exc);
            }
        }

        // Converts a hex string like "C4 40 C6 85 B2 FD FF FF 00" into a byte array
        private byte[] HexStringToBytes(string? hex)
        {
            if (hex == null)
                return new byte[0];

            var cleaned = hex.Replace(" ", "").Replace("-", "");
            int length = cleaned.Length / 2;
            byte[] bytes = new byte[length];
            for (int i = 0; i < length; i++)
                bytes[i] = Convert.ToByte(cleaned.Substring(i * 2, 2), 16);
            return bytes;
        }
    }
}
