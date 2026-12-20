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
