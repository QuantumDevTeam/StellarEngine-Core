// {{ModuleId}}
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file include/{{ModuleIdentifier}}/macro.h
/// @brief Export macros of {{ModuleNativeId}}.
#pragma once

/// @brief Marks a symbol as part of the C++ surface of {{ModuleNativeId}}.
#ifdef STELLAR_{{ModuleMacro}}_EXPORTS
#define STELLAR_{{ModuleMacro}}_API STELLAR_DLL_EXPORT
#else
#define STELLAR_{{ModuleMacro}}_API STELLAR_DLL_IMPORT
#endif
