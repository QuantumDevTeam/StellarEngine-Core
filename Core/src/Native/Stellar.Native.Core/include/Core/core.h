// StellarEngine
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file include/Core/core.h
/// @brief Header of the native core: what its public classes need from outside, its macros and the forward
/// declarations of its classes. Include it after Kernel/kernel.h; the classes come with Core/core_interop.h.
#pragma once
// ReSharper disable CppUnusedIncludeDirective

#include <cstddef>
#include <cstdint>
#include <memory>
#include <optional>
#include <string>
#include <string_view>

// custom directives
#include "macro.h"

/// @brief Native implementation of the basic concepts of the engine.
namespace Stellar::Native::Core
{
    struct Identifier;
    struct Label;
    class CoreContext;

    namespace Memory
    {
        class Allocator;
    }

    namespace Data::Registry {}

    namespace Modules
    {
        class ModuleRegistry;
    }
}
