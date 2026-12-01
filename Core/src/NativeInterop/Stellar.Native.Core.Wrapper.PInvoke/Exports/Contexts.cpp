// StellarEngine
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

#include "Exports/Exports.h"

using namespace Stellar::Native::Core;
using Failures::Guard;

StellarResult STELLAR_CALL stellar_core_context_create(Ptr<Ptr<StellarCoreContext>> context)
{
    STELLAR_REQUIRE(context)

    return Guard([&]
    {
        *context = reinterpret_cast<StellarCoreContext*>(new CoreContext());
        return STELLAR_RESULT_OK;
    });
}

StellarResult STELLAR_CALL stellar_core_context_destroy(Ptr<StellarCoreContext> context)
{
    STELLAR_REQUIRE(context)

    return Guard([&]
    {
        delete reinterpret_cast<CoreContext*>(context.get());
        return STELLAR_RESULT_OK;
    });
}
