// StellarEngine
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file Modules/Abi/ModuleInfo.h
/// @brief How a native module describes itself, and the signature of its entry.
#ifndef STELLAR_KERNEL_MODULES_ABI_MODULE_INFO_H
#define STELLAR_KERNEL_MODULES_ABI_MODULE_INFO_H

#include "Abi/Abi.h"
#include "Modules/Abi/ModuleContract.h"

/// @brief Description of a native module.
using StellarModuleInfo = struct StellarModuleInfo
{
    /// @brief Size of this structure as the module knows it. New fields only ever go to the end.
    uint32_t structSize;

    /// @brief Version of the module contract the module was built against.
    StellarContractVersion contract;

    /// @brief Name of the module, with static lifetime.
    StellarStringView name;

    /// @brief Version of the module, with static lifetime.
    StellarStringView version;

    /// @brief Called once after a successful load. May be null.
    StellarResult (STELLAR_CALL*initialize)(void);

    /// @brief Called once before the unload. May be null.
    void (STELLAR_CALL*shutdown)(void);
};

/// @brief Signature of StellarModule_GetInfo.
using StellarModuleEntry = const StellarModuleInfo*(STELLAR_CALL*)(void);

#endif
