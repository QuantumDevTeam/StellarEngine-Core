// {{ModuleId}}
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file Wrapper/Interop.cli.h
/// @brief What every class of this wrapper includes: the native core, the native part of the module, and the
/// conversions and calls every C++/CLI wrapper shares (Interop/ of the wrapper of the core, $(StellarNativeCoreCliDir)).
///
/// The managed classes live in `{{ModuleId}}` and the native ones in `Stellar::Native::{{ModuleIdentifier}}`. Inside a
/// managed namespace an unqualified `Native` or `{{ModuleIdentifier}}` is ambiguous, so native types are always reached
/// through `nm` (the native module) and `nc` (the native core).
#pragma once
// ReSharper disable CppUnusedIncludeDirective

#include "include/Kernel/kernel.h"
#include "include/Core/core.h"
#include "include/Core/core_interop.h"
#include "include/{{ModuleIdentifier}}/{{ModuleSymbol}}.h"
#include "include/{{ModuleIdentifier}}/{{ModuleSymbol}}_interop.h"

#include "Interop/NativeConvert.cli.h"
#include "Interop/NativeCall.cli.h"

namespace nc = ::Stellar::Native::Core;
namespace nm = ::Stellar::Native::{{ModuleIdentifier}};

namespace {{ModuleNamespace}}::Native
{
    using ::Stellar::Core::Interop::NativeConvert;
    using ::Stellar::Core::Interop::NativeCall;
    using ::Stellar::Core::Interop::NativeNew;
    using ::Stellar::Core::Interop::ThrowIfFailed;
}
