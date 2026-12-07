// StellarEngine
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file JobSystem/Abi/JobDesc.h
/// @brief What to run, and after what: the function of a job and its description.
///
/// A job is a function over a range of parts [0, count): one call gets a piece [begin, end) of at most `grain` parts.
/// A single job is a range of one part. A job may have a key; other jobs depend on keys.
#ifndef STELLAR_KERNEL_JOBSYSTEM_ABI_JOB_DESC_H
#define STELLAR_KERNEL_JOBSYSTEM_ABI_JOB_DESC_H

#include "Abi/Abi.h"

#include "JobSystem/Abi/JobResult.h"

/// @brief Runs the parts [begin, end) of a job. Returns STELLAR_RESULT_OK, or the error that fails the job.
///
/// Called on any thread of the system, or on a thread that waits for jobs. It must not throw: a C++ exception that
/// escapes is caught and fails the job with STELLAR_RESULT_NATIVE_EXCEPTION.
using StellarJobExecute = StellarResult(STELLAR_CALL*)(void* data, uint32_t begin, uint32_t end);

/// @brief What to run, and after what.
using StellarJobDesc = struct StellarJobDesc
{
    /// @brief sizeof(StellarJobDesc), for later versions of the structure.
    uint32_t size;

    /// @brief Higher runs first among ready jobs; equal ones run in the order they became ready.
    int32_t priority;

    /// @brief The key other jobs depend on; may be null. Two jobs that have not ended cannot share a key.
    StellarUid key;

    /// @brief Number of parts; 0 completes the job without a call.
    uint32_t count;

    /// @brief Parts per call; 0 means 1. A worker takes several calls at once (its batch).
    uint32_t grain;

    StellarJobExecute execute;

    /// @brief May be null.
    StellarJobFinished finished;

    /// @brief Given to execute and finished as it is.
    void* data;

    /// @brief Keys of the jobs to wait for; read during the call only.
    const StellarUid* dependencies;

    uint32_t dependencyCount;

    uint32_t reserved;
};

// checks
#ifdef __cplusplus
static_assert(sizeof(StellarJobDesc) == 72, "StellarJobDesc layout is part of the ABI");
#endif

#endif
