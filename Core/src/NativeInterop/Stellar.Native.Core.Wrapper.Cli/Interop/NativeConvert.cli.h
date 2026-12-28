// StellarEngine
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file Interop/NativeConvert.cli.h
/// @brief Conversions between the native core and .NET, for every C++/CLI wrapper: the one of the core and those of
/// native modules (their projects have this folder on the include path: $(StellarNativeCoreCliDir)).
///
/// Include it after Kernel/kernel.h, Core/core.h and Core/core_interop.h.
#pragma once

#ifndef __cplusplus_cli
#error "Interop/NativeConvert.cli.h is C++/CLI: include it from a /clr translation unit only"
#endif

#include <cstring>
#include <string>
#include <string_view>

namespace Stellar::Core::Interop
{
    using namespace System;
    using namespace System::Text;

    /// Conversions of identifiers, handles and text. Private: every wrapper compiles its own.
    private ref class NativeConvert abstract sealed
    {
    public:
        // The identifier of the Kernel has the layout of the native one: 16 bytes, copied as they are
        static ::Stellar::Native::Core::Identifier ToNative(::Stellar::Kernel::Identifier id)
        {
            pin_ptr<::Stellar::Kernel::Identifier> pinned = &id;
            ::Stellar::Native::Core::Identifier::Bytes bytes;
            std::memcpy(bytes.data(), pinned, bytes.size());
            return ::Stellar::Native::Core::Identifier(bytes);
        }

        static ::Stellar::Kernel::Identifier ToManaged(Link<const ::Stellar::Native::Core::Identifier> id)
        {
            ::Stellar::Kernel::Identifier result;
            pin_ptr<::Stellar::Kernel::Identifier> pinned = &result;
            std::memcpy(pinned, id.GetData().data(), id.GetData().size());
            return result;
        }

        static StellarHandle ToNative(::Stellar::Kernel::Interop::NativeHandle handle)
        {
            return StellarHandle{handle.Index, handle.Generation};
        }

        static ::Stellar::Kernel::Interop::NativeHandle ToManaged(StellarHandle handle)
        {
            return ::Stellar::Kernel::Interop::NativeHandle(handle.index, handle.generation);
        }

        static std::string ToNative(String^ text)
        {
            if (String::IsNullOrEmpty(text))
                return {};

            array<Byte>^ bytes = Encoding::UTF8->GetBytes(text);
            pin_ptr<Byte> data = &bytes[0];

            return std::string(reinterpret_cast<const char*>(static_cast<Byte*>(data)), bytes->Length);
        }

        static String^ ToManaged(std::string_view text)
        {
            return text.empty()
                       ? String::Empty
                       : Encoding::UTF8->GetString(
                           reinterpret_cast<unsigned char*>(const_cast<char*>(text.data())),
                           static_cast<int>(text.size()));
        }
    };
}
