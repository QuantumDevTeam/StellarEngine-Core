// {{ModuleId}}
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

#include "pch.h"
#include "Counter.h"

// #<{{Mark.WIP}}> an example to replace
namespace Stellar::Native::{{ModuleIdentifier}}
{
    int64_t Counter::Add(int64_t value) noexcept
    {
        _total += value;
        return _total;
    }

    int64_t Counter::GetTotal() const noexcept
    {
        return _total;
    }
}
