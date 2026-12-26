// StellarEngine
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

#include "Exports/Exports.h"

using namespace Stellar::Native::Core;

StellarResult STELLAR_CALL stellar_memory_get_api(Ptr<Ptr<const StellarMemoryApi>> api)
{
    STELLAR_REQUIRE(api)

    *api = &Memory::Allocator::Api();
    return STELLAR_RESULT_OK;
}

StellarResult STELLAR_CALL stellar_core_context_get_allocator(Ptr<StellarCoreContext> context,
                                                              Ptr<Ptr<StellarAllocator>> allocator)
{
    STELLAR_REQUIRE(allocator)

    *allocator = Interop::ContextOf(context).Allocator().ToAbi();
    return STELLAR_RESULT_OK;
}
