using System;

namespace TimingShow
{
    internal sealed class DelegateLogger : IModLogger
    {
        private readonly Action<string> _log;
        private readonly Action<string> _warning;
        private readonly Action<string> _error;

        public DelegateLogger(Action<string> log, Action<string> error)
            : this(log, log, error)
        {
        }

        public DelegateLogger(Action<string> log, Action<string> warning, Action<string> error)
        {
            _log = log;
            _warning = warning;
            _error = error;
        }

        public void Log(string message)
        {
            if (_log != null) _log(message);
        }

        public void Warning(string message)
        {
            if (_warning != null) _warning(message);
        }

        public void Error(string message)
        {
            if (_error != null) _error(message);
        }
    }
}
