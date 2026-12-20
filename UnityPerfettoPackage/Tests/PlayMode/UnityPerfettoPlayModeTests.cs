using NUnit.Framework;

namespace Hamersoft.UnityPerfetto.Tests
{
    public class UnityPerfettoPlayModeTests
    {
        [Test]
        public void PerfettoApi_Smoke_DoesNotThrow()
        {
            Assert.DoesNotThrow(() =>
            {
                var status = Perfetto.Init(PerfettoBackend.InProcess);
                Assert.That(status, Is.EqualTo(PerfettoStatus.NotSupported).Or.EqualTo(PerfettoStatus.Ok));

                Perfetto.BeginSlice("frame", "playmode.smoke");
                Perfetto.Instant("unity", "playmode.instant");
                Perfetto.SetCounter("cpu", "playmode.counter", 42L);
                var id = Perfetto.NextFlowId();
                Perfetto.BeginAsync("unity", "playmode.async", id);
                Perfetto.EndAsync("unity", id);
                Perfetto.EndSlice("frame");
                Perfetto.Shutdown();
            });
        }
    }
}
