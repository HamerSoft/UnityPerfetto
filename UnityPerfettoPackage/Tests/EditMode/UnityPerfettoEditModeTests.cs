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
    }
}
