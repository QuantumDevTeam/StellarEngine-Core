// StellarEngine
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file include/{{ModuleIdentifier}}/{{ModuleIdentifier}}.h
/// @brief The public face of {{ModuleNativeId}}: the class for native modules that link it, and the C ABI for C#
/// (P/Invoke) and for native modules that do not.
///
/// Every object is an instance: an engine makes its own through stellar_{{ModuleSymbol}}_create, nothing is global.
#pragma once

#include <cstdint>

#include "Abi/Abi.h"

#ifdef STELLAR_{{ModuleMacro}}_EXPORTS
#define STELLAR_{{ModuleMacro}}_API STELLAR_DLL_EXPORT
#else
#define STELLAR_{{ModuleMacro}}_API STELLAR_DLL_IMPORT
#endif

namespace Stellar::Native::{{ModuleIdentifier}}
{
    // #<{{Mark.WIP}}> an example to replace: the class of the module
    /// @brief The object of the module that an engine owns.
    class STELLAR_{{ModuleMacro}}_API {{ModuleIdentifier}}
    {
    public:
        {{ModuleIdentifier}}() = default;
        ~{{ModuleIdentifier}}() = default;

        {{ModuleIdentifier}}(const {{ModuleIdentifier}}&) = delete;
        {{ModuleIdentifier}}& operator=(const {{ModuleIdentifier}}&) = delete;

        /// @brief Adds a value to the total.
        /// @return The total.
        int64_t Add(int64_t value) noexcept;

        [[nodiscard]] int64_t Total() const noexcept;

    private:
        int64_t _total = 0;
    };
}

// ---- The C ABI ------------------------------------------------------------------------------------------------------
// Stellar{{ModuleIdentifier}}* is a {{ModuleIdentifier}}*. No call throws: errors are StellarResult values.

/// @brief A {{ModuleIdentifier}}. Opaque.
typedef struct Stellar{{ModuleIdentifier}} Stellar{{ModuleIdentifier}};

STELLAR_EXTERN_C STELLAR_{{ModuleMacro}}_API StellarResult STELLAR_CALL stellar_{{ModuleSymbol}}_create(
    Stellar{{ModuleIdentifier}}** instance);
STELLAR_EXTERN_C STELLAR_{{ModuleMacro}}_API void STELLAR_CALL stellar_{{ModuleSymbol}}_destroy(
    Stellar{{ModuleIdentifier}}* instance);

// #<{{Mark.WIP}}> an example to replace: one call of the class
STELLAR_EXTERN_C STELLAR_{{ModuleMacro}}_API StellarResult STELLAR_CALL stellar_{{ModuleSymbol}}_add(
    Stellar{{ModuleIdentifier}}* instance, int64_t value, int64_t* total);
