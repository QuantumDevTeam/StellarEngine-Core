// StellarEngine
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file JobSystem/Abi/JobResult.h
/// @brief What a job ended with, and the callback that tells its owner.
#ifndef STELLAR_KERNEL_JOBSYSTEM_ABI_JOB_RESULT_H
#define STELLAR_KERNEL_JOBSYSTEM_ABI_JOB_RESULT_H

#include "Abi/Abi.h"

/// @brief What a job ended with; the state of a live job in stellar_jobsystem_status.
using StellarJobResult = struct StellarJobResult
{
    /// @brief The key of the job; a null key for a job without one.
    StellarUid key;

    /// @brief STELLAR_JOB_STATUS_* (JobSystem/Abi/JobStatus.h).
    int32_t status;

    /// @brief STELLAR_JOB_CANCEL_REASON_* flags of a cancelled job (JobSystem/Abi/JobCancelReasons.h); 0 otherwise.
    uint32_t cancelReasons;

    /// @brief The job whose failure or cancellation started it all, or the unknown key; null when there is none.
    StellarUid cause;

    /// @brief The error of a failed job; STELLAR_RESULT_OK otherwise.
    StellarResult code;

    uint32_t reserved;

    /// @brief What a failed native job told; valid only while the callback runs, empty in stellar_jobsystem_status.
    StellarStringView message;
};

/// @brief Tells the owner of a job that it ended, once, whatever the status. Called outside every lock of the system,
/// on the thread that ended the job: a worker, a waiter, or the caller of submit, clear, reset or destroy.
using StellarJobFinished = void(STELLAR_CALL*)(void* data, const StellarJobResult* result);

// checks
#ifdef __cplusplus
static_assert(sizeof(StellarJobResult) == 64, "StellarJobResult layout is part of the ABI");
#endif

#endif
