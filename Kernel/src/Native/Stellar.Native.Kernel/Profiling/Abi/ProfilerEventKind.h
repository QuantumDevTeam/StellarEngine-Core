// StellarEngine
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file Profiling/Abi/ProfilerEventKind.h
/// @brief What a profiler event says. Mirrors `Stellar.Kernel.Profiling.ProfilerEventKind`.
#ifndef STELLAR_KERNEL_PROFILING_ABI_PROFILER_EVENT_KIND_H
#define STELLAR_KERNEL_PROFILING_ABI_PROFILER_EVENT_KIND_H


enum
{
    /// @brief A marked span of work starts on this thread.
    STELLAR_PROFILER_BEGIN = 0,

    /// @brief The last span of the same marker that started on this thread ends.
    STELLAR_PROFILER_END = 1,

    /// @brief Something happened at one moment.
    STELLAR_PROFILER_INSTANT = 2,

    /// @brief A counter has a value.
    STELLAR_PROFILER_COUNTER = 3,

    /// @brief A frame of a loop starts: the marker is the loop, the value its frame index.
    STELLAR_PROFILER_FRAME = 4
};

#endif
