using System;
using System.IO;
using MelonLoader.Utils;
using TimingShow.Update;

namespace TimingShow.Melon
{
    internal static class MelonPaths
    {
        private const string UserLibsDirectoryName = "UserLibs";
        private const string CoreDirectoryName = "TimingShow";

        private static readonly string[] CoreFileNames = { "TimingShow.dll", "TimingShow.UI.dll", "TimingShow.Updater.dll", "lang.json" };

        public static string CoreDirectory
        {
            get { return Path.Combine(MelonEnvironment.GameRootDirectory, UserLibsDirectoryName, CoreDirectoryName); }
        }

        public static void MigrateLegacyCore(string modPath)
        {
            string coreDirectory = CoreDirectory;
            foreach (string fileName in CoreFileNames)
            {
                string source = Path.Combine(modPath, fileName);
                if (!File.Exists(source)) continue;

                string target = Path.Combine(coreDirectory, fileName);
                if (File.Exists(target)) continue;

                Directory.CreateDirectory(coreDirectory);
                File.Move(source, target);
            }

            foreach (string fileName in CoreFileNames)
            {
                RemoveLeftover(Path.Combine(modPath, fileName), Path.Combine(coreDirectory, fileName));
            }
        }

        private static void RemoveLeftover(string leftover, string installed)
        {
            if (!File.Exists(leftover) || !File.Exists(installed)) return;
            if (new FileInfo(leftover).Length != new FileInfo(installed).Length) return;
            if (!string.Equals(PendingUpdateFile.ComputeHash(leftover), PendingUpdateFile.ComputeHash(installed), StringComparison.OrdinalIgnoreCase)) return;

            try
            {
                File.Delete(leftover);
            }
            catch (IOException)
            {
            }
        }
    }
}
