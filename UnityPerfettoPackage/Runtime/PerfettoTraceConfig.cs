using System;
using System.IO;
using UnityEngine;

namespace Hamersoft.UnityPerfetto
{
    /// <summary>
    /// Helpers for loading a binary Perfetto TraceConfig (.binpb/.pb) for Perfetto.StartSession(byte[]).
    /// All loaders are runtime-safe and never throw; errors are returned as PerfettoStatus
    /// and published to Perfetto.LastError.
    /// </summary>
    public static class PerfettoTraceConfig
    {
        public const int MaxConfigBytes = 1024 * 1024;
        public const float DefaultTimeoutSeconds = 10f;

        /// <summary>
        /// Validates basic constraints on serialized TraceConfig bytes. Does not parse the
        /// protobuf itself; native StartSession decides structural validity.
        /// </summary>
        public static PerfettoStatus ValidateConfigBytes(byte[] config, out string error)
        {
            if (config == null) return Invalid("TraceConfig bytes are null.", out error);
            if (config.Length == 0) return Invalid("TraceConfig bytes are empty.", out error);
            if (config.Length > MaxConfigBytes)
                return Invalid($"TraceConfig exceeds {MaxConfigBytes} bytes ({config.Length}).", out error);

            error = null;
            return PerfettoStatus.Ok;
        }

        /// <summary>
        /// Validates that a remote config URI is absolute http or https.
        /// </summary>
        public static PerfettoStatus ValidateHttpUri(string uri, out string error)
        {
            if (!string.IsNullOrWhiteSpace(uri) &&
                Uri.TryCreate(uri, UriKind.Absolute, out var parsed) &&
                (parsed.Scheme == Uri.UriSchemeHttp || parsed.Scheme == Uri.UriSchemeHttps) &&
                !string.IsNullOrEmpty(parsed.Host))
            {
                error = null;
                return PerfettoStatus.Ok;
            }

            return Invalid("A valid absolute http/https URI is required.", out error);
        }

        public static PerfettoStatus TryLoadFromFile(string path, out byte[] config)
        {
            return TryLoadFromFile(path, out config, out _);
        }

        public static PerfettoStatus TryLoadFromFile(string path, out byte[] config, out string error)
        {
            config = null;
            if (string.IsNullOrWhiteSpace(path))
                return Fail("TraceConfig file path is required.", out error);

            try
            {
                if (!File.Exists(path))
                    return Fail("TraceConfig file not found: " + path, out error);

                var bytes = File.ReadAllBytes(path);
                var status = ValidateConfigBytes(bytes, out error);
                if (status != PerfettoStatus.Ok)
                {
                    PublishFailure(error);
                    return status;
                }

                config = bytes;
                return PerfettoStatus.Ok;
            }
            catch (Exception e) when (IsExpectedIoException(e))
            {
                return Fail("Failed to read TraceConfig file: " + e.Message, out error, PerfettoStatus.Internal);
            }
        }

        public static PerfettoStatus TryLoadFromResources(string resourcePath, out byte[] config)
        {
            return TryLoadFromResources(resourcePath, out config, out _);
        }

        public static PerfettoStatus TryLoadFromResources(string resourcePath, out byte[] config, out string error)
        {
            config = null;
            if (string.IsNullOrWhiteSpace(resourcePath))
                return Fail("TraceConfig Resources path is required.", out error);

            try
            {
                var asset = Resources.Load<TextAsset>(resourcePath);
                if (asset == null)
                    return Fail("TraceConfig Resources TextAsset not found: " + resourcePath, out error);

                var bytes = asset.bytes;
                var status = ValidateConfigBytes(bytes, out error);
                if (status != PerfettoStatus.Ok)
                {
                    PublishFailure(error);
                    return status;
                }

                config = bytes;
                return PerfettoStatus.Ok;
            }
            catch (Exception e)
            {
                return Fail("Failed to load TraceConfig resource: " + e.Message, out error, PerfettoStatus.Internal);
            }
        }

        public static PerfettoStatus StartSessionFromFile(string path, out string error)
        {
            var status = TryLoadFromFile(path, out var config, out error);
            if (status != PerfettoStatus.Ok) return status;

            status = Perfetto.StartSession(config);
            if (status != PerfettoStatus.Ok) error = Perfetto.LastError;
            return status;
        }

        public static PerfettoStatus StartSessionFromResources(string resourcePath, out string error)
        {
            var status = TryLoadFromResources(resourcePath, out var config, out error);
            if (status != PerfettoStatus.Ok) return status;

            status = Perfetto.StartSession(config);
            if (status != PerfettoStatus.Ok) error = Perfetto.LastError;
            return status;
        }

        private static PerfettoStatus Invalid(string message, out string error)
        {
            error = message;
            return PerfettoStatus.InvalidArgument;
        }

        private static PerfettoStatus Fail(string message, out string error, PerfettoStatus status = PerfettoStatus.InvalidArgument)
        {
            error = message;
            PublishFailure(error);
            return status;
        }

        private static void PublishFailure(string error)
        {
            Perfetto.SetLastError(error);
        }

        private static bool IsExpectedIoException(Exception e)
        {
            return e is IOException ||
                   e is UnauthorizedAccessException ||
                   e is ArgumentException ||
                   e is NotSupportedException ||
                   e is System.Security.SecurityException;
        }
    }
}
