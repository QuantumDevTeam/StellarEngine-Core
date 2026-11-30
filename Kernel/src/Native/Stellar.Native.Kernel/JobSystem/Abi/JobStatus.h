// StellarEngine
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file JobSystem/Abi/JobStatus.h
/// @brief Where a job is, as the C ABI tells it. Mirrors `Stellar.Kernel.JobSystem.JobStatus`.
///
/// Valid C, like every header of the ABI (Abi/Abi.h).
#ifndef STELLAR_KERNEL_JOBSYSTEM_ABI_JOB_STATUS_H
#define STELLAR_KERNEL_JOBSYSTEM_ABI_JOB_STATUS_H

enum
{
    /// @brief The status of the job is not known: the system was never given its key, or has forgotten it.
    STELLAR_JOB_STATUS_UNKNOWN = 0,

    /// @brief Waits for the jobs it depends on.
    STELLAR_JOB_STATUS_WAITING = 1,

    /// @brief In the ready queue, no part has started.
    STELLAR_JOB_STATUS_READY = 2,

    /// @brief At least one part has started.
    STELLAR_JOB_STATUS_RUNNING = 3,

    /// @brief Every part has run and returned STELLAR_RESULT_OK.
    STELLAR_JOB_STATUS_COMPLETED = 4,

    /// @brief A part returned an error or threw: `code` and `message` of StellarJobResult tell which.
    STELLAR_JOB_STATUS_FAILED = 5,

    /// @brief Never ran, or stopped before every part ran: `cancelReasons` and `cause` of StellarJobResult tell why.
    STELLAR_JOB_STATUS_CANCELLED = 6
};

#endif
