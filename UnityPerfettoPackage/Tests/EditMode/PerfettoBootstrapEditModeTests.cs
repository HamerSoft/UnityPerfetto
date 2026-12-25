using NUnit.Framework;
using UnityEngine;

namespace Hamersoft.UnityPerfetto.Tests
{
    public class PerfettoBootstrapEditModeTests
    {
        [Test]
        public void Defaults_AreAdoptionFriendly()
        {
            var go = new GameObject("PerfettoBootstrapTest");
            try
            {
                var bootstrap = go.AddComponent<PerfettoBootstrap>();
                Assert.That(bootstrap.backend, Is.EqualTo(PerfettoBackend.InProcess));
                Assert.That(bootstrap.autoStartSession, Is.True);
                Assert.That(bootstrap.startOnEnable, Is.True);
                Assert.That(bootstrap.stopAndSaveOnDisable, Is.True);
                Assert.That(bootstrap.traceFilePrefix, Is.EqualTo("unityperfetto"));
                Assert.That(bootstrap.showOnScreenControls, Is.True);
                Assert.That(bootstrap.logToConsole, Is.True);
                Assert.That(bootstrap.SessionActive, Is.False);
                Assert.That(bootstrap.LastTracePath, Is.Null.Or.Empty);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
