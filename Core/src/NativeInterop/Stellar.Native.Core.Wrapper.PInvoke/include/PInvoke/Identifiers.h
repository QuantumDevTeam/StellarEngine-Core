// StellarEngine
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file include/PInvoke/Identifiers.h
/// @brief Identifiers: made, parsed and formatted by the native core.
#pragma once

#include "include/PInvoke/macro.h"

STELLAR_PINVOKE_API StellarResult STELLAR_CALL stellar_identifier_create(Ptr<StellarUid> identifier);
STELLAR_PINVOKE_API StellarResult STELLAR_CALL stellar_identifier_parse(
    StellarStringView text, Ptr<StellarUid> identifier, Ptr<int32_t> parsed);
STELLAR_PINVOKE_API StellarResult STELLAR_CALL stellar_identifier_format(
    Ptr<const StellarUid> identifier, Ptr<char> buffer, size_t capacity, Ptr<size_t> required);
