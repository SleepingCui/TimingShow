using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

namespace TimingShow.Bridge
{
    public static class JipperOverlayerBridge
    {
        private const string TagManagerTypeName = "JipperOverlayer.Overlayer.Tags.TagManager";
        private const BindingFlags StaticNonPublic = BindingFlags.Static | BindingFlags.NonPublic;
        private const BindingFlags InstanceAny = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private sealed class TagDefinition
        {
            public readonly string Name;
            public readonly MethodInfo Method;

            public TagDefinition(string name, string methodName)
            {
                Name = name;
                Method = typeof(JipperOverlayerBridge).GetMethod(methodName, BindingFlags.Public | BindingFlags.Static);
            }
        }

        private sealed class Schema
        {
            public Type ManagerType;
            public IDictionary Tags;
            public Type EntryType;
            public FieldInfo[] EntryFields;
            public object BlockOnAll;
        }

        private static readonly string[] EntryFieldNames =
        {
            "Name",
            "Method",
            "Parameters",
            "ParamNames",
            "ParamTypes",
            "Defaults",
            "RequiredCount",
            "State",
            "Compiled"
        };

        private static readonly TagDefinition[] Definitions =
        {
            new TagDefinition("TimingShowTiming", nameof(GetTiming)),
            new TagDefinition("TimingShowAngle", nameof(GetAngle)),
            new TagDefinition("TimingShowAvg", nameof(GetAvg)),
            new TagDefinition("TimingShowUR", nameof(GetUR)),
            new TagDefinition("TimingShowRatio", nameof(GetRatio))
        };

        private static readonly object Sync = new object();
        private static readonly Dictionary<string, object> RegisteredEntries = new Dictionary<string, object>(StringComparer.Ordinal);
        private static bool _active;
        private static Type _managerType;
        private static Schema _schema;

        public static void ApplySettings()
        {
            if (ModContext.Settings != null && ModContext.Settings.JipperOverlayerTagsEnabled) Start();
            else Stop();
        }

        public static void Start()
        {
            lock (Sync)
            {
                if (_active) return;
                _active = true;
                AppDomain.CurrentDomain.AssemblyLoad += OnAssemblyLoad;
            }

            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++) TryRegisterAssembly(assemblies[i]);
        }

        public static void Stop()
        {
            lock (Sync)
            {
                if (!_active) return;
                _active = false;
                AppDomain.CurrentDomain.AssemblyLoad -= OnAssemblyLoad;

                Schema schema = _schema;
                try
                {
                    if (schema != null)
                    {
                        foreach (KeyValuePair<string, object> registered in RegisteredEntries)
                        {
                            if (schema.Tags.Contains(registered.Key) && ReferenceEquals(schema.Tags[registered.Key], registered.Value))
                                schema.Tags.Remove(registered.Key);
                        }
                    }
                }
                catch (Exception e)
                {
                    LogWarning("Unable to remove TimingShow tags: " + e.Message);
                }
                finally
                {
                    RegisteredEntries.Clear();
                    _schema = null;
                    _managerType = null;
                }
            }
        }

        private static void OnAssemblyLoad(object sender, AssemblyLoadEventArgs args)
        {
            try
            {
                TryRegisterAssembly(args.LoadedAssembly);
            }
            catch (Exception e)
            {
                LogWarning("Unable to register TimingShow tags: " + e.Message);
            }
        }

        private static void TryRegisterAssembly(Assembly assembly)
        {
            if (assembly == null) return;

            Type managerType;
            try
            {
                managerType = assembly.GetType(TagManagerTypeName, false);
            }
            catch
            {
                return;
            }
            if (managerType == null) return;

            lock (Sync)
            {
                if (!_active || _managerType != null) return;

                Schema schema;
                string error;
                if (!TryCreateSchema(managerType, out schema, out error))
                {
                    _managerType = managerType;
                    LogWarning("TimingShow tags are unavailable because this JipperOverlayer version is unsupported: " + error);
                    return;
                }

                _schema = schema;
                _managerType = managerType;
                RegisterEntries(schema);
            }
        }

        private static bool TryCreateSchema(Type managerType, out Schema schema, out string error)
        {
            schema = null;
            error = null;

            Type entryType = managerType.GetNestedType("TagEntry", BindingFlags.NonPublic | BindingFlags.Public);
            FieldInfo tagsField = managerType.GetField("Tags", StaticNonPublic);
            if (entryType == null || tagsField == null)
            {
                error = "TagEntry or Tags was not found.";
                return false;
            }

            FieldInfo[] entryFields = new FieldInfo[EntryFieldNames.Length];
            for (int i = 0; i < EntryFieldNames.Length; i++)
            {
                entryFields[i] = entryType.GetField(EntryFieldNames[i], InstanceAny);
                if (entryFields[i] == null)
                {
                    error = "TagEntry." + EntryFieldNames[i] + " was not found.";
                    return false;
                }
            }

            Type stateType = entryFields[7].FieldType;
            object blockOnAll;
            try
            {
                if (!stateType.IsEnum) throw new ArgumentException("TagEntry.State is not an enum.");
                blockOnAll = Enum.Parse(stateType, "BlockOnAll", false);
            }
            catch (Exception e)
            {
                error = "TagState.BlockOnAll is unavailable: " + e.Message;
                return false;
            }

            IDictionary tags = tagsField.GetValue(null) as IDictionary;
            if (tags == null)
            {
                error = "Tags is not an initialized dictionary.";
                return false;
            }

            schema = new Schema
            {
                ManagerType = managerType,
                Tags = tags,
                EntryType = entryType,
                EntryFields = entryFields,
                BlockOnAll = blockOnAll
            };
            return true;
        }

        private static void RegisterEntries(Schema schema)
        {
            List<KeyValuePair<string, object>> added = new List<KeyValuePair<string, object>>();
            try
            {
                for (int i = 0; i < Definitions.Length; i++)
                {
                    TagDefinition definition = Definitions[i];
                    if (schema.Tags.Contains(definition.Name))
                    {
                        LogWarning("TimingShow tag '" + definition.Name + "' already exists; keeping the existing tag.");
                        continue;
                    }

                    object entry = BuildEntry(schema, definition);
                    schema.Tags.Add(definition.Name, entry);
                    added.Add(new KeyValuePair<string, object>(definition.Name, entry));
                }
            }
            catch (Exception e)
            {
                for (int i = 0; i < added.Count; i++)
                {
                    KeyValuePair<string, object> registered = added[i];
                    if (schema.Tags.Contains(registered.Key) && ReferenceEquals(schema.Tags[registered.Key], registered.Value))
                        schema.Tags.Remove(registered.Key);
                }
                LogWarning("Unable to register TimingShow tags: " + e.Message);
                return;
            }

            for (int i = 0; i < added.Count; i++)
                RegisteredEntries[added[i].Key] = added[i].Value;

            if (added.Count > 0)
            {
                string[] names = new string[added.Count];
                for (int i = 0; i < added.Count; i++) names[i] = added[i].Key;
                ModContext.Logger?.Log("[JipperOverlayer] Registered tags: " + string.Join(", ", names));
            }
        }

        private static object BuildEntry(Schema schema, TagDefinition definition)
        {
            MethodInfo method = definition.Method;
            if (method == null) throw new MissingMethodException(typeof(JipperOverlayerBridge).FullName, definition.Name);

            ParameterInfo[] parameters = method.GetParameters();
            string[] names = new string[parameters.Length];
            Type[] types = new Type[parameters.Length];
            object[] defaults = new object[parameters.Length];
            int requiredCount = 0;
            for (int i = 0; i < parameters.Length; i++)
            {
                ParameterInfo parameter = parameters[i];
                names[i] = parameter.Name;
                types[i] = parameter.ParameterType;
                if (parameter.HasDefaultValue)
                    defaults[i] = parameter.DefaultValue;
                else
                {
                    defaults[i] = DBNull.Value;
                    requiredCount++;
                }
            }

            object entry = Activator.CreateInstance(schema.EntryType, true);
            object[] values =
            {
                definition.Name,
                method,
                parameters,
                names,
                types,
                defaults,
                requiredCount,
                schema.BlockOnAll,
                null
            };
            for (int i = 0; i < schema.EntryFields.Length; i++) schema.EntryFields[i].SetValue(entry, values[i]);
            return entry;
        }

        private static void LogWarning(string message)
        {
            IModLogger logger = ModContext.Logger;
            if (logger != null) logger.Warning("[JipperOverlayer] " + message);
        }

        public static double GetTiming(int player = 0) => Players.Get(player).LastTiming;

        public static double GetAngle(int player = 0) => Players.Get(player).LastAngle;

        public static double GetAvg(int player = 0) => Players.Get(player).Recent.Mean();

        public static double GetUR(int player = 0) => Players.Get(player).Ur.StdDev();

        public static string GetRatio(int player = 0) => Calc.GetRatioText(Players.Get(player));
    }
}
