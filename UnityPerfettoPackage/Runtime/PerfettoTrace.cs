using System;
using System.IO;
using UnityEngine;

namespace Hamersoft.UnityPerfetto
{
    public static class PerfettoTrace
    {
        public static string GetDefaultTraceDirectory()
        {
            return Application.persistentDataPath;
        }

        public static string MakeTracePath(string directory = null, string filePrefix = "unityperfetto")
        {
            var dir = string.IsNullOrWhiteSpace(directory) ? GetDefaultTraceDirectory() : directory;
            var prefix = string.IsNullOrWhiteSpace(filePrefix) ? "unityperfetto" : filePrefix.Trim();
            var name = prefix + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".pftrace";
            return Path.Combine(dir, name);
        }

        public static PerfettoStatus StopSessionAndSave(out string savedPath, out string error, string directory = null, string filePrefix = "unityperfetto")
        {
            savedPath = null;
            error = null;
            try
            {
                var dir = string.IsNullOrWhiteSpace(directory) ? GetDefaultTraceDirectory() : directory;
                if (string.IsNullOrWhiteSpace(dir))
                {
                    error = "Trace directory is required.";
                    Perfetto.SetLastError(error);
                    return PerfettoStatus.InvalidArgument;
                }

                Directory.CreateDirectory(dir);
                var path = MakeTracePath(dir, filePrefix);

                var status = Perfetto.StopSessionToFile(path);
                if (status == PerfettoStatus.Ok)
                {
                    savedPath = path;
                    return PerfettoStatus.Ok;
                }

                var bytesStatus = Perfetto.StopSession(out var bytes);
                if (bytesStatus == PerfettoStatus.Ok && bytes != null && bytes.Length > 0)
                {
                    File.WriteAllBytes(path, bytes);
                    savedPath = path;
                    return PerfettoStatus.Ok;
                }

                error = "StopSessionToFile failed: " + status + "; StopSession failed: " + bytesStatus + " (" + Perfetto.LastError + ")";
                Perfetto.SetLastError(error);
                return status != PerfettoStatus.Ok ? status : bytesStatus;
            }
            catch (Exception e)
            {
                error = "Failed to save Perfetto trace: " + e.Message;
                Perfetto.SetLastError(error);
                return PerfettoStatus.Internal;
            }
        }
    }
}
