// {{ModuleId}}
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file include/PInvoke/Library.h
/// @brief The library itself: its version and the last error of the calling thread.
#pragma once

#include "include/PInvoke/macro.h"

STELLAR_{{ModuleMacro}}_PINVOKE_API StellarResult STELLAR_CALL stellar_{{ModuleSymbol}}_get_abi_version(Ptr<StellarContractVersion> version);
STELLAR_{{ModuleMacro}}_PINVOKE_API StellarResult STELLAR_CALL stellar_{{ModuleSymbol}}_get_last_error(Ptr<char> buffer, size_t capacity, Ptr<size_t> required);
