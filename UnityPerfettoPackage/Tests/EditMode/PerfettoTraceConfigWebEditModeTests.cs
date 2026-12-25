using System;
using System.Collections;
using NUnit.Framework;

namespace Hamersoft.UnityPerfetto.Tests
{
    public class PerfettoTraceConfigWebEditModeTests
    {
        [Test]
        public void LoadFromUri_InvalidUri_InvokesCallbackOnceWithInvalidArgument()
        {
            var calls = 0;
            byte[] config = new byte[] { 1 };
            var status = PerfettoStatus.Ok;
            string error = null;

            var e = PerfettoTraceConfig.LoadFromUri("file:///tmp/cfg.binpb", (bytes, st, err) =>
            {
                calls++;
                config = bytes;
                status = st;
                error = err;
            });
            while (e.MoveNext())
            {
            }

            Assert.That(calls, Is.EqualTo(1));
            Assert.That(status, Is.EqualTo(PerfettoStatus.InvalidArgument));
            Assert.That(config, Is.Null);
            Assert.That(error, Is.Not.Null.And.Not.Empty);
            Assert.That(Perfetto.LastError, Is.EqualTo(error));
        }

        [Test]
        public void LoadFromUri_NullCallback_DoesNotThrow()
        {
            Assert.DoesNotThrow(() =>
            {
                var e = PerfettoTraceConfig.LoadFromUri("file:///tmp/cfg.binpb", null);
                while (e.MoveNext())
                {
                }
            });
        }

        [Test]
        public void StartSessionFromUri_InvalidUri_InvokesCallbackWithInvalidArgument()
        {
            var calls = 0;
            var status = PerfettoStatus.Ok;
            string error = null;

            var e = PerfettoTraceConfig.StartSessionFromUri("file:///tmp/cfg.binpb", (st, err) =>
            {
                calls++;
                status = st;
                error = err;
            });
            while (e.MoveNext())
            {
            }

            Assert.That(calls, Is.EqualTo(1));
            Assert.That(status, Is.EqualTo(PerfettoStatus.InvalidArgument));
            Assert.That(error, Is.Not.Null.And.Not.Empty);
            Assert.That(Perfetto.LastError, Is.EqualTo(error));
        }

        [Test]
        public void LoadFromUriAsync_InvalidUri_ReturnsFailedResult()
        {
            var result = PerfettoTraceConfig.LoadFromUriAsync("file:///tmp/cfg.binpb").GetAwaiter().GetResult();
            Assert.That(result.Status, Is.EqualTo(PerfettoStatus.InvalidArgument));
            Assert.That(result.Config, Is.Null);
            Assert.That(result.Error, Is.Not.Null.And.Not.Empty);
            Assert.That(result.IsOk, Is.False);
            Assert.That(Perfetto.LastError, Is.Not.Null.And.Not.Empty);
        }

        [Test]
        public void LoadFromUriAsync_NullUri_ReturnsInvalidArgument()
        {
            var result = PerfettoTraceConfig.LoadFromUriAsync(null).GetAwaiter().GetResult();
            Assert.That(result.Status, Is.EqualTo(PerfettoStatus.InvalidArgument));
            Assert.That(result.Config, Is.Null);
            Assert.That(result.Error, Is.Not.Null.And.Not.Empty);
        }

        [Test]
        public void StartSessionFromUriAsync_InvalidUri_ReturnsInvalidArgument()
        {
            var status = PerfettoTraceConfig.StartSessionFromUriAsync("file:///tmp/cfg.binpb").GetAwaiter().GetResult();
            Assert.That(status, Is.EqualTo(PerfettoStatus.InvalidArgument));
            Assert.That(Perfetto.LastError, Is.Not.Null.And.Not.Empty);
        }
    }
}
