// StellarEngine
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file include/PInvoke/Memory.h
/// @brief The allocators (since 3.1).
#pragma once

#include "include/PInvoke/macro.h"
#include "include/PInvoke/Contexts.h"

/// @brief Gets the functions of the allocators (Memory/Abi.h of the Kernel). They are called directly, not through
/// exports: a block is given and freed without a P/Invoke stub.
STELLAR_PINVOKE_API StellarResult STELLAR_CALL stellar_memory_get_api(Ptr<Ptr<const StellarMemoryApi>> api);

/// @brief Gets the allocator of a context, without a reference: acquire it to keep it.
STELLAR_PINVOKE_API StellarResult STELLAR_CALL stellar_core_context_get_allocator(
    Ptr<StellarCoreContext> context, Ptr<Ptr<StellarAllocator>> allocator);
