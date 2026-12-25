using System;
using System.IO;
using NUnit.Framework;

namespace Hamersoft.UnityPerfetto.Tests
{
    public class PerfettoTraceConfigEditModeTests
    {
        [Test]
        public void ValidateConfigBytes_AcceptsSmallNonEmptyBuffer()
        {
            Assert.That(PerfettoTraceConfig.ValidateConfigBytes(new byte[] { 0x0a, 0x01 }, out var error), Is.EqualTo(PerfettoStatus.Ok));
            Assert.That(error, Is.Null.Or.Empty);
        }

        [Test]
        public void ValidateConfigBytes_RejectsNullOrEmptyOrOversized()
        {
            Assert.That(PerfettoTraceConfig.ValidateConfigBytes(null, out var error), Is.EqualTo(PerfettoStatus.InvalidArgument));
            Assert.That(error, Is.Not.Null.And.Not.Empty);

            Assert.That(PerfettoTraceConfig.ValidateConfigBytes(Array.Empty<byte>(), out error), Is.EqualTo(PerfettoStatus.InvalidArgument));
            Assert.That(error, Is.Not.Null.And.Not.Empty);

            Assert.That(PerfettoTraceConfig.ValidateConfigBytes(new byte[PerfettoTraceConfig.MaxConfigBytes + 1], out error), Is.EqualTo(PerfettoStatus.InvalidArgument));
            Assert.That(error, Is.Not.Null.And.Not.Empty);
        }

        [Test]
        public void ValidateHttpUri_AcceptsHttpAndHttps()
        {
            Assert.That(PerfettoTraceConfig.ValidateHttpUri("http://example.com/cfg.binpb", out var error), Is.EqualTo(PerfettoStatus.Ok));
            Assert.That(error, Is.Null.Or.Empty);

            Assert.That(PerfettoTraceConfig.ValidateHttpUri("https://example.com/cfg.binpb", out error), Is.EqualTo(PerfettoStatus.Ok));
            Assert.That(error, Is.Null.Or.Empty);
        }

        [Test]
        public void ValidateHttpUri_RejectsInvalid()
        {
            string[] invalidUris =
            {
                null, "", "   ", "cfg.binpb", "/tmp/cfg.binpb",
                "file:///tmp/cfg.binpb", "ftp://example.com/cfg.binpb"
            };
            foreach (var uri in invalidUris)
            {
                Assert.That(PerfettoTraceConfig.ValidateHttpUri(uri, out var error), Is.EqualTo(PerfettoStatus.InvalidArgument), $"Expected InvalidArgument for '{uri}'");
                Assert.That(error, Is.Not.Null.And.Not.Empty);
            }
        }

        [Test]
        public void TryLoadFromFile_LoadsTempFile()
        {
            var expected = new byte[] { 0x0a, 0x02, 0x12, 0x03 };
            var path = CreateTempConfigFile(expected);
            try
            {
                Assert.That(PerfettoTraceConfig.TryLoadFromFile(path, out var config, out var error), Is.EqualTo(PerfettoStatus.Ok));
                Assert.That(config, Is.EqualTo(expected));
                Assert.That(error, Is.Null.Or.Empty);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Test]
        public void TryLoadFromFile_RejectsNullEmptyMissingAndEmptyFile()
        {
            Assert.That(PerfettoTraceConfig.TryLoadFromFile(null, out var config, out var error), Is.EqualTo(PerfettoStatus.InvalidArgument));
            Assert.That(config, Is.Null);
            Assert.That(error, Is.Not.Null.And.Not.Empty);

            Assert.That(PerfettoTraceConfig.TryLoadFromFile("  ", out config, out error), Is.EqualTo(PerfettoStatus.InvalidArgument));
            Assert.That(config, Is.Null);
            Assert.That(error, Is.Not.Null.And.Not.Empty);

            var missing = Path.Combine(Path.GetTempPath(), "up-missing-" + Guid.NewGuid().ToString("N") + ".binpb");
            Assert.That(PerfettoTraceConfig.TryLoadFromFile(missing, out config, out error), Is.EqualTo(PerfettoStatus.InvalidArgument));
            Assert.That(config, Is.Null);
            Assert.That(error, Is.Not.Null.And.Not.Empty);

            var empty = CreateTempConfigFile(Array.Empty<byte>());
            try
            {
                Assert.That(PerfettoTraceConfig.TryLoadFromFile(empty, out config, out error), Is.EqualTo(PerfettoStatus.InvalidArgument));
                Assert.That(config, Is.Null);
                Assert.That(error, Is.Not.Null.And.Not.Empty);
            }
            finally
            {
                File.Delete(empty);
            }
        }

        [Test]
        public void TryLoadFromResources_MissingResource_ReturnsInvalidArgument()
        {
            var status = PerfettoTraceConfig.TryLoadFromResources("definitely_missing_perfetto_config", out var config, out var error);
            Assert.That(status, Is.EqualTo(PerfettoStatus.InvalidArgument));
            Assert.That(config, Is.Null);
            Assert.That(error, Is.Not.Null.And.Not.Empty);
        }

        [Test]
        public void StartSessionFromFile_MissingPath_ReturnsInvalidArgument()
        {
            var status = PerfettoTraceConfig.StartSessionFromFile("definitely_missing_perfetto_config.binpb", out var error);
            Assert.That(status, Is.EqualTo(PerfettoStatus.InvalidArgument));
            Assert.That(error, Is.Not.Null.And.Not.Empty);
        }

        [Test]
        public void StartSessionFromFile_ValidBytes_OffAndroidReturnsNotSupported()
        {
            var path = CreateTempConfigFile(new byte[] { 0x0a, 0x01 });
            try
            {
                var status = PerfettoTraceConfig.StartSessionFromFile(path, out var error);
                Assert.That(status, Is.EqualTo(PerfettoStatus.NotSupported).Or.EqualTo(PerfettoStatus.Ok));
                if (status != PerfettoStatus.Ok)
                {
                    Assert.That(error, Is.Not.Null.And.Not.Empty);
                }
            }
            finally
            {
                File.Delete(path);
            }
        }

        private static string CreateTempConfigFile(byte[] bytes)
        {
            var path = Path.Combine(Path.GetTempPath(), "up-config-" + Guid.NewGuid().ToString("N") + ".binpb");
            File.WriteAllBytes(path, bytes);
            return path;
        }
    }
}
