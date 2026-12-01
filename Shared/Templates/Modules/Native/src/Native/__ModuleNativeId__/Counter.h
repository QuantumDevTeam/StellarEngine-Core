// {{ModuleId}}
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file Counter.h
/// @brief An object of the module that an engine owns.
///
/// Every object is an instance: an engine makes its own, nothing is global.
#pragma once

#include <cstdint>

namespace Stellar::Native::{{ModuleIdentifier}}
{
    // #<{{Mark.WIP}}> an example to replace: the class of the module
    /// @brief Keeps a total.
    class STELLAR_{{ModuleMacro}}_API Counter final
    {
    public:
        Counter() = default;
        ~Counter() = default;

        Counter(const Counter&) = delete;
        Counter& operator=(const Counter&) = delete;

        /// @brief Adds a value to the total.
        /// @return The total.
        int64_t Add(int64_t value) noexcept;

        /// @brief Gets the total.
        [[nodiscard]] int64_t GetTotal() const noexcept;

    private:
        int64_t _total = 0;
    };
}
