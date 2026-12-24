using System;
using NUnit.Framework;

namespace Hamersoft.UnityPerfetto.Tests
{
    public class PerfettoMarkerEditModeTests
    {
        [Test]
        public void Marker_Auto_BeginsAndEndsSliceWithoutThrow()
        {
            var marker = new PerfettoMarker("Work");
            Assert.DoesNotThrow(() =>
            {
                using (marker.Auto())
                {
                    using (marker.Auto())
                    {
                    }
                }

                var scope = marker.Auto();
                scope.Dispose();
                scope.Dispose();
            });
        }

        [Test]
        public void Marker_BeginEnd_DoNotThrow()
        {
            var marker = new PerfettoMarker("Work");
            Assert.DoesNotThrow(() =>
            {
                marker.Begin();
                marker.End();
            });
        }

        [Test]
        public void Marker_DefaultsAndNormalization()
        {
            var defaultMarker = new PerfettoMarker("Work");
            Assert.That(defaultMarker.Category, Is.EqualTo("unity"));
            Assert.That(defaultMarker.Name, Is.EqualTo("Work"));

            var normalized = new PerfettoMarker(null, null);
            Assert.That(normalized.Category, Is.EqualTo("unity"));
            Assert.That(normalized.Name, Is.EqualTo("unnamed"));

            var custom = new PerfettoMarker("Work", "frame");
            Assert.That(custom.Category, Is.EqualTo("frame"));
        }

        [Test]
        public void ScopedSlice_NameOverload_DoesNotThrow()
        {
            Assert.DoesNotThrow(() =>
            {
                using (Perfetto.ScopedSlice("Work"))
                {
                }

                var scope = Perfetto.ScopedSlice("Work");
                scope.Dispose();
                scope.Dispose();
            });
        }
    }
}
