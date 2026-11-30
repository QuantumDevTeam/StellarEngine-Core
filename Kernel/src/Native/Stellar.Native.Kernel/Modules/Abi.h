// StellarEngine
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file Modules/Abi.h
/// @brief Aggregate include for the contract of a native module: how it declares itself to the engine.
///
/// A native module is a shared library that exports one function, StellarModule_GetInfo. The loader calls it,
/// checks the contract version the module was built against and only then runs its code.
///
///     Abi/ModuleContract.h   the version of the contract, the name of the entry
///     Abi/ModuleInfo.h       what the entry returns
#ifndef STELLAR_KERNEL_MODULES_ABI_H
#define STELLAR_KERNEL_MODULES_ABI_H
// ReSharper disable CppUnusedIncludeDirective

#include "Abi/ModuleContract.h"
#include "Abi/ModuleInfo.h"

#endif
