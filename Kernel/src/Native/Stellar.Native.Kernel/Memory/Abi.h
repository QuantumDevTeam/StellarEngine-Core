// StellarEngine
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file Memory/Abi.h
/// @brief Aggregate include for native memory across the boundary: allocators and the layout of a native list.
///
/// Objects cross the boundary as handles; memory that both sides work on crosses as itself. A native list is a
/// header and a buffer in native memory: C# sees the buffer as a Span, C++ as a std::span, and a native module gets
/// the header without a copy. Memory is always freed by the allocator that gave it, through StellarMemoryApi, so a
/// module built against another C runtime never frees what it did not allocate.
///
///     Abi/MemoryContract.h   the version of the contract
///     Abi/Allocator.h        an allocator, and what it holds
///     Abi/MemoryApi.h        the functions of the allocators
///     Abi/NativeList.h       the header of a native list
#ifndef STELLAR_KERNEL_MEMORY_ABI_H
#define STELLAR_KERNEL_MEMORY_ABI_H
// ReSharper disable CppUnusedIncludeDirective

#include "Abi/MemoryContract.h"
#include "Abi/Allocator.h"
#include "Abi/MemoryApi.h"
#include "Abi/NativeList.h"

#endif
