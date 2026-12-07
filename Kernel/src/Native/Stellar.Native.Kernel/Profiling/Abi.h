// StellarEngine
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file Profiling/Abi.h
/// @brief Aggregate include for the C ABI of profiling: the event of a profiler.
///
/// The profiler is a module. It keeps the events of each thread in a native list (Memory/Abi.h) of StellarProfilerEvent,
/// so events written by C# and by native code go into the same buffers, on one clock, without a conversion.
///
///     Abi/ProfilerEventKind.h   what an event says
///     Abi/ProfilerEvent.h       one event
#ifndef STELLAR_KERNEL_PROFILING_ABI_H
#define STELLAR_KERNEL_PROFILING_ABI_H
// ReSharper disable CppUnusedIncludeDirective

#include "Abi/ProfilerEventKind.h"
#include "Abi/ProfilerEvent.h"

#endif
