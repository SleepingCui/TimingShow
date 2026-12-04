using System.Reflection;

namespace TimingShow.Components
{
    internal sealed class ComponentInfo
    {
        public string Id;
        public string Name;
        public bool Required;
        public int ApiVersion;
        public string FileName;
        internal string Path;
        public Assembly Assembly;
        public string Error;

        public bool Loaded
        {
            get { return Assembly != null && string.IsNullOrEmpty(Error); }
        }
    }
}
