// StellarEngine
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

#include "include/{{ModuleIdentifier}}/{{ModuleIdentifier}}.h"

namespace Stellar::Native::{{ModuleIdentifier}}
{
    // #<{{Mark.WIP}}> an example to replace
    int64_t {{ModuleIdentifier}}::Add(int64_t value) noexcept
    {
        _total += value;
        return _total;
    }

    int64_t {{ModuleIdentifier}}::Total() const noexcept
    {
        return _total;
    }
}
