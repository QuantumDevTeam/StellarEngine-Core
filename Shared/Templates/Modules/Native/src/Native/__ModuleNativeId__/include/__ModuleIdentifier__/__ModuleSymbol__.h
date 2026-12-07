// {{ModuleId}}
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file include/{{ModuleIdentifier}}/{{ModuleSymbol}}.h
/// @brief Header of {{ModuleNativeId}}: what its public classes need from outside, its macros and the forward
/// declarations of its classes. Include it after Kernel/kernel.h; the classes come with {{ModuleIdentifier}}/{{ModuleSymbol}}_interop.h.
#pragma once
// ReSharper disable CppUnusedIncludeDirective

// include it. The classes have no includes of their own: inside the DLL pch.h brings this header
#include <cstdint>

#include "include/{{ModuleIdentifier}}/macro.h"

/// @brief The native part of {{ModuleId}}.
namespace Stellar::Native::{{ModuleIdentifier}}
{
    class Counter;
}
