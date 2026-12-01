// {{ModuleId}}
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

#include "Exports/Exports.h"

using namespace Stellar::Native::Core;

StellarResult STELLAR_CALL stellar_{{ModuleSymbol}}_get_abi_version(Ptr<StellarContractVersion> version)
{
    STELLAR_REQUIRE(version)

    *version = {
        .major = STELLAR_{{ModuleMacro}}_PINVOKE_ABI_MAJOR,
        .minor = STELLAR_{{ModuleMacro}}_PINVOKE_ABI_MINOR
    };

    return STELLAR_RESULT_OK;
}

StellarResult STELLAR_CALL stellar_{{ModuleSymbol}}_get_last_error(Ptr<char> buffer, size_t capacity, Ptr<size_t> required)
{
    // Guard keeps the message in the native core, for the calling thread
    return Interop::CopyText(Failures::GetLastError(), buffer, capacity, required);
}
