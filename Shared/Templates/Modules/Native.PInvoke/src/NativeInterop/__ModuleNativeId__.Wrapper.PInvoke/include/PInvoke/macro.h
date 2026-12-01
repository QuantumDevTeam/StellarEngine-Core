// {{ModuleId}}
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file include/PInvoke/macro.h
/// @brief Export macros and the version of the flat exports of {{ModuleNativeId}}.
#pragma once

#ifdef STELLAR_{{ModuleMacro}}_PINVOKE_EXPORTS
#define STELLAR_{{ModuleMacro}}_PINVOKE_API STELLAR_EXTERN_C STELLAR_DLL_EXPORT
#else
#define STELLAR_{{ModuleMacro}}_PINVOKE_API STELLAR_EXTERN_C STELLAR_DLL_IMPORT
#endif

/// @brief Major version of these exports.
#define STELLAR_{{ModuleMacro}}_PINVOKE_ABI_MAJOR 1u

/// @brief Minor version of these exports.
#define STELLAR_{{ModuleMacro}}_PINVOKE_ABI_MINOR 0u
