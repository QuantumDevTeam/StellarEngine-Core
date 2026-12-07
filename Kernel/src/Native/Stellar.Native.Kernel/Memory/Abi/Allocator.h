// StellarEngine
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file Memory/Abi/Allocator.h
/// @brief An allocator of the native core, and what it holds.
#ifndef STELLAR_KERNEL_MEMORY_ABI_ALLOCATOR_H
#define STELLAR_KERNEL_MEMORY_ABI_ALLOCATOR_H

#include "Abi/Abi.h"

/// @brief An allocator of the native core: opaque, counted by references.
///
/// Every engine has one (its context's); anything may make one of its own to count its memory apart. An allocator
/// lives while it is referenced: by its maker, and by each block it gave that is not freed yet, so memory freed after
/// its engine is gone still finds its allocator.
using StellarAllocator = struct StellarAllocator;

/// @brief What an allocator holds now and held so far.
using StellarMemoryStats = struct StellarMemoryStats
{
    /// @brief Bytes in blocks not freed yet.
    uint64_t allocatedBytes;

    /// @brief Blocks not freed yet.
    uint64_t liveAllocations;

    /// @brief Blocks given since the allocator was made.
    uint64_t totalAllocations;

    /// @brief The most bytes held at once.
    uint64_t peakBytes;
};

// checks
#ifdef __cplusplus
static_assert(sizeof(StellarMemoryStats) == 32, "StellarMemoryStats layout is part of the ABI");
#endif

#endif
