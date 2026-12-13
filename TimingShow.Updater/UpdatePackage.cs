using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using Newtonsoft.Json.Linq;

namespace TimingShow.Update
{
    internal static class UpdatePackage
    {
        private const string CoreAssemblyName = "TimingShow.dll";
        private const string UmmLoaderAssemblyName = "TimingShow.Loader.UMM.dll";
        private const string MelonLoaderAssemblyName = "TimingShow.Loader.Melon.dll";
        private const string BootstrapAssemblyName = "TimingShow.UpdateBootstrap.dll";
        private const string InfoFileName = "Info.json";
        private const string LanguageDirectoryName = "Lang";
        private const string MelonPackageDirectory = "Mods/";
        private const string MelonCoreDirectory = "UserLibs/TimingShow/";
        private const string MelonUserLibsDirectory = "UserLibs/";
        private const string StagingModDirectory = "mod";
        private const string StagingCoreDirectory = "core";

        private static readonly string[] UmmRequiredFiles = { CoreAssemblyName, UmmLoaderAssemblyName, InfoFileName };
        private static readonly string[] MelonCoreRequiredFiles = { CoreAssemblyName };

        private static readonly string[] UmmExcludedFiles = { MelonLoaderAssemblyName, BootstrapAssemblyName };
        private static readonly string[] MelonExcludedFiles = { UmmLoaderAssemblyName, BootstrapAssemblyName, InfoFileName };

        public static bool IsApplicableFile(string relative, UpdateTarget target)
        {
            if (string.IsNullOrEmpty(relative)) return false;

            string name = Path.GetFileName(relative.Replace('/', Path.DirectorySeparatorChar));
            string[] excluded = target == UpdateTarget.Melon ? MelonExcludedFiles : UmmExcludedFiles;
            foreach (string candidate in excluded)
            {
                if (string.Equals(name, candidate, StringComparison.OrdinalIgnoreCase)) return false;
            }
            return true;
        }

        public static void Extract(string packagePath, string stagingDirectory, UpdateTarget target)
        {
            string root = PendingUpdateApplier.NormalizeDirectory(stagingDirectory);
            if (Directory.Exists(root)) Directory.Delete(root, true);
            Directory.CreateDirectory(root);

            string modStaging = Path.Combine(root, StagingModDirectory);
            string coreStaging = Path.Combine(root, StagingCoreDirectory);
            Directory.CreateDirectory(modStaging);

            using (FileStream stream = File.OpenRead(packagePath))
            using (ZipArchive archive = new ZipArchive(stream, ZipArchiveMode.Read))
            {
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    string relative = entry.FullName.Replace('\\', '/');
                    if (relative.Length == 0 || relative.EndsWith("/", StringComparison.Ordinal)) continue;

                    if (target != UpdateTarget.Melon)
                    {
                        WriteEntry(entry, modStaging, relative);
                        continue;
                    }

                    if (relative.StartsWith(MelonPackageDirectory, StringComparison.OrdinalIgnoreCase))
                    {
                        WriteEntry(entry, modStaging, relative.Substring(MelonPackageDirectory.Length));
                        continue;
                    }

                    if (relative.StartsWith(MelonCoreDirectory, StringComparison.OrdinalIgnoreCase))
                    {
                        WriteEntry(entry, coreStaging, relative.Substring(MelonCoreDirectory.Length));
                        continue;
                    }

                    if (relative.StartsWith(MelonUserLibsDirectory, StringComparison.OrdinalIgnoreCase))
                        WriteEntry(entry, coreStaging, relative.Substring(MelonUserLibsDirectory.Length));
                }
            }
        }

        public static void Verify(string stagingDirectory, string loaderPath, string corePath, UpdateRelease release, UpdateTarget target)
        {
            string modStaging = Path.Combine(stagingDirectory, StagingModDirectory);
            string coreStaging = string.IsNullOrEmpty(corePath) ? modStaging : Path.Combine(stagingDirectory, StagingCoreDirectory);

            if (target == UpdateTarget.Melon)
            {
                foreach (string required in MelonCoreRequiredFiles) RequireStagedFile(coreStaging, required);
                RequireStagedFile(modStaging, MelonLoaderAssemblyName);
                RequireLanguage(coreStaging);

                AssertAssembly(Path.Combine(coreStaging, CoreAssemblyName), null);
                AssertAssembly(Path.Combine(modStaging, MelonLoaderAssemblyName), null);
                return;
            }

            foreach (string required in UmmRequiredFiles) RequireStagedFile(modStaging, required);
            RequireLanguage(modStaging);

            AssertAssembly(Path.Combine(modStaging, CoreAssemblyName), null);

            JObject packaged = JObject.Parse(File.ReadAllText(Path.Combine(modStaging, InfoFileName), Encoding.UTF8));
            JObject installed = JObject.Parse(File.ReadAllText(Path.Combine(loaderPath, InfoFileName), Encoding.UTF8));

            if (!VersionsMatch((string)packaged["Version"], release.Version))
                throw new InvalidDataException("Package version " + (string)packaged["Version"] + " does not match release " + release.Version + ".");
            if ((string)packaged["Id"] != (string)installed["Id"])
                throw new InvalidDataException("Package belongs to a different mod: " + (string)packaged["Id"] + ".");
            if ((string)packaged["EntryMethod"] != (string)installed["EntryMethod"])
                throw new InvalidDataException("Package entry method does not match the installed mod.");
            if ((string)packaged["AssemblyName"] != (string)installed["AssemblyName"])
                throw new InvalidDataException("Package loader assembly does not match the installed mod.");

            AssertAssembly(Path.Combine(modStaging, UmmLoaderAssemblyName), (string)packaged["AssemblyName"]);
        }

        public static void WritePending(string updateRoot, string stagingDirectory, string loaderPath, string corePath, UpdateRelease release, string fromVersion, UpdateTarget target)
        {
            string root = PendingUpdateApplier.NormalizeDirectory(stagingDirectory);
            List<PendingFileEntry> files = new List<PendingFileEntry>();
            CollectFiles(Path.Combine(root, StagingModDirectory), "mod", files, target);
            if (target == UpdateTarget.Melon) CollectFiles(Path.Combine(root, StagingCoreDirectory), "core", files, target);

            if (files.Count == 0) throw new InvalidDataException("The update package contains no files to install.");
            files.Sort((left, right) => string.CompareOrdinal(left.Root + "/" + left.RelativePath, right.Root + "/" + right.RelativePath));

            PendingUpdatePlan plan = new PendingUpdatePlan
            {
                Schema = PendingUpdateFile.SchemaVersion,
                Id = target == UpdateTarget.Melon ? Updater.MelonRepositoryId : Updater.RepositoryId,
                Version = release.Version,
                FromVersion = fromVersion ?? string.Empty,
                Target = target == UpdateTarget.Melon ? "Melon" : "Umm",
                ModPath = PendingUpdateApplier.NormalizeDirectory(loaderPath),
                CorePath = target == UpdateTarget.Melon ? PendingUpdateApplier.NormalizeDirectory(corePath) : null,
                Created = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture),
                Files = files
            };
            PendingUpdateFile.Write(updateRoot, plan);
        }

        public static bool ApplyStaged(string updateRoot, string modPath)
        {
            return PendingUpdateApplier.Apply(updateRoot, modPath, Log, Error);
        }

        public static string SanitizeVersion(string version)
        {
            if (string.IsNullOrEmpty(version)) return "update";
            StringBuilder builder = new StringBuilder(version.Length);
            foreach (char character in version)
            {
                if (char.IsLetterOrDigit(character) || character == '.' || character == '-' || character == '_')
                    builder.Append(character);
            }
            return builder.Length == 0 ? "update" : builder.ToString();
        }

        public static bool TryDeleteFile(string path)
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path)) File.Delete(path);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static bool TryDeleteDirectory(string path)
        {
            try
            {
                if (Directory.Exists(path)) Directory.Delete(path, true);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static void CollectFiles(string rootDirectory, string root, List<PendingFileEntry> files, UpdateTarget target)
        {
            if (!Directory.Exists(rootDirectory)) return;

            string prefix = Path.GetFullPath(rootDirectory);
            if (!prefix.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal)) prefix += Path.DirectorySeparatorChar;
            foreach (string file in Directory.GetFiles(rootDirectory, "*", SearchOption.AllDirectories))
            {
                string relative = file.Substring(prefix.Length).Replace('\\', '/');
                if (!IsApplicableFile(relative, target)) continue;
                files.Add(new PendingFileEntry
                {
                    Root = root,
                    RelativePath = relative,
                    Size = new FileInfo(file).Length,
                    Sha256 = PendingUpdateFile.ComputeHash(file)
                });
            }
        }

        private static void WriteEntry(ZipArchiveEntry entry, string rootDirectory, string relative)
        {
            string root = Path.GetFullPath(rootDirectory);
            if (!root.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal)) root += Path.DirectorySeparatorChar;
            string destination = Path.GetFullPath(Path.Combine(root, relative));
            if (!destination.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Package entry escapes the staging directory: " + relative);

            string parent = Path.GetDirectoryName(destination);
            if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
            using (Stream input = entry.Open())
            using (FileStream output = new FileStream(destination, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                input.CopyTo(output);
            }
        }

        private static void RequireStagedFile(string directory, string fileName)
        {
            string path = Path.Combine(directory, fileName);
            if (!File.Exists(path) || new FileInfo(path).Length == 0)
                throw new InvalidDataException("Update package is missing " + fileName + ".");
        }

        private static void RequireLanguage(string directory)
        {
            string languageDirectory = Path.Combine(directory, LanguageDirectoryName);
            string[] files = Directory.Exists(languageDirectory) ? Directory.GetFiles(languageDirectory, "*.json") : new string[0];
            if (files.Length == 0) throw new InvalidDataException("Update package is missing " + LanguageDirectoryName + ".");

            foreach (string file in files) AssertLanguageFile(file);
        }

        private static void AssertLanguageFile(string path)
        {
            JObject content = JObject.Parse(File.ReadAllText(path, Encoding.UTF8));
            JObject strings = content["Strings"] as JObject;
            if (strings != null && strings.Count > 0) return;
            throw new InvalidDataException("Update package language file " + Path.GetFileName(path) + " has no Strings.");
        }

        private static void Log(string message)
        {
            ModContext.Logger?.Log(message);
        }

        private static void Error(string message)
        {
            ModContext.Logger?.Error(message);
        }

        private static bool VersionsMatch(string left, string right)
        {
            Version leftVersion, rightVersion;
            if (UpdateClient.TryParseVersion(left, out leftVersion) && UpdateClient.TryParseVersion(right, out rightVersion))
                return leftVersion == rightVersion;
            return string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
        }

        private static void AssertAssembly(string path, string expectedName)
        {
            AssemblyName name = AssemblyName.GetAssemblyName(path);
            string expected = string.IsNullOrEmpty(expectedName) ? Path.GetFileNameWithoutExtension(path) : Path.GetFileNameWithoutExtension(expectedName);
            if (!string.Equals(name.Name, expected, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Unexpected assembly " + name.Name + " in " + Path.GetFileName(path) + ".");
        }
    }
}
