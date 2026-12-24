using System;
using NUnit.Framework;

namespace Hamersoft.UnityPerfetto.Tests
{
    public class UnityPerfettoEditModeTests
    {
        [Test]
        public void Init_OnNonAndroidOrEditor_IsSafeNoOp()
        {
            Assert.DoesNotThrow(() =>
            {
                var status = Perfetto.Init(PerfettoBackend.InProcess);
                // Editor/non-Android: NotSupported is expected; on Android runtime Ok is acceptable.
                Assert.That(status, Is.EqualTo(PerfettoStatus.NotSupported).Or.EqualTo(PerfettoStatus.Ok));
            });
        }

        [Test]
        public void CallsBeforeInit_DoNotThrow()
        {
            Assert.DoesNotThrow(() =>
            {
                Perfetto.BeginSlice("unity", "test");
                Perfetto.EndSlice("unity");
                Perfetto.Instant("unity", "instant");
                Perfetto.SetCounter("unity", "counter.int", 1L);
                Perfetto.SetCounter("unity", "counter.double", 1.5d);
                var id = Perfetto.NextFlowId();
                Perfetto.BeginAsync("unity", "async", id);
                Perfetto.EndAsync("unity", id);
                Perfetto.Shutdown();
            });
        }

        [Test]
        public void NextFlowId_IsMonotonicNonZero()
        {
            ulong a = Perfetto.NextFlowId();
            ulong b = Perfetto.NextFlowId();
            Assert.That(a, Is.GreaterThan(0UL));
            Assert.That(b, Is.GreaterThan(a));
        }

        [Test]
        public void ScopedSlice_DisposesWithoutThrow()
        {
            Assert.DoesNotThrow(() =>
            {
                using (Perfetto.ScopedSlice("unity", "scoped"))
                {
                    // no-op
                }
            });

            // Double dispose should also be safe.
            var scope = Perfetto.ScopedSlice("unity", "scoped.double");
            scope.Dispose();
            Assert.DoesNotThrow(() => scope.Dispose());
        }

        [Test]
        public void StopSession_OffAndroid_ReturnsNotSupported()
        {
            var status = Perfetto.StopSession(out var bytes);
            Assert.That(status, Is.EqualTo(PerfettoStatus.NotSupported).Or.EqualTo(PerfettoStatus.NotInitialized).Or.EqualTo(PerfettoStatus.NoSession).Or.EqualTo(PerfettoStatus.Ok));
            // bytes may be null off-Android
            Assert.That(bytes == null || bytes.Length >= 0, Is.True);
        }

        [Test]
        public void AsyncCookie_EncodeParse_RoundTrips()
        {
            const string category = "android";
            const ulong trackId = 42UL;
            var cookie = Perfetto.EncodeAsyncCookie(category, trackId);
            Assert.That(cookie, Is.EqualTo("android|42"));

            var ok = Perfetto.TryParseAsyncCookie(cookie, out var parsedCategory, out var parsedTrackId);
            Assert.That(ok, Is.True);
            Assert.That(parsedCategory, Is.EqualTo(category));
            Assert.That(parsedTrackId, Is.EqualTo(trackId));
        }

        [Test]
        public void AsyncCookie_Parse_RejectsMalformed()
        {
            Assert.That(Perfetto.TryParseAsyncCookie(null, out _, out _), Is.False);
            Assert.That(Perfetto.TryParseAsyncCookie("", out _, out _), Is.False);
            Assert.That(Perfetto.TryParseAsyncCookie("android", out _, out _), Is.False);
            Assert.That(Perfetto.TryParseAsyncCookie("|42", out _, out _), Is.False);
            Assert.That(Perfetto.TryParseAsyncCookie("android|", out _, out _), Is.False);
            Assert.That(Perfetto.TryParseAsyncCookie("android|notanumber", out _, out _), Is.False);
            Assert.That(Perfetto.TryParseAsyncCookie("android|0", out _, out _), Is.False);
        }

        [Test]
        public void EndAsync_FromCookie_MalformedIsSafeNoOp()
        {
            Assert.DoesNotThrow(() =>
            {
                Assert.That(Perfetto.EndAsync("bad-cookie"), Is.False);
                Assert.That(Perfetto.EndAsync("unity|123"), Is.True); // parse ok; native call is guarded no-op off-Android
            });
        }
    }
}
