// StellarEngine
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file include/PInvoke/macro.h
/// @brief Export macros and the version of the flat exports of the native core.
#pragma once

#ifdef STELLAR_PINVOKE_EXPORTS
#define STELLAR_PINVOKE_API STELLAR_EXTERN_C STELLAR_DLL_EXPORT
#else
#define STELLAR_PINVOKE_API STELLAR_EXTERN_C STELLAR_DLL_IMPORT
#endif

/// @brief Major version of these exports.
#define STELLAR_PINVOKE_ABI_MAJOR 3u

/// @brief Minor version of these exports.
#define STELLAR_PINVOKE_ABI_MINOR 1u
