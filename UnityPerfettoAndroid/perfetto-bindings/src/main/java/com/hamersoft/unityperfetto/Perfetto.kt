package com.hamersoft.unityperfetto

object Perfetto {
    init {
        System.loadLibrary("unityperfetto")
    }

    fun init(backend: Backend): Status = Status.from(nativeInit(backend.value))

    fun shutdown(): Status = Status.from(nativeShutdown())

    fun isInitialized(): Boolean = nativeIsInitialized() != 0

    fun startSession(config: ByteArray? = null): Status = Status.from(nativeStartSession(config))

    fun stopSession(): ByteArray? = nativeStopSession()

    fun stopSessionToFile(path: String): Status = Status.from(nativeStopSessionToFile(path))

    fun beginSlice(category: String, name: String) {
        nativeBeginSlice(category, name)
    }

    fun endSlice(category: String) {
        nativeEndSlice(category)
    }

    inline fun trace(category: String, name: String, block: () -> Unit) {
        beginSlice(category, name)
        try {
            block()
        } finally {
            endSlice(category)
        }
    }

    fun instant(category: String, name: String) {
        nativeInstant(category, name)
    }

    fun counter(category: String, name: String, value: Long) {
        nativeCounterInt64(category, name, value)
    }

    fun counter(category: String, name: String, value: Double) {
        nativeCounterDouble(category, name, value)
    }

    fun beginAsync(category: String, name: String, trackId: Long) {
        nativeBeginAsync(category, name, trackId)
    }

    fun endAsync(category: String, trackId: Long) {
        nativeEndAsync(category, trackId)
    }

    fun nextFlowId(): Long = nativeNextFlowId()

    fun setThreadName(name: String) {
        nativeSetThreadName(name)
    }

    fun lastError(): String = nativeLastError() ?: "ok"

    @JvmStatic
    private external fun nativeInit(backend: Int): Int

    @JvmStatic
    private external fun nativeShutdown(): Int

    @JvmStatic
    private external fun nativeIsInitialized(): Int

    @JvmStatic
    private external fun nativeStartSession(config: ByteArray?): Int

    @JvmStatic
    private external fun nativeStopSession(): ByteArray?

    @JvmStatic
    private external fun nativeStopSessionToFile(path: String): Int

    @JvmStatic
    private external fun nativeBeginSlice(category: String, name: String): Int

    @JvmStatic
    private external fun nativeEndSlice(category: String): Int

    @JvmStatic
    private external fun nativeInstant(category: String, name: String): Int

    @JvmStatic
    private external fun nativeCounterInt64(category: String, name: String, value: Long): Int

    @JvmStatic
    private external fun nativeCounterDouble(category: String, name: String, value: Double): Int

    @JvmStatic
    private external fun nativeBeginAsync(category: String, name: String, trackId: Long): Int

    @JvmStatic
    private external fun nativeEndAsync(category: String, trackId: Long): Int

    @JvmStatic
    private external fun nativeNextFlowId(): Long

    @JvmStatic
    private external fun nativeSetThreadName(name: String): Int

    @JvmStatic
    private external fun nativeLastError(): String?
}
