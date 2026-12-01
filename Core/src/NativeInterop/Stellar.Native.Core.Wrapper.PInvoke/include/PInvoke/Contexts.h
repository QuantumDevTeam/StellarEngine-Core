// StellarEngine
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file include/PInvoke/Contexts.h
/// @brief The registries of one engine.
#pragma once

#include "include/PInvoke/macro.h"

/// @brief The registries of one engine: an opaque Stellar::Native::Core::CoreContext.
using StellarCoreContext = struct StellarCoreContext;

/// @brief Creates a context, with empty registries.
STELLAR_PINVOKE_API StellarResult STELLAR_CALL stellar_core_context_create(Ptr<Ptr<StellarCoreContext>> context);

/// @brief Destroys a context and its registries, unloading its native modules. Null is refused.
STELLAR_PINVOKE_API StellarResult STELLAR_CALL stellar_core_context_destroy(Ptr<StellarCoreContext> context);
