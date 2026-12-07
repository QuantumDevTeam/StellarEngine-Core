// StellarEngine
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file Interop/NativeCall.cli.h
/// @brief Calls from C++/CLI into native code, for every C++/CLI wrapper: the one of the core and those of native
/// modules (their projects have this folder on the include path: $(StellarNativeCoreCliDir)).
///
/// Include it after Kernel/kernel.h, Core/core.h and Core/core_interop.h.
#pragma once

#ifndef __cplusplus_cli
#error "Interop/NativeCall.cli.h is C++/CLI: include it from a /clr translation unit only"
#endif

#include <exception>
#include <new>
#include <string>
#include <type_traits>

#include "Interop/NativeConvert.cli.h"

/*
    A C++ exception must never reach a managed frame: since .NET 9 the runtime handles exceptions in managed code
    itself, and a catch of a native type in C++/CLI code no longer sees an exception thrown by native code (it
    arrives as SEHException). So the call and its catch both live in native code. A template is compiled as
    managed or native by the #pragma state where it is defined, not where it is used: every instantiation below is
    native, wherever NativeCall or NativeNew is written.

        NativeCall<&nc::Modules::ModuleRegistry::Unload>(registry, handle)

    is a plain C++ call of the C++ method, nothing flat in between.
*/
#pragma managed(push, off)
namespace Stellar::Core::Interop::Detail
{
    /// What a native call ended with.
    struct NativeOutcome
    {
        StellarResult result = STELLAR_RESULT_OK;
        std::string message;
    };

    /// Turns what is being caught into an outcome. Called from a catch block only.
    inline NativeOutcome Caught() noexcept
    {
        try
        {
            throw;
        }
        catch (Link<const ::Stellar::Native::Core::Failures::NativeException> exception)
        {
            return {exception.GetResult(), exception.what()};
        }
        catch (Link<const std::bad_alloc>)
        {
            return {STELLAR_RESULT_OUT_OF_MEMORY, "Out of native memory"};
        }
        catch (Link<const std::exception> exception)
        {
            return {STELLAR_RESULT_NATIVE_EXCEPTION, exception.what()};
        }
        catch (...)
        {
            return {STELLAR_RESULT_UNKNOWN, "Unknown native exception"};
        }
    }

    /// Calls `(object.*Method)(arguments...)` and catches whatever it throws, in native code.
    template <auto Method, typename Result, typename Object, typename... Arguments>
    NativeOutcome InvokeMember(Link<Object> object, Ptr<Result> result, const Arguments&... arguments) noexcept
    {
        try
        {
            if constexpr (std::is_void_v<Result>)
                (object.*Method)(arguments...);
            else
                *result = (object.*Method)(arguments...);

            return {};
        }
        catch (...)
        {
            return Caught();
        }
    }

    /// Makes `new T(arguments...)` and catches whatever it throws, in native code.
    template <typename T, typename... Arguments>
    NativeOutcome InvokeNew(Ptr<T*> result, const Arguments&... arguments) noexcept
    {
        try
        {
            *result = new T(arguments...);
            return {};
        }
        catch (...)
        {
            return Caught();
        }
    }
}
#pragma managed(pop)

namespace Stellar::Core::Interop
{
    /// Turns a failed native call into a NativeCoreException.
    inline void ThrowIfFailed(Link<const Detail::NativeOutcome> outcome)
    {
        if (outcome.result != STELLAR_RESULT_OK)
            throw gcnew ::Stellar::Kernel::Interop::NativeCoreException(
                static_cast<::Stellar::Kernel::Interop::NativeResult>(outcome.result),
                NativeConvert::ToManaged(outcome.message));
    }

    /// Calls a native method; a native failure comes back as a NativeCoreException.
    template <auto Method, typename Object, typename... Arguments>
    auto NativeCall(Link<Object> object, const Arguments&... arguments)
    {
        using Result = std::remove_cvref_t<decltype((object.*Method)(arguments...))>;

        if constexpr (std::is_void_v<Result>)
        {
            ThrowIfFailed(Detail::InvokeMember<Method, void>(object, nullptr, arguments...));
        }
        else
        {
            Result result{};
            ThrowIfFailed(Detail::InvokeMember<Method, Result>(object, &result, arguments...));
            return result;
        }
    }

    /// Makes a native object; a native failure comes back as a NativeCoreException.
    template <typename T, typename... Arguments>
    T* NativeNew(const Arguments&... arguments)
    {
        T* result = nullptr;
        ThrowIfFailed(Detail::InvokeNew<T>(&result, arguments...));
        return result;
    }
}
