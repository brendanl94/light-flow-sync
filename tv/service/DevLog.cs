#if SELF_TEST
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace LightFlowSync.Service
{
    /// <summary>
    /// Development build only: the service's recent log lines, numbered, for the
    /// launcher to post to the computer it reports to. A test on the TV then shows
    /// what the service did while the menu was closed. The log never holds keys.
    /// </summary>
    internal sealed class DevLog
    {
        public const int Lines = 80, LineLength = 200;
        private readonly Queue<string> _lines = new Queue<string>();
        private long _next = 1;

        public void Add(string message)
        {
            string text = (message ?? "").Replace('\n', ' ').Replace('\t', ' ');
            if (text.Length > LineLength) text = text.Substring(0, LineLength);
            lock (_lines)
            {
                _lines.Enqueue(_next++.ToString(CultureInfo.InvariantCulture) + "\t" + DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + "\t" + text);
                while (_lines.Count > Lines) _lines.Dequeue();
            }
        }

        /// <summary>"number TAB time TAB message" per line, oldest first.</summary>
        public string Text()
        {
            lock (_lines) return string.Join("\n", _lines.ToArray());
        }
    }
}
#endif
