// StellarEngine
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file Memory/Abi/MemoryApi.h
/// @brief The functions of the allocators, for code that does not link the native core.
#ifndef STELLAR_KERNEL_MEMORY_ABI_MEMORY_API_H
#define STELLAR_KERNEL_MEMORY_ABI_MEMORY_API_H

#include "Abi/Abi.h"
#include "Memory/Abi/MemoryContract.h"
#include "Memory/Abi/Allocator.h"

/// @brief The functions of the allocators, for code that does not link the native core: the managed wrapper over
/// P/Invoke, native modules.
using StellarMemoryApi = struct StellarMemoryApi
{
    /// @brief Size of this structure as the core knows it. New fields only ever go to the end.
    uint32_t structSize;

    /// @brief Version of the memory contract.
    StellarContractVersion contract;

    /// @brief Makes an allocator with one reference, the caller's. Null when out of memory.
    StellarAllocator* (STELLAR_CALL*create)(void);

    /// @brief Adds a reference.
    void (STELLAR_CALL*acquire)(StellarAllocator* allocator);

    /// @brief Drops a reference: the last one destroys the allocator.
    void (STELLAR_CALL*release)(StellarAllocator* allocator);

    /// @brief Gives a block of @p size bytes aligned on @p alignment, a power of two. Null when out of memory, and for
    /// a size of 0.
    void* (STELLAR_CALL*allocate)(StellarAllocator* allocator, size_t size, size_t alignment);

    /// @brief Grows or shrinks a block, keeping its first bytes. Null when out of memory: the block is then untouched.
    void* (STELLAR_CALL*reallocate)(StellarAllocator* allocator, void* memory, size_t oldSize, size_t newSize,
                                    size_t alignment);

    /// @brief Frees a block the allocator gave, with the size it has. Null does nothing.
    void (STELLAR_CALL*free)(StellarAllocator* allocator, void* memory, size_t size);

    /// @brief Reads what the allocator holds.
    void (STELLAR_CALL*getStats)(const StellarAllocator* allocator, StellarMemoryStats* stats);
};

#endif
