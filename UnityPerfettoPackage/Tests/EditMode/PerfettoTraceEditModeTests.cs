using System;
using System.IO;
using NUnit.Framework;

namespace Hamersoft.UnityPerfetto.Tests
{
    public class PerfettoTraceEditModeTests
    {
        [Test]
        public void MakeTracePath_UsesDefaultDirectoryAndPrefix()
        {
            var path = PerfettoTrace.MakeTracePath();
            StringAssert.StartsWith(PerfettoTrace.GetDefaultTraceDirectory(), path);
            StringAssert.Contains("unityperfetto-", Path.GetFileName(path));
            StringAssert.EndsWith(".pftrace", path);
        }

        [Test]
        public void MakeTracePath_UsesProvidedDirectoryAndSanitizesPrefix()
        {
            var dir = Path.Combine(Path.GetTempPath(), "up-trace-" + Guid.NewGuid().ToString("N"));
            var path = PerfettoTrace.MakeTracePath(dir, "  ");
            StringAssert.StartsWith(dir, path);
            StringAssert.Contains("unityperfetto-", Path.GetFileName(path));
            StringAssert.EndsWith(".pftrace", path);
        }

        [Test]
        public void StopSessionAndSave_NoSession_ReturnsNonOkAndSetsError()
        {
            var dir = Path.Combine(Path.GetTempPath(), "up-trace-" + Guid.NewGuid().ToString("N"));
            var status = PerfettoTrace.StopSessionAndSave(out var savedPath, out var error, dir, "testtrace");
            Assert.That(status, Is.Not.EqualTo(PerfettoStatus.Ok));
            Assert.That(savedPath, Is.Null.Or.Empty);
            Assert.That(error, Is.Not.Null.And.Not.Empty);
            Assert.That(Perfetto.LastError, Is.Not.Null.And.Not.Empty);
        }
    }
}
