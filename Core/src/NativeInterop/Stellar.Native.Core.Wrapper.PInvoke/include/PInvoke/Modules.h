// StellarEngine
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file include/PInvoke/Modules.h
/// @brief The native modules of a context.
#pragma once

#include "include/PInvoke/macro.h"
#include "include/PInvoke/Contexts.h"

STELLAR_PINVOKE_API StellarResult STELLAR_CALL stellar_module_load(Ptr<StellarCoreContext> context,
                                                                   StellarStringView path, Ptr<StellarHandle> module);
STELLAR_PINVOKE_API StellarResult STELLAR_CALL stellar_module_unload(Ptr<StellarCoreContext> context,
                                                                     StellarHandle module, Ptr<int32_t> unloaded);
STELLAR_PINVOKE_API StellarResult STELLAR_CALL stellar_module_get_name(Ptr<StellarCoreContext> context,
                                                                       StellarHandle module, Ptr<char> buffer,
                                                                       size_t capacity, Ptr<size_t> required);
STELLAR_PINVOKE_API StellarResult STELLAR_CALL stellar_module_count(Ptr<StellarCoreContext> context, Ptr<size_t> count);
