using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace TimingShow.Components
{
    internal static class ComponentHost
    {
        internal const int CurrentApiVersion = 1;
        internal const string FilePrefix = "TS.Component.";
        internal const string FileExtension = ".dll";

        internal const string UiId = "ui";
        internal const string CalcId = "calc";
        internal const int MaxFaults = 3;
        private static readonly string[] RequiredIds = { CalcId };
        private static readonly string[] OptionalIds = { UiId };
        private static readonly List<ComponentInfo> Loaded = new List<ComponentInfo>();
        private static readonly Dictionary<string, int> Faults = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private static readonly List<string> Directories = new List<string>();
        private static string _directory;
        private static bool _initialized;
        private static bool _resolverHooked;
        private static string _error;

        internal static string DirectoryPath
        {
            get { return _directory; }
        }

        internal static bool Initialized
        {
            get { return _initialized; }
        }

        internal static string LastError
        {
            get { return _error; }
        }

        private static bool VerboseEnabled
        {
            get { Settings settings = ModContext.Settings; return settings != null && settings.Debug_ComponentVerbose; }
        }

        private static bool IgnoreApiVersion
        {
            get { Settings settings = ModContext.Settings; return settings != null && settings.Debug_ComponentIgnoreApiVersion; }
        }

        private static bool NoAutoDisable
        {
            get { Settings settings = ModContext.Settings; return settings != null && settings.Debug_ComponentNoAutoDisable; }
        }

        internal static void Initialize(string directory)
        {
            if (_initialized) return;
            _initialized = true;
            _directory = directory;
            Directories.Clear();
            AddDirectory(directory);
            AddDirectory(ModContext.ComponentsFallbackPath);
            EnsureResolver();
            VLog("directories: " + string.Join(", ", Directories.ToArray()));
            LoadAll();
        }

        internal static string FilePath(string id)
        {
            return string.IsNullOrEmpty(_directory) || string.IsNullOrEmpty(id) ? null : Path.Combine(_directory, FilePrefix + id + FileExtension);
        }

        internal static ComponentInfo Find(string id)
        {
            for (int i = 0; i < Loaded.Count; i++)
            {
                if (string.Equals(Loaded[i].Id, id, StringComparison.OrdinalIgnoreCase)) return Loaded[i];
            }
            return null;
        }

        internal static bool IsAvailable(string id)
        {
            ComponentInfo info = Find(id);
            return info != null && info.Loaded;
        }

        internal static Assembly GetAssembly(string id)
        {
            ComponentInfo info = Find(id);
            return info == null ? null : info.Assembly;
        }

        internal static string GetError(string id)
        {
            ComponentInfo info = Find(id);
            return info == null ? null : info.Error;
        }

        internal static void Reset()
        {
            Loaded.Clear();
            Faults.Clear();
            _initialized = false;
            _error = null;
        }

        internal static bool Reload(string id)
        {
            ComponentInfo info = Find(id);
            string path = FilePath(id);
            if (info != null && (!File.Exists(path) || string.IsNullOrEmpty(path)) && !string.IsNullOrEmpty(info.Path)) path = info.Path;
            if (info != null) Loaded.Remove(info);
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                LoadFile(Path.Combine(_directory ?? string.Empty, FilePrefix + id + FileExtension));
                return false;
            }
            LoadFile(path);
            return IsAvailable(id);
        }

        internal static string MissingRequired()
        {
            List<string> missing = new List<string>();
            for (int i = 0; i < RequiredIds.Length; i++)
            {
                if (!IsAvailable(RequiredIds[i])) missing.Add(RequiredIds[i]);
            }
            for (int i = 0; i < Loaded.Count; i++)
            {
                if (!Loaded[i].Required || Loaded[i].Loaded) continue;
                if (!missing.Contains(Loaded[i].Id)) missing.Add(Loaded[i].Id);
            }
            return missing.Count == 0 ? null : string.Join(", ", missing.ToArray());
        }

        internal static string FirstMissingRequiredFile()
        {
            for (int i = 0; i < RequiredIds.Length; i++)
            {
                if (!IsAvailable(RequiredIds[i])) return FilePrefix + RequiredIds[i] + FileExtension;
            }
            return null;
        }

        internal static ComponentInfo[] All()
        {
            return Loaded.ToArray();
        }

        internal static string[] RequiredComponentIds
        {
            get { return (string[])RequiredIds.Clone(); }
        }

        internal static string[] OptionalComponentIds
        {
            get { return (string[])OptionalIds.Clone(); }
        }

        internal static string DisplayFileName(string id)
        {
            if (string.Equals(id, UiId, StringComparison.OrdinalIgnoreCase)) return FilePrefix + "UI" + FileExtension;
            if (string.Equals(id, CalcId, StringComparison.OrdinalIgnoreCase)) return FilePrefix + "Calc" + FileExtension;
            return FilePrefix + id + FileExtension;
        }

        internal static string MissingRequiredDetail()
        {
            string missing = MissingRequired();
            if (string.IsNullOrEmpty(missing)) return null;
            string id = missing.Split(',')[0].Trim();
            ComponentInfo info = Find(id);
            string fileName = info != null && !string.IsNullOrEmpty(info.FileName) ? info.FileName : DisplayFileName(id);
            string error = info == null ? null : info.Error;
            return string.IsNullOrEmpty(error) ? fileName : fileName + ": " + error;
        }

        internal static int FaultCount(string id)
        {
            int count;
            return Faults.TryGetValue(id, out count) ? count : 0;
        }

        internal static void MarkFaulted(string id, string message)
        {
            ComponentInfo info = Find(id);
            if (info == null)
            {
                Log("Fault in unknown component " + id + ": " + message);
                return;
            }

            int count;
            Faults.TryGetValue(id, out count);
            count++;
            Faults[id] = count;
            if (string.IsNullOrEmpty(info.Error)) info.Error = message;
            if (count >= MaxFaults && !NoAutoDisable)
            {
                info.Assembly = null;
                info.Error = "disabled after repeated faults: " + message;
                Log(info.FileName + " disabled after " + count + " faults: " + message);
                return;
            }
            if (count >= MaxFaults) Log(info.FileName + " fault " + count + "/" + MaxFaults + " (auto-disable off): " + message);
            else Log(info.FileName + " fault " + count + "/" + MaxFaults + ": " + message);
        }

        private static void AddDirectory(string directory)
        {
            if (string.IsNullOrEmpty(directory)) return;
            for (int i = 0; i < Directories.Count; i++)
            {
                if (string.Equals(Directories[i], directory, StringComparison.OrdinalIgnoreCase)) return;
            }
            Directories.Add(directory);
        }

        private static void LoadAll()
        {
            for (int i = 0; i < Directories.Count; i++)
            {
                string directory = Directories[i];
                try
                {
                    if (!Directory.Exists(directory))
                    {
                        Log("Component directory not found: " + directory);
                        continue;
                    }

                    string[] files = Directory.GetFiles(directory, FilePrefix + "*" + FileExtension);
                    Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                    VLog("scanning " + directory + ": " + files.Length + " candidate file(s)");
                    for (int j = 0; j < files.Length; j++) LoadFileIfNew(files[j]);
                }
                catch (Exception e)
                {
                    _error = e.GetType().Name + ": " + e.Message;
                    Log("Component scan failed in " + directory + ": " + _error);
                }
            }
        }

        private static void LoadFileIfNew(string path)
        {
            string fileName = Path.GetFileName(path);
            string id = fileName.Substring(FilePrefix.Length, fileName.Length - FilePrefix.Length - FileExtension.Length);
            ComponentInfo existing = Find(id);
            if (existing != null && existing.Loaded)
            {
                VLog("skipping " + fileName + " (already loaded from " + (existing.Path ?? "unknown") + ")");
                return;
            }
            if (existing != null) Loaded.Remove(existing);
            LoadFile(path);
        }

        private static void LoadFile(string path)
        {
            string fileName = Path.GetFileName(path);
            string id = fileName.Substring(FilePrefix.Length, fileName.Length - FilePrefix.Length - FileExtension.Length);
            ComponentInfo info = new ComponentInfo { Id = id, FileName = fileName };
            Loaded.Add(info);

            try
            {
                info.Path = path;
                byte[] bytes = File.ReadAllBytes(path);
                VLog("loading " + fileName + " (" + bytes.Length + " bytes)");
                Assembly assembly = Assembly.Load(bytes);
                info.Assembly = assembly;

                Dictionary<string, string> metadata = ReadMetadata(assembly);
                ApplyMetadata(info, metadata);
                VLog("metadata " + fileName + ": id=" + info.Id + ", name=" + info.Name + ", required=" + info.Required + ", api=" + info.ApiVersion);
                Validate(info);
                Hook(info);
                if (info.Loaded) VLog("loaded " + info.Id + " from " + fileName);
            }
            catch (Exception e)
            {
                info.Assembly = null;
                info.Error = e.GetType().Name + ": " + e.Message;
                Log("Failed to load component " + fileName + ": " + info.Error);
            }
        }

        private static Dictionary<string, string> ReadMetadata(Assembly assembly)
        {
            Dictionary<string, string> result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            object[] attributes = assembly.GetCustomAttributes(typeof(AssemblyMetadataAttribute), false);
            for (int i = 0; i < attributes.Length; i++)
            {
                AssemblyMetadataAttribute attribute = attributes[i] as AssemblyMetadataAttribute;
                if (attribute == null || string.IsNullOrEmpty(attribute.Key)) continue;
                result[attribute.Key] = attribute.Value;
            }
            return result;
        }

        private static void ApplyMetadata(ComponentInfo info, Dictionary<string, string> metadata)
        {
            string value;
            if (metadata.TryGetValue("TsComponent.Id", out value) && !string.IsNullOrEmpty(value)) info.Id = value;
            if (metadata.TryGetValue("TsComponent.Name", out value)) info.Name = value;
            if (metadata.TryGetValue("TsComponent.Required", out value)) info.Required = string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);

            if (!metadata.TryGetValue("TsComponent.ApiVersion", out value) || !int.TryParse(value, out info.ApiVersion))
                info.ApiVersion = CurrentApiVersion;
        }

        private static void Validate(ComponentInfo info)
        {
            if (info.ApiVersion == CurrentApiVersion) return;
            if (IgnoreApiVersion)
            {
                VLog("ignoring api version mismatch for " + info.FileName + ": " + info.ApiVersion + ", expected " + CurrentApiVersion);
                return;
            }
            info.Error = "component api version " + info.ApiVersion + ", expected " + CurrentApiVersion;
        }

        private static void Hook(ComponentInfo info)
        {
            if (!string.Equals(info.Id, "calc", StringComparison.OrdinalIgnoreCase) || !info.Loaded) return;
            try
            {
                Type environment = info.Assembly.GetType("TimingShow.CalcEnvironment", false);
                if (environment == null)
                {
                    VLog("no CalcEnvironment type in " + info.FileName);
                    return;
                }
                SetProbe(environment, "R150", () => HitMarginCompat.IsR150);
                SetProbe(environment, "XPerfect", () => Bridge.XPerfectBridge.IsXPerfect());
                VLog("calc probes configured from " + info.FileName);
            }
            catch (Exception e)
            {
                info.Error = "failed to configure component: " + e.GetType().Name + ": " + e.Message;
            }
        }

        private static void SetProbe(Type environment, string name, Func<bool> probe)
        {
            PropertyInfo property = environment.GetProperty(name, BindingFlags.Public | BindingFlags.Static);
            if (property != null && property.CanWrite) property.SetValue(null, probe, null);
        }

        private static void EnsureResolver()
        {
            if (_resolverHooked) return;
            _resolverHooked = true;
            AppDomain.CurrentDomain.AssemblyResolve += Resolve;
        }

        private static Assembly Resolve(object sender, ResolveEventArgs args)
        {
            string name;
            try
            {
                name = new AssemblyName(args.Name).Name;
            }
            catch
            {
                return null;
            }

            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                if (string.Equals(assemblies[i].GetName().Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    VLog("resolved assembly " + name + " from loaded assemblies");
                    return assemblies[i];
                }
            }
            if (name != null && (name.StartsWith(FilePrefix, StringComparison.OrdinalIgnoreCase) || string.Equals(name, "TimingShow", StringComparison.OrdinalIgnoreCase)))
            {
                VLog("assembly resolve miss: " + name);
            }
            return null;
        }

        private static void VLog(string message)
        {
            if (!VerboseEnabled) return;
            Log(message);
        }

        private static void Log(string message)
        {
            if (ModContext.Logger != null) ModContext.Logger.Log("[components] " + message);
        }
    }
}
