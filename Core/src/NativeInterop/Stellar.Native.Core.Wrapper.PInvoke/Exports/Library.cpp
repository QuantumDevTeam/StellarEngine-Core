// StellarEngine
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

#include "Exports/Exports.h"

using namespace Stellar::Native::Core;

StellarResult STELLAR_CALL stellar_core_get_abi_version(Ptr<StellarContractVersion> version)
{
    STELLAR_REQUIRE(version)

    *version = {STELLAR_PINVOKE_ABI_MAJOR, STELLAR_PINVOKE_ABI_MINOR};
    return STELLAR_RESULT_OK;
}

StellarResult STELLAR_CALL stellar_core_get_last_error(Ptr<char> buffer, size_t capacity, Ptr<size_t> required)
{
    return Interop::CopyText(Failures::GetLastError(), buffer, capacity, required);
}
