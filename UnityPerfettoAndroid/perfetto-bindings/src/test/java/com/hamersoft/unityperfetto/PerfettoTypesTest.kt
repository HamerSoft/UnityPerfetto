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
}
