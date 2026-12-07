// StellarEngine
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file include/PInvoke/exports.h
/// @brief The flat exports of the native core, for P/Invoke: one header per area.
///
/// This library only translates: every function calls a class of Stellar.Native.Core. Its one client is
/// Stellar.Native.Core.Wrapper.Managed, which turns these functions back into classes.
///
/// Conventions: those of every flat export (Interop/Exports.h of the core), and:
/// - pointer parameters are Ptr: pointer-sized and trivially copyable, so for the x64 calling convention they are
///   plain pointers;
/// - every function that reaches a registry takes the context it works in first (StellarCoreContext, one per
///   engine). Null is the default context of the process. A context is created and destroyed by the caller.
#pragma once
// ReSharper disable CppUnusedIncludeDirective

#include "include/PInvoke/macro.h"

#include "include/PInvoke/Library.h"
#include "include/PInvoke/Contexts.h"
#include "include/PInvoke/Identifiers.h"
#include "include/PInvoke/Memory.h"
#include "include/PInvoke/Modules.h"
