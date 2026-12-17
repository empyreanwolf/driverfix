using System;
using System.Diagnostics;

namespace WifiFix.Core
{
    /// <summary>
    /// The Stop button. Every long step checks this between steps; Request() also kills the program that is running right now
    /// (pnputil, expand, etc.), so a stop does not wait for it to finish.
    /// </summary>
    public static class RunCancel
    {
        static volatile bool _requested;
        static readonly object _lock = new object();
        static Process? _current;

        public static bool Requested => _requested;

        /// <summary>Call when a new operation starts.</summary>
        public static void Reset() { lock (_lock) _requested = false; }

        /// <summary>Throws if the user pressed Stop.</summary>
        public static void Check() { if (_requested) throw new OperationCanceledException("Stopped by user."); }

        public static void Request()
        {
            lock (_lock)
            {
                _requested = true;
                try { if (_current != null && !_current.HasExited) _current.Kill(); } catch { }
            }
        }

        /// <summary>Set by the process runner while a child program is running; null when none is.</summary>
        public static void SetCurrent(Process? p) { lock (_lock) _current = p; }
    }
}
