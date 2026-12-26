// StellarEngine
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

#include "Exports/Exports.h"

using namespace Stellar::Native::Core;
using Failures::Guard;

StellarResult STELLAR_CALL stellar_module_load(Ptr<StellarCoreContext> context, StellarStringView path,
                                               Ptr<StellarHandle> module)
{
    STELLAR_REQUIRE(module)

    return Guard([&]
    {
        *module = Interop::ContextOf(context).Modules().Load(Interop::ToView(path));
        return STELLAR_RESULT_OK;
    });
}

StellarResult STELLAR_CALL stellar_module_unload(Ptr<StellarCoreContext> context, StellarHandle module,
                                                 Ptr<int32_t> unloaded)
{
    STELLAR_REQUIRE(unloaded)

    return Guard([&] { return Interop::Answer(unloaded, Interop::ContextOf(context).Modules().Unload(module)); });
}

StellarResult STELLAR_CALL stellar_module_get_name(Ptr<StellarCoreContext> context, StellarHandle module,
                                                   Ptr<char> buffer, size_t capacity, Ptr<size_t> required)
{
    return Guard([&]
    {
        const auto name = Interop::ContextOf(context).Modules().GetName(module);
        if (!name.has_value())
            return static_cast<StellarResult>(STELLAR_RESULT_INVALID_HANDLE);

        return Interop::CopyText(*name, buffer, capacity, required);
    });
}

StellarResult STELLAR_CALL stellar_module_count(Ptr<StellarCoreContext> context, Ptr<size_t> count)
{
    STELLAR_REQUIRE(count)

    *count = Interop::ContextOf(context).Modules().size();
    return STELLAR_RESULT_OK;
}
