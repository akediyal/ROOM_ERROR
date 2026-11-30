using System;
using System.IO;
using UnityEngine;

namespace RoomError
{
    /// <summary>
    /// Writes warnings, errors and exceptions to persistentDataPath/roomerror_log.txt so device test sessions
    /// can be inspected with `adb pull` even when the phone's logcat rate limiter drops Unity's lines.
    /// </summary>
    public static class DeviceLog
    {
        static StreamWriter writer;
        public static string PathOnDevice { get; private set; }

        public static void Start()
        {
            if (writer != null) return;
            try
            {
                PathOnDevice = Path.Combine(Application.persistentDataPath, "roomerror_log.txt");
                writer = new StreamWriter(PathOnDevice, false) { AutoFlush = true };
                writer.WriteLine($"ROOM//ERROR {Application.version} {SystemInfo.deviceModel} {SystemInfo.operatingSystem} {SystemInfo.graphicsDeviceName} {DateTime.Now:O}");
                Application.logMessageReceivedThreaded += OnLog;
            }
            catch { writer = null; }
        }

        public static void Info(string message) => Write("INFO", message, null);

        static void OnLog(string condition, string stack, LogType type)
        {
            if (type == LogType.Log) { if (condition.StartsWith("[ROOM//ERROR]")) Write("INFO", condition, null); return; }
            Write(type.ToString().ToUpperInvariant(), condition, type == LogType.Exception || type == LogType.Error ? stack : null);
        }

        static readonly object gate = new object();
        static void Write(string level, string message, string stack)
        {
            if (writer == null) return;
            lock (gate)
            {
                writer.WriteLine($"{Time.realtimeSinceStartup,8:0.0} {level} {message}");
                if (!string.IsNullOrEmpty(stack)) writer.WriteLine(stack.TrimEnd());
            }
        }
    }
}
