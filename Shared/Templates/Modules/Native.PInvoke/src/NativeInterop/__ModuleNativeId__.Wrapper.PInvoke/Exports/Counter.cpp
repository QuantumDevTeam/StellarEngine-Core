// {{ModuleId}}
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

#include "Exports/Exports.h"

// #<{{Mark.WIP}}> an example to replace

using Stellar::Native::Core::Failures::Guard;
using Stellar::Native::{{ModuleIdentifier}}::Counter;

namespace
{
    [[nodiscard]] Link<Counter> Of(Ptr<Stellar{{ModuleIdentifier}}Counter> counter) noexcept
    {
        return *reinterpret_cast<Counter*>(counter.get());
    }
}

StellarResult STELLAR_CALL stellar_{{ModuleSymbol}}_counter_create(Ptr<Ptr<Stellar{{ModuleIdentifier}}Counter>> counter)
{
    STELLAR_REQUIRE(counter)

    *counter = nullptr;
    return Guard([&]
    {
        *counter = reinterpret_cast<Stellar{{ModuleIdentifier}}Counter*>(new Counter());
        return STELLAR_RESULT_OK;
    });
}

StellarResult STELLAR_CALL stellar_{{ModuleSymbol}}_counter_destroy(Ptr<Stellar{{ModuleIdentifier}}Counter> counter)
{
    STELLAR_REQUIRE(counter)

    return Guard([&]
    {
        delete &Of(counter);
        return STELLAR_RESULT_OK;
    });
}

StellarResult STELLAR_CALL stellar_{{ModuleSymbol}}_counter_add(Ptr<Stellar{{ModuleIdentifier}}Counter> counter, int64_t value, Ptr<int64_t> total)
{
    STELLAR_REQUIRE(counter && total)

    *total = Of(counter).Add(value);
    return STELLAR_RESULT_OK;
}

StellarResult STELLAR_CALL stellar_{{ModuleSymbol}}_counter_get_total(Ptr<Stellar{{ModuleIdentifier}}Counter> counter, Ptr<int64_t> total)
{
    STELLAR_REQUIRE(counter && total)

    *total = Of(counter).GetTotal();
    return STELLAR_RESULT_OK;
}
