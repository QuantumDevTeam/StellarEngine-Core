// StellarEngine
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file Memory/Abi/NativeList.h
/// @brief A native list: the header, in native memory, of a buffer of elements of one size.
#ifndef STELLAR_KERNEL_MEMORY_ABI_NATIVE_LIST_H
#define STELLAR_KERNEL_MEMORY_ABI_NATIVE_LIST_H

#include "Abi/Abi.h"
#include "Memory/Abi/Allocator.h"

/// @brief Set in StellarNativeList::lock while a writer holds the list.
#define STELLAR_NATIVE_LIST_WRITER 0x40000000

/// @brief Set in StellarNativeList::lock while a writer waits: new readers wait behind it.
#define STELLAR_NATIVE_LIST_WAITING 0x20000000

/// @brief A native list: the header, in native memory, of a buffer of elements of one size.
///
/// The list that made the header owns it. Others read and change it through the lock, when the list is a concurrent
/// one: the number of readers in the low bits, STELLAR_NATIVE_LIST_WRITER for a writer, STELLAR_NATIVE_LIST_WAITING
/// for a writer that waits. Mirrors `Stellar.Core.Memory.NativeListHeader`.
using StellarNativeList = struct StellarNativeList
{
    /// @brief The elements; null while the capacity is 0.
    void* data;

    /// @brief How many elements there are.
    int32_t count;

    /// @brief How many elements the buffer holds.
    int32_t capacity;

    /// @brief Size of one element, in bytes: a reader checks it is the type it expects.
    int32_t elementSize;

    /// @brief The lock of a concurrent list; 0 for a list with one owner.
    int32_t lock;

    /// @brief Changes with every change of the elements' places: an enumeration checks it.
    uint32_t version;

    /// @brief Alignment of the buffer.
    uint32_t alignment;

    /// @brief The allocator of the header and of the buffer; the list holds a reference to it.
    StellarAllocator* allocator;
};

// checks
#ifdef __cplusplus
static_assert(sizeof(void*) != 8 || sizeof(StellarNativeList) == 40, "StellarNativeList layout is part of the ABI");
#endif

#endif
