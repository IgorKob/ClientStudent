using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ClientStudent
{
    public class FileLoggerProvider : ILoggerProvider
    {
        private readonly string _path;
        public FileLoggerProvider(string path)
        {
            _path = path;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        }
        public ILogger CreateLogger(string c) => new L(_path);
        public void Dispose() { }

        private class L : ILogger
        {
            private readonly string _p;
            private static readonly object _lock = new();
            public L(string p) => _p = p;
            public IDisposable? BeginScope<T>(T s) where T : notnull => null;
            public bool IsEnabled(LogLevel l) => true;
            public void Log<T>(LogLevel l, EventId e, T s, Exception? ex, Func<T, Exception?, string> f)
            {
                lock (_lock)
                    File.AppendAllText(_p, $"{DateTime.Now:HH:mm:ss} [{l}] {f(s, ex)} {ex?.Message}\n");
            }
        }
    }
}
