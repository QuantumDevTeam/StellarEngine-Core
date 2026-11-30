// StellarEngine
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file Profiling/Abi/ProfilerEvent.h
/// @brief One event of a profiler, as C# and C++ write it. Mirrors `Stellar.Kernel.Profiling.ProfilerEvent`.
#ifndef STELLAR_KERNEL_PROFILING_ABI_PROFILER_EVENT_H
#define STELLAR_KERNEL_PROFILING_ABI_PROFILER_EVENT_H

#include "Abi/Abi.h"
#include "Profiling/Abi/ProfilerEventKind.h"

/// @brief One event of a profiler. Mirrors `Stellar.Kernel.Profiling.ProfilerEvent`.
using StellarProfilerEvent = struct StellarProfilerEvent
{
    /// @brief When, in ticks of the high-resolution clock of the platform: QueryPerformanceCounter on Windows,
    /// CLOCK_MONOTONIC in nanoseconds elsewhere, which is what Stopwatch.GetTimestamp reads in C#.
    int64_t timestamp;

    /// @brief The number of the marker, the loop or the counter, as `Stellar.Kernel.Profiling.ProfilerMarkers` gives
    /// it. 0 is no marker.
    int32_t marker;

    /// @brief What happened: STELLAR_PROFILER_BEGIN and the others.
    uint16_t kind;

    /// @brief Zero.
    uint16_t reserved;

    /// @brief The value of a counter, the index of a frame, or what an instant carries; 0 otherwise.
    int64_t value;
};

// checks
#ifdef __cplusplus
static_assert(sizeof(StellarProfilerEvent) == 24, "StellarProfilerEvent layout is part of the ABI");
#endif

#endif
