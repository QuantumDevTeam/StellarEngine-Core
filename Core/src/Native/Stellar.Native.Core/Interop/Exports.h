// StellarEngine
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file Interop/Exports.h
/// @brief The conventions of flat exports, shared by every library that exports C functions for P/Invoke: the one of
/// the native core and those of native modules.
///
/// - every function returns a StellarResult and never throws: Failures::Guard catches, and keeps the message as the
///   last error of the calling thread;
/// - a yes/no answer comes back through an `int32_t` out parameter, so that "no" is never mistaken for a failure;
/// - text is UTF-8. A function that fills a buffer always writes the required size to @c required and returns
///   STELLAR_RESULT_BUFFER_TOO_SMALL when it does not fit.
#pragma once

#include <cstring>

/// @brief Returns STELLAR_RESULT_INVALID_ARGUMENT from the calling export when the condition does not hold.
#define STELLAR_REQUIRE(...) \
    if (!(__VA_ARGS__))      \
        return STELLAR_RESULT_INVALID_ARGUMENT;

namespace Stellar::Native::Core::Interop
{
    /// @brief Reads a view of the C ABI; null data is an empty view.
    [[nodiscard]] constexpr std::string_view ToView(
        StellarStringView text
    ) noexcept
    {
        return text.data == nullptr ? std::string_view{} : std::string_view(text.data, text.size);
    }

    /// @brief Gives a yes/no answer through its out parameter.
    [[nodiscard]] inline StellarResult Answer(
        Ptr<int32_t> out, bool value
    ) noexcept
    {
        if (!out)
            return STELLAR_RESULT_INVALID_ARGUMENT;

        *out = value ? 1 : 0;
        return STELLAR_RESULT_OK;
    }

    /// @brief Writes text with a terminator, following the buffer protocol above.
    [[nodiscard]] inline StellarResult CopyText(
        std::string_view text, Ptr<char> buffer, size_t capacity, Ptr<size_t> required
    ) noexcept
    {
        if (!required)
            return STELLAR_RESULT_INVALID_ARGUMENT;

        *required = text.size();

        if (!buffer || capacity <= text.size())
            return STELLAR_RESULT_BUFFER_TOO_SMALL;

        std::memcpy(buffer.get(), text.data(), text.size());
        buffer.get()[text.size()] = '\0';

        return STELLAR_RESULT_OK;
    }
}
