// StellarEngine
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

#include "Exports/Exports.h"

using namespace Stellar::Native::Core;
using Failures::Guard;

StellarResult STELLAR_CALL stellar_identifier_create(Ptr<StellarUid> identifier)
{
    STELLAR_REQUIRE(identifier)

    return Guard([&]
    {
        *identifier = Identifier::Create().ToAbi();
        return STELLAR_RESULT_OK;
    });
}

StellarResult STELLAR_CALL stellar_identifier_parse(StellarStringView text, Ptr<StellarUid> identifier,
                                                    Ptr<int32_t> parsed)
{
    STELLAR_REQUIRE(identifier && parsed)

    const auto result = Identifier::Parse(Interop::ToView(text));
    if (result.has_value())
        *identifier = result->ToAbi();

    return Interop::Answer(parsed, result.has_value());
}

StellarResult STELLAR_CALL stellar_identifier_format(Ptr<const StellarUid> identifier, Ptr<char> buffer,
                                                     size_t capacity, Ptr<size_t> required)
{
    STELLAR_REQUIRE(identifier)

    return Guard([&] { return Interop::CopyText(Identifier(*identifier).ToString(), buffer, capacity, required); });
}
