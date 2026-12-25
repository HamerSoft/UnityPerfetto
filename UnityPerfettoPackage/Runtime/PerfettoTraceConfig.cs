using System;
using System.Collections;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace Hamersoft.UnityPerfetto
{
    /// <summary>
    /// Result of an asynchronous TraceConfig load. Use Status/Error on failure, Config on success.
    /// </summary>
    public readonly struct PerfettoTraceConfigLoadResult
    {
        public readonly PerfettoStatus Status;
        public readonly byte[] Config;
        public readonly string Error;

        public PerfettoTraceConfigLoadResult(PerfettoStatus status, byte[] config, string error)
        {
            Status = status;
            Config = config;
            Error = error;
        }

        public bool IsOk => Status == PerfettoStatus.Ok;
    }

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

        /// <summary>
        /// Coroutine: downloads a binary TraceConfig from an http/https URI.
        /// onComplete is called exactly once, with config == null on failure.
        /// </summary>
        public static IEnumerator LoadFromUri(string uri, Action<byte[], PerfettoStatus, string> onComplete)
        {
            return DownloadConfig(uri, onComplete);
        }

        /// <summary>
        /// Coroutine: downloads a TraceConfig from an http/https URI and starts an in-process session.
        /// </summary>
        public static IEnumerator StartSessionFromUri(string uri, Action<PerfettoStatus, string> onComplete)
        {
            return DownloadConfig(uri, (config, status, error) =>
            {
                if (status == PerfettoStatus.Ok)
                {
                    status = Perfetto.StartSession(config);
                    error = status == PerfettoStatus.Ok ? null : Perfetto.LastError;
                    if (status != PerfettoStatus.Ok) PublishFailure(error);
                }

                onComplete?.Invoke(status, error);
            });
        }

        /// <summary>
        /// Task: downloads a binary TraceConfig from an http/https URI.
        /// Drive UnityWebRequest via its completed callback for Unity 2019.4+ compatibility.
        /// </summary>
        public static Task<PerfettoTraceConfigLoadResult> LoadFromUriAsync(string uri)
        {
            var status = ValidateHttpUri(uri, out var error);
            if (status != PerfettoStatus.Ok)
            {
                PublishFailure(error);
                return Task.FromResult(new PerfettoTraceConfigLoadResult(status, null, error));
            }

            var tcs = new TaskCompletionSource<PerfettoTraceConfigLoadResult>();
            UnityWebRequest request = null;
            try
            {
                request = CreateWebRequest(uri, out status, out error);
                if (request == null)
                {
                    return Task.FromResult(new PerfettoTraceConfigLoadResult(status, null, error));
                }

                var captured = request;
                var operation = request.SendWebRequest();
                operation.completed += _ =>
                {
                    byte[] config = null;
                    PerfettoStatus resultStatus;
                    string resultError;
                    try
                    {
                        ReadWebRequestResult(captured, out config, out resultStatus, out resultError);
                    }
                    catch (Exception e)
                    {
                        config = null;
                        resultStatus = Fail("Failed to read TraceConfig web response: " + e.Message, out resultError, PerfettoStatus.Internal);
                    }
                    finally
                    {
                        captured.Dispose();
                    }

                    tcs.TrySetResult(new PerfettoTraceConfigLoadResult(resultStatus, config, resultError));
                };
            }
            catch (Exception e)
            {
                if (request != null) request.Dispose();
                var failure = Fail("Failed to start TraceConfig download: " + e.Message, out error, PerfettoStatus.Internal);
                tcs.TrySetResult(new PerfettoTraceConfigLoadResult(failure, null, error));
            }

            return tcs.Task;
        }

        /// <summary>
        /// Task: downloads a TraceConfig from an http/https URI and starts an in-process session.
        /// Error details are available via Perfetto.LastError on failure.
        /// </summary>
        public static async Task<PerfettoStatus> StartSessionFromUriAsync(string uri)
        {
            var result = await LoadFromUriAsync(uri);
            if (!result.IsOk) return result.Status;

            var status = Perfetto.StartSession(result.Config);
            if (status != PerfettoStatus.Ok) PublishFailure(Perfetto.LastError);
            return status;
        }

        internal static UnityWebRequest CreateWebRequest(string uri, out PerfettoStatus status, out string error)
        {
            status = ValidateHttpUri(uri, out error);
            if (status != PerfettoStatus.Ok) return null;

            UnityWebRequest request = null;
            try
            {
                request = UnityWebRequest.Get(uri);
                request.downloadHandler = new DownloadHandlerBuffer();
                request.timeout = Mathf.RoundToInt(DefaultTimeoutSeconds);
                return request;
            }
            catch (Exception e)
            {
                if (request != null) request.Dispose();
                status = Fail("Failed to create TraceConfig web request: " + e.Message, out error, PerfettoStatus.Internal);
                return null;
            }
        }

        internal static void ReadWebRequestResult(UnityWebRequest request, out byte[] config, out PerfettoStatus status, out string error)
        {
            config = null;
            error = null;
            if (request == null)
            {
                status = Fail("TraceConfig web request was null.", out error, PerfettoStatus.Internal);
                return;
            }

#pragma warning disable CS0618 // isNetworkError/isHttpError are required for Unity 2019.4 compatibility
            if (request.isNetworkError)
            {
                status = Fail("TraceConfig download network error: " + request.error, out error, PerfettoStatus.Internal);
                return;
            }
            if (request.isHttpError || request.responseCode < 200 || request.responseCode >= 300)
            {
                status = Fail($"TraceConfig download failed with HTTP {request.responseCode}: {request.error}", out error, PerfettoStatus.InvalidArgument);
                return;
            }
#pragma warning restore CS0618

            var bytes = request.downloadHandler != null ? request.downloadHandler.data : null;
            status = ValidateConfigBytes(bytes, out error);
            if (status != PerfettoStatus.Ok)
            {
                PublishFailure(error);
                return;
            }

            config = bytes;
            status = PerfettoStatus.Ok;
        }

        private static IEnumerator DownloadConfig(string uri, Action<byte[], PerfettoStatus, string> onComplete)
        {
            byte[] config = null;
            var status = PerfettoStatus.InvalidArgument;
            string error;
            var request = CreateWebRequest(uri, out status, out error);
            if (request != null)
            {
                AsyncOperation operation = null;
                try
                {
                    operation = request.SendWebRequest();
                }
                catch (Exception e)
                {
                    config = null;
                    status = Fail("Failed to start TraceConfig download: " + e.Message, out error, PerfettoStatus.Internal);
                }

                if (operation != null)
                {
                    yield return operation;
                }

                try
                {
                    if (operation != null)
                    {
                        ReadWebRequestResult(request, out config, out status, out error);
                    }
                }
                catch (Exception e)
                {
                    config = null;
                    status = Fail("Failed to read TraceConfig web response: " + e.Message, out error, PerfettoStatus.Internal);
                }
                finally
                {
                    request.Dispose();
                }
            }
            else
            {
                // CreateWebRequest validates but does not publish; publish here so coroutine
                // loaders follow the same LastError contract as the Task/sync loaders.
                if (status == PerfettoStatus.Ok)
                {
                    status = Fail("Failed to create TraceConfig web request.", out error, PerfettoStatus.Internal);
                }
                else
                {
                    PublishFailure(error);
                }
            }

            onComplete?.Invoke(config, status, error);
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
