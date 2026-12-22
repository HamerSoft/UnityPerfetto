package com.hamersoft.unityperfetto

import androidx.test.ext.junit.runners.AndroidJUnit4
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Test
import org.junit.runner.RunWith
import java.io.File

@RunWith(AndroidJUnit4::class)
class PerfettoBindingsInstrumentedTest {

    @Before
    fun setUp() {
        // Ensure a clean native state even if a previous test/process run left it initialized.
        Perfetto.shutdown()
    }

    @After
    fun tearDown() {
        Perfetto.shutdown()
    }

    @Test
    fun inProcessSession_recordsEventsAndReturnsTrace() {
        assertEquals(Status.OK, Perfetto.init(Backend.IN_PROCESS))
        assertTrue(Perfetto.isInitialized())
        assertEquals(Status.OK, Perfetto.startSession())

        Perfetto.setThreadName("binding.test.thread")
        Perfetto.beginSlice("unity", "binding.slice")
        Perfetto.endSlice("unity")
        Perfetto.instant("frame", "binding.instant")
        Perfetto.counter("cpu", "binding.counter.i64", 7L)
        Perfetto.counter("default", "binding.counter.double", 1.5)
        Perfetto.beginAsync("android", "binding.async", 42L)
        Perfetto.endAsync("android", 42L)

        val trace = Perfetto.stopSession()
        assertNotNull("expected in-process trace bytes", trace)
        val text = String(trace!!, Charsets.ISO_8859_1)

        assertTrue(text.contains("binding.slice"))
        assertTrue(text.contains("binding.instant"))
        assertTrue(text.contains("binding.counter.i64"))
        assertTrue(text.contains("binding.counter.double"))
        assertTrue(text.contains("binding.async"))
        assertTrue(text.contains("binding.test.thread"))
    }

    @Test
    fun asyncBeginEndByNumericId_sameProcess_roundTripsInTrace() {
        val trackId = Perfetto.nextFlowId()
        assertTrue("flow id must be non-zero", trackId != 0L)

        assertEquals(Status.OK, Perfetto.init(Backend.IN_PROCESS))
        assertEquals(Status.OK, Perfetto.startSession())

        Perfetto.beginAsync("unity", "binding.async.numeric", trackId)
        Perfetto.endAsync("unity", trackId)

        val trace = Perfetto.stopSession()
        assertNotNull(trace)
        val text = String(trace!!, Charsets.ISO_8859_1)
        assertTrue(text.contains("binding.async.numeric"))
    }

    @Test
    fun crossBoundaryCookie_hostBegin_unityStyleEnd_roundTripsInTrace() {
        // Simulates the UaaL handoff: Android host begins an async span, passes the cookie to Unity
        // (UnityPlayer.UnitySendMessage target method arg), and Unity ends it by parsing the cookie.
        assertEquals(Status.OK, Perfetto.init(Backend.IN_PROCESS))
        assertEquals(Status.OK, Perfetto.startSession())

        val cookie = Perfetto.beginAsync("android", "host_to_unity.cookie")
        val parsed = Perfetto.parseAsyncCookie(cookie)
        assertNotNull("cookie should parse", parsed)

        // Unity-side end: parse cookie and end the same track id/category.
        Perfetto.endAsync(parsed!!.category, parsed.trackId)

        val trace = Perfetto.stopSession()
        assertNotNull(trace)
        val text = String(trace!!, Charsets.ISO_8859_1)
        assertTrue(text.contains("host_to_unity.cookie"))
    }

    @Test
    fun malformedCookie_isSafeNoOp() {
        // Defensive: Unity-side receiver should ignore bad cookies rather than crash/mismatch.
        assertNull(Perfetto.parseAsyncCookie("bad-cookie"))
        assertNull(Perfetto.parseAsyncCookie("android|"))
        assertNull(Perfetto.parseAsyncCookie("|1"))
    }

    @Test
    fun stopWithoutSession_isSafeAndReportsNoSession() {
        assertEquals(Status.OK, Perfetto.init(Backend.IN_PROCESS))
        assertTrue(Perfetto.isInitialized())

        val trace = Perfetto.stopSession()
        assertNull(trace)
        val err = Perfetto.lastError()
        assertTrue(
            "expected no-session error, got: $err",
            err.contains("no active session", ignoreCase = true) || err.contains("no session", ignoreCase = true)
        )

        val out = File.createTempFile("perfetto-nosession", ".pftrace")
        out.delete()
        try {
            val status = Perfetto.stopSessionToFile(out.absolutePath)
            assertEquals(Status.NO_SESSION, status)
        } finally {
            out.delete()
        }
    }

    @Test
    fun systemBackendReadback_returnsNotSupportedWithoutCrash() {
        val initStatus = Perfetto.init(Backend.SYSTEM)
        // On devices/emulators without a reachable system perfetto producer this may fail with INTERNAL.
        // The card requires verifying system-mode readback is a clear not-supported (no crash); only
        // exercise readback when system backend initialization actually succeeds.
        if (initStatus != Status.OK) {
            val err = Perfetto.lastError()
            assertTrue("init failed unexpectedly: $initStatus / $err", err.isNotBlank())
            return
        }

        assertTrue(Perfetto.isInitialized())
        assertEquals(Status.NOT_SUPPORTED, Perfetto.startSession())

        val trace = Perfetto.stopSession()
        assertNull(trace)
        val err = Perfetto.lastError()
        assertTrue(
            "expected not-supported error, got: $err",
            err.contains("not support", ignoreCase = true) || err.contains("not supported", ignoreCase = true)
        )

        val out = File.createTempFile("perfetto-system", ".pftrace")
        out.delete()
        try {
            val status = Perfetto.stopSessionToFile(out.absolutePath)
            assertEquals(Status.NOT_SUPPORTED, status)
        } finally {
            out.delete()
        }
    }
}
