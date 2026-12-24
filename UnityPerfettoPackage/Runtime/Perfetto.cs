using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace Hamersoft.UnityPerfetto
{
    public static class Perfetto
    {
        private static readonly object InitLock = new object();
        private static long _nextFlowId;
        private static string _lastError = "ok";

        public static bool IsInitialized
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                try { return Native.up_is_initialized() != 0; }
                catch (DllNotFoundException) { return false; }
                catch (EntryPointNotFoundException) { return false; }
#else
                return false;
#endif
            }
        }

        public static string LastError
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                try { return PtrToString(Native.up_last_error()) ?? _lastError; }
                catch { return _lastError; }
#else
                return _lastError;
#endif
            }
        }

        internal static void SetLastError(string error)
        {
            _lastError = error ?? "ok";
        }

        public static PerfettoStatus Init(PerfettoBackend backend)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                var status = (PerfettoStatus)Native.up_init((int)backend);
                _lastError = LastError;
                return status;
            }
            catch (DllNotFoundException e)
            {
                _lastError = e.Message;
                return PerfettoStatus.NotSupported;
            }
            catch (EntryPointNotFoundException e)
            {
                _lastError = e.Message;
                return PerfettoStatus.NotSupported;
            }
#else
            _lastError = "Perfetto is only supported on Android runtime.";
            return PerfettoStatus.NotSupported;
#endif
        }

        public static void Shutdown()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try { Native.up_shutdown(); }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
#endif
            // no-op off Android/editor
        }

        public static PerfettoStatus StartSession()
        {
            return StartSession(null);
        }

        public static PerfettoStatus StartSession(byte[] config)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                if (config == null || config.Length == 0)
                {
                    return (PerfettoStatus)Native.up_session_start(IntPtr.Zero, UIntPtr.Zero);
                }

                var handle = GCHandle.Alloc(config, GCHandleType.Pinned);
                try
                {
                    return (PerfettoStatus)Native.up_session_start(handle.AddrOfPinnedObject(), (UIntPtr)config.Length);
                }
                finally
                {
                    handle.Free();
                }
            }
            catch (DllNotFoundException e)
            {
                _lastError = e.Message;
                return PerfettoStatus.NotSupported;
            }
            catch (EntryPointNotFoundException e)
            {
                _lastError = e.Message;
                return PerfettoStatus.NotSupported;
            }
#else
            _lastError = "Perfetto is only supported on Android runtime.";
            return PerfettoStatus.NotSupported;
#endif
        }

        public static PerfettoStatus StopSession(out byte[] traceBytes)
        {
            traceBytes = null;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                var status = (PerfettoStatus)Native.up_session_stop(out IntPtr data, out UIntPtr len);
                if (status != PerfettoStatus.Ok)
                {
                    if (data != IntPtr.Zero)
                    {
                        Native.up_buffer_free(data);
                    }
                    return status;
                }

                try
                {
                    var size = checked((int)len.ToUInt64());
                    traceBytes = new byte[size];
                    if (size > 0 && data != IntPtr.Zero)
                    {
                        Marshal.Copy(data, traceBytes, 0, size);
                    }
                }
                finally
                {
                    if (data != IntPtr.Zero)
                    {
                        Native.up_buffer_free(data);
                    }
                }

                return PerfettoStatus.Ok;
            }
            catch (DllNotFoundException e)
            {
                _lastError = e.Message;
                return PerfettoStatus.NotSupported;
            }
            catch (EntryPointNotFoundException e)
            {
                _lastError = e.Message;
                return PerfettoStatus.NotSupported;
            }
#else
            _lastError = "Perfetto is only supported on Android runtime.";
            return PerfettoStatus.NotSupported;
#endif
        }

        public static PerfettoStatus StopSessionToFile(string path)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                return (PerfettoStatus)Native.up_session_stop_to_file(path);
            }
            catch (DllNotFoundException e)
            {
                _lastError = e.Message;
                return PerfettoStatus.NotSupported;
            }
            catch (EntryPointNotFoundException e)
            {
                _lastError = e.Message;
                return PerfettoStatus.NotSupported;
            }
#else
            _lastError = "Perfetto is only supported on Android runtime.";
            return PerfettoStatus.NotSupported;
#endif
        }

        public static void BeginSlice(string category, string name)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try { Native.up_slice_begin(category ?? string.Empty, name ?? string.Empty); }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
#endif
        }

        public static void EndSlice(string category)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try { Native.up_slice_end(category ?? string.Empty); }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
#endif
        }

        public static IDisposable ScopedSlice(string category, string name)
        {
            BeginSlice(category, name);
            return new SliceScope(category);
        }

        /// <summary>
        /// Begins a slice in the default category ("unity") and returns a scope that ends it.
        /// </summary>
        public static IDisposable ScopedSlice(string name)
        {
            return ScopedSlice(PerfettoMarker.DefaultCategory, name);
        }

        public static void Instant(string category, string name)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try { Native.up_instant(category ?? string.Empty, name ?? string.Empty); }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
#endif
        }

        public static void SetCounter(string category, string name, long value)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try { Native.up_counter_int64(category ?? string.Empty, name ?? string.Empty, value); }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
#endif
        }

        public static void SetCounter(string category, string name, double value)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try { Native.up_counter_double(category ?? string.Empty, name ?? string.Empty, value); }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
#endif
        }

        public static void BeginAsync(string category, string name, ulong trackId)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try { Native.up_async_begin(category ?? string.Empty, name ?? string.Empty, trackId); }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
#endif
        }

        /// <summary>
        /// Begins an async span and returns a cookie that can be passed across boundaries
        /// (e.g. Android host -> Unity via UnitySendMessage) and ended with EndAsync(cookie).
        /// </summary>
        public static string BeginAsync(string category, string name)
        {
            var trackId = NextFlowId();
            BeginAsync(category, name, trackId);
            return EncodeAsyncCookie(category, trackId);
        }

        public static void EndAsync(string category, ulong trackId)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try { Native.up_async_end(category ?? string.Empty, trackId); }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
#endif
        }

        /// <summary>
        /// Ends an async span from a cookie produced by EncodeAsyncCookie / Android host.
        /// Safe no-op when the cookie is malformed.
        /// </summary>
        public static bool EndAsync(string cookie)
        {
            if (!TryParseAsyncCookie(cookie, out var category, out var trackId)) return false;
            EndAsync(category, trackId);
            return true;
        }

        /// <summary>
        /// Encodes an async span cookie for cross-boundary handoff (e.g. Android host -> Unity via SendMessage).
        /// Format: "category|trackId".
        /// </summary>
        public static string EncodeAsyncCookie(string category, ulong trackId)
        {
            return (category ?? string.Empty) + "|" + trackId.ToString();
        }

        /// <summary>
        /// Parses an async span cookie produced by EncodeAsyncCookie / the Android bindings.
        /// Returns false when the cookie is malformed.
        /// </summary>
        public static bool TryParseAsyncCookie(string cookie, out string category, out ulong trackId)
        {
            category = null;
            trackId = 0;
            if (string.IsNullOrEmpty(cookie)) return false;
            int sep = cookie.LastIndexOf('|');
            if (sep <= 0 || sep >= cookie.Length - 1) return false;
            category = cookie.Substring(0, sep);
            var idPart = cookie.Substring(sep + 1);
#if NETSTANDARD2_1 || NETSTANDARD2_1_OR_GREATER || UNITY_2021_1_OR_NEWER
            return ulong.TryParse(idPart, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out trackId) && trackId != 0;
#else
            return ulong.TryParse(idPart, out trackId) && trackId != 0;
#endif
        }

        public static ulong NextFlowId()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try { return Native.up_next_flow_id(); }
            catch (DllNotFoundException) { return NextFlowIdFallback(); }
            catch (EntryPointNotFoundException) { return NextFlowIdFallback(); }
#else
            return NextFlowIdFallback();
#endif
        }

        private static ulong NextFlowIdFallback()
        {
            // Monotonic, never 0.
            long next = Interlocked.Increment(ref _nextFlowId);
            if (next <= 0)
            {
                // Extremely unlikely overflow recovery; keep non-zero monotonic in practice.
                Interlocked.Exchange(ref _nextFlowId, 1);
                next = 1;
            }
            return (ulong)next;
        }

        public static void SetThreadName(string name)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try { Native.up_set_thread_name(name ?? string.Empty); }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
#endif
        }

        private static string PtrToString(IntPtr ptr)
        {
            if (ptr == IntPtr.Zero) return null;
#if NETSTANDARD2_1 || NETSTANDARD2_1_OR_GREATER || UNITY_2021_1_OR_NEWER
            return Marshal.PtrToStringUTF8(ptr);
#else
            return Marshal.PtrToStringAnsi(ptr);
#endif
        }

        private sealed class SliceScope : IDisposable
        {
            private string _category;

            public SliceScope(string category)
            {
                _category = category;
            }

            public void Dispose()
            {
                var category = Interlocked.Exchange(ref _category, null);
                if (category == null) return;
                EndSlice(category);
            }
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private static class Native
        {
            private const string LibraryName = "unityperfetto";

            [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int up_init(int backend);

            [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int up_shutdown();

            [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int up_is_initialized();

            [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int up_session_start(IntPtr config, UIntPtr len);

            [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int up_session_stop(out IntPtr outData, out UIntPtr outLen);

            [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int up_session_stop_to_file([MarshalAs(UnmanagedType.LPUTF8Str)] string path);

            [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void up_buffer_free(IntPtr data);

            [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int up_slice_begin([MarshalAs(UnmanagedType.LPUTF8Str)] string category, [MarshalAs(UnmanagedType.LPUTF8Str)] string name);

            [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int up_slice_end([MarshalAs(UnmanagedType.LPUTF8Str)] string category);

            [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int up_instant([MarshalAs(UnmanagedType.LPUTF8Str)] string category, [MarshalAs(UnmanagedType.LPUTF8Str)] string name);

            [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int up_counter_int64([MarshalAs(UnmanagedType.LPUTF8Str)] string category, [MarshalAs(UnmanagedType.LPUTF8Str)] string name, long value);

            [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int up_counter_double([MarshalAs(UnmanagedType.LPUTF8Str)] string category, [MarshalAs(UnmanagedType.LPUTF8Str)] string name, double value);

            [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int up_async_begin([MarshalAs(UnmanagedType.LPUTF8Str)] string category, [MarshalAs(UnmanagedType.LPUTF8Str)] string name, ulong trackId);

            [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int up_async_end([MarshalAs(UnmanagedType.LPUTF8Str)] string category, ulong trackId);

            [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern ulong up_next_flow_id();

            [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int up_set_thread_name([MarshalAs(UnmanagedType.LPUTF8Str)] string name);

            [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern IntPtr up_last_error();
        }
#endif
    }
}
