// {{ModuleId}}
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file include/PInvoke/Counter.h
/// @brief The flat calls of Stellar::Native::{{ModuleIdentifier}}::Counter.
// #<{{Mark.WIP}}> an example to replace: the calls of a class
#pragma once

#include "include/PInvoke/macro.h"

/// @brief A Stellar::Native::{{ModuleIdentifier}}::Counter. Opaque.
using Stellar{{ModuleIdentifier}}Counter = struct Stellar{{ModuleIdentifier}}Counter;

/// @brief Creates a counter; the caller destroys it.
STELLAR_{{ModuleMacro}}_PINVOKE_API StellarResult STELLAR_CALL stellar_{{ModuleSymbol}}_counter_create(Ptr<Ptr<Stellar{{ModuleIdentifier}}Counter>> counter);

/// @brief Destroys a counter. Null is refused.
STELLAR_{{ModuleMacro}}_PINVOKE_API StellarResult STELLAR_CALL stellar_{{ModuleSymbol}}_counter_destroy(Ptr<Stellar{{ModuleIdentifier}}Counter> counter);

STELLAR_{{ModuleMacro}}_PINVOKE_API StellarResult STELLAR_CALL stellar_{{ModuleSymbol}}_counter_add(Ptr<Stellar{{ModuleIdentifier}}Counter> counter, int64_t value, Ptr<int64_t> total);
STELLAR_{{ModuleMacro}}_PINVOKE_API StellarResult STELLAR_CALL stellar_{{ModuleSymbol}}_counter_get_total(Ptr<Stellar{{ModuleIdentifier}}Counter> counter, Ptr<int64_t> total);
