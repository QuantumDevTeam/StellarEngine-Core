// {{ModuleId}}
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file Module.cpp
/// @brief The native part of {{ModuleId}}: what the engine needs to load it, and the native core to build on.
#include "pch.h"
#include "include/Core/core_contracts.h"

namespace
{
    constexpr char kName[] = "{{ModuleNativeId}}";
    constexpr char kVersion[] = "{{ModuleVersion}}";

    StellarResult STELLAR_CALL Initialize()
    {
        // The native core is ready here: its registries, identifiers and modules
        // ReSharper disable once CppRedundantQualifier
        (void)Stellar::Native::Core::Identifier::Create();
        return STELLAR_RESULT_OK;
    }

    void STELLAR_CALL Shutdown()
    {
    }

    constexpr StellarModuleInfo kInfo = {
        .structSize = sizeof(StellarModuleInfo),
        .contract = {.major = STELLAR_MODULE_CONTRACT_MAJOR, .minor = STELLAR_MODULE_CONTRACT_MINOR},
        .name = {.data = kName, .size = sizeof(kName) - 1},
        .version = {.data = kVersion, .size = sizeof(kVersion) - 1},
        .initialize = Initialize,
        .shutdown = Shutdown,
    };
}

STELLAR_EXTERN_C STELLAR_DLL_EXPORT const StellarModuleInfo* STELLAR_CALL StellarModule_GetInfo()
{
    return &kInfo;
}
