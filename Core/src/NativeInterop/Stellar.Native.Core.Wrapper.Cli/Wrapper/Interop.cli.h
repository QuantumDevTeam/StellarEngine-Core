// StellarEngine
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file Wrapper/Interop.cli.h
/// @brief What every class of this wrapper includes: the native core, and the conversions and calls every C++/CLI
/// wrapper shares (Interop/).
///
/// The managed classes live in `Stellar.Core` and the native ones in `Stellar::Native::Core`. Inside a managed
/// namespace an unqualified `Native` or `Core` is ambiguous, so native types are always reached through `nc`.
#pragma once
// ReSharper disable CppUnusedIncludeDirective

#include "include/Kernel/kernel.h"
#include "include/Core/core.h"
#include "include/Core/core_interop.h"

#include "Interop/NativeConvert.cli.h"
#include "Interop/NativeCall.cli.h"

namespace nc = ::Stellar::Native::Core;

namespace Stellar::Core::Native
{
    using ::Stellar::Core::Interop::NativeConvert;
    using ::Stellar::Core::Interop::NativeCall;
    using ::Stellar::Core::Interop::NativeNew;
    using ::Stellar::Core::Interop::ThrowIfFailed;
}
