// StellarEngine
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file Exports.cpp
/// @brief The C ABI of {{ModuleNativeId}}: thin calls into the class, no exception crosses it.
#include "include/{{ModuleIdentifier}}/{{ModuleIdentifier}}.h"

#include <new>

using Stellar::Native::{{ModuleIdentifier}}::{{ModuleIdentifier}};

namespace
{
    {{ModuleIdentifier}}* Of(Stellar{{ModuleIdentifier}}* instance) noexcept
    {
        return reinterpret_cast<{{ModuleIdentifier}}*>(instance);
    }

    /// @brief Runs a call; an exception becomes a result, since none may reach C# or another module.
    template <typename TCall>
    StellarResult Guarded(TCall&& call) noexcept
    {
        try
        {
            return call();
        }
        catch (const std::bad_alloc&)
        {
            return STELLAR_RESULT_OUT_OF_MEMORY;
        }
        catch (...)
        {
            return STELLAR_RESULT_NATIVE_EXCEPTION;
        }
    }
}

STELLAR_EXTERN_C StellarResult STELLAR_CALL stellar_{{ModuleSymbol}}_create(Stellar{{ModuleIdentifier}}** instance)
{
    if (instance == nullptr) return STELLAR_RESULT_INVALID_ARGUMENT;
    *instance = nullptr;

    return Guarded([&]
    {
        *instance = reinterpret_cast<Stellar{{ModuleIdentifier}}*>(new {{ModuleIdentifier}}());
        return STELLAR_RESULT_OK;
    });
}

STELLAR_EXTERN_C void STELLAR_CALL stellar_{{ModuleSymbol}}_destroy(Stellar{{ModuleIdentifier}}* instance)
{
    delete Of(instance);
}

// #<{{Mark.WIP}}> an example to replace
STELLAR_EXTERN_C StellarResult STELLAR_CALL stellar_{{ModuleSymbol}}_add(Stellar{{ModuleIdentifier}}* instance,
    int64_t value, int64_t* total)
{
    if (instance == nullptr || total == nullptr) return STELLAR_RESULT_INVALID_ARGUMENT;
    return Guarded([&]
    {
        *total = Of(instance)->Add(value);
        return STELLAR_RESULT_OK;
    });
}
