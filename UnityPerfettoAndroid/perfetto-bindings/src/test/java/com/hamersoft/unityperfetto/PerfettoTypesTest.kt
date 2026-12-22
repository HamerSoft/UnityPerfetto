package com.hamersoft.unityperfetto

import org.junit.Assert.assertEquals
import org.junit.Test

class PerfettoTypesTest {
    @Test
    fun backend_values_match_native() {
        assertEquals(0, Backend.IN_PROCESS.value)
        assertEquals(1, Backend.SYSTEM.value)
        assertEquals(Backend.SYSTEM, Backend.from(1))
    }

    @Test
    fun status_values_match_native() {
        assertEquals(0, Status.OK.value)
        assertEquals(1, Status.NOT_INITIALIZED.value)
        assertEquals(2, Status.ALREADY_INITIALIZED.value)
        assertEquals(3, Status.INVALID_ARGUMENT.value)
        assertEquals(4, Status.NOT_SUPPORTED.value)
        assertEquals(5, Status.INTERNAL.value)
        assertEquals(6, Status.NO_SESSION.value)
        assertEquals(Status.NO_SESSION, Status.from(6))
    }

    @Test(expected = IllegalArgumentException::class)
    fun status_from_rejects_unknown_value() {
        Status.from(99)
    }

    @Test
    fun asyncCookie_encodeParse_roundTrips() {
        val cookie = PerfettoCookie.encode("android", 42L)
        assertEquals("android|42", cookie)

        val parsed = PerfettoCookie.parse(cookie)
        assertEquals("android", parsed?.category)
        assertEquals(42L, parsed?.trackId)

        val parsed2 = PerfettoCookie.parse("unity|7")
        assertEquals("unity", parsed2?.category)
        assertEquals(7L, parsed2?.trackId)
    }

    @Test
    fun asyncCookie_parse_rejectsMalformed() {
        assertEquals(null, PerfettoCookie.parse(null))
        assertEquals(null, PerfettoCookie.parse(""))
        assertEquals(null, PerfettoCookie.parse("android"))
        assertEquals(null, PerfettoCookie.parse("|42"))
        assertEquals(null, PerfettoCookie.parse("android|"))
        assertEquals(null, PerfettoCookie.parse("android|notanumber"))
        assertEquals(null, PerfettoCookie.parse("android|0"))
    }
}
