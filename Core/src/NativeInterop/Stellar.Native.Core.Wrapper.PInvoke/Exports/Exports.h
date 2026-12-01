// StellarEngine
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file Exports/Exports.h
/// @brief What every file of the exports needs: the core, its conventions of flat exports, the declarations.
#pragma once
// ReSharper disable CppUnusedIncludeDirective

#include "include/Kernel/kernel.h"
#include "include/Core/core.h"
#include "include/Core/core_interop.h"
#include "include/PInvoke/exports.h"

namespace Stellar::Native::Core::Interop
{
    /// The context a call works in: the one given, or the default context of the process for null.
    [[nodiscard]] inline Link<CoreContext> ContextOf(Ptr<StellarCoreContext> context) noexcept
    {
        return context ? *reinterpret_cast<CoreContext*>(context.get()) : CoreContext::Default();
    }
}
