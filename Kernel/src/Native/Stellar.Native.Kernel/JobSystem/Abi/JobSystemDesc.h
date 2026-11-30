// StellarEngine
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file JobSystem/Abi/JobSystemDesc.h
/// @brief A job system as the C ABI sees it: how one is made, and the opaque object.
///
/// Every system is an object: an engine has its own, and nothing is global.
#ifndef STELLAR_KERNEL_JOBSYSTEM_ABI_JOB_SYSTEM_DESC_H
#define STELLAR_KERNEL_JOBSYSTEM_ABI_JOB_SYSTEM_DESC_H

#include "Abi/Abi.h"

/// @brief How a system is made.
using StellarJobSystemDesc = struct StellarJobSystemDesc
{
    /// @brief sizeof(StellarJobSystemDesc).
    uint32_t size;

    /// @brief Calls a worker takes from the queue at once; 0 means the default (8).
    uint32_t batch;

    /// @brief Ended jobs with a key remembered for those that depend on them later; 0 means the default (4096).
    /// The oldest is forgotten first: a job depending on it gets STELLAR_JOB_CANCEL_REASON_UNKNOWN_DEPENDENCY.
    uint32_t history;

    uint32_t reserved;
};

/// @brief A job system: worker threads, a ready queue, a planner. Opaque.
using StellarJobSystem = struct StellarJobSystem;

// checks
#ifdef __cplusplus
static_assert(sizeof(StellarJobSystemDesc) == 16, "StellarJobSystemDesc layout is part of the ABI");
#endif

#endif
