package com.hamersoft.unityperfetto

enum class Backend(val value: Int) {
    IN_PROCESS(0),
    SYSTEM(1);

    companion object {
        fun from(value: Int): Backend = entries.firstOrNull { it.value == value }
            ?: throw IllegalArgumentException("Unknown Perfetto backend: $value")
    }
}

enum class Status(val value: Int) {
    OK(0),
    NOT_INITIALIZED(1),
    ALREADY_INITIALIZED(2),
    INVALID_ARGUMENT(3),
    NOT_SUPPORTED(4),
    INTERNAL(5),
    NO_SESSION(6);

    companion object {
        fun from(value: Int): Status = entries.firstOrNull { it.value == value }
            ?: throw IllegalArgumentException("Unknown Perfetto status: $value")
    }
}

/** Cookie for cross-boundary async spans (e.g. Android host -> Unity via UnityPlayer.UnitySendMessage). */
data class PerfettoAsyncCookie(val category: String, val trackId: Long)

object PerfettoCookie {
    /** Format: "category|trackId". */
    fun encode(category: String, trackId: Long): String = "$category|$trackId"

    /** Parses a cookie produced by [encode]. Returns null when malformed. */
    fun parse(cookie: String?): PerfettoAsyncCookie? {
        if (cookie.isNullOrEmpty()) return null
        val sep = cookie.lastIndexOf('|')
        if (sep <= 0 || sep >= cookie.length - 1) return null
        val category = cookie.substring(0, sep)
        val trackId = cookie.substring(sep + 1).toLongOrNull() ?: return null
        if (trackId == 0L) return null
        return PerfettoAsyncCookie(category, trackId)
    }
}
