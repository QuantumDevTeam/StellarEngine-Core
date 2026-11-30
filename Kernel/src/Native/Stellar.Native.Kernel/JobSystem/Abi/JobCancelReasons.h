// StellarEngine
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file JobSystem/Abi/JobCancelReasons.h
/// @brief Why a job was cancelled: flags, a job may have several. Mirrors `Stellar.Kernel.JobSystem.JobCancelReasons`.
///
/// A job cancelled because of another one takes over its reasons, so the end of a chain still tells what happened at
/// its start: C depends on B, B on A, A failed → B is DEPENDENCY_FAILED, C is DEPENDENCY_CANCELLED | DEPENDENCY_FAILED,
/// and both have A as the cause.
#ifndef STELLAR_KERNEL_JOBSYSTEM_ABI_JOB_CANCEL_REASONS_H
#define STELLAR_KERNEL_JOBSYSTEM_ABI_JOB_CANCEL_REASONS_H

enum
{
    /// @brief Not cancelled.
    STELLAR_JOB_CANCEL_REASON_NONE = 0,

    /// @brief A job it depends on failed.
    STELLAR_JOB_CANCEL_REASON_DEPENDENCY_FAILED = 1u << 0,

    /// @brief A job it depends on was cancelled.
    STELLAR_JOB_CANCEL_REASON_DEPENDENCY_CANCELLED = 1u << 1,

    /// @brief It depends on a key the system does not know: never given, or forgotten. The cause is that key.
    STELLAR_JOB_CANCEL_REASON_UNKNOWN_DEPENDENCY = 1u << 2,

    /// @brief The system was reset or destroyed before the job ran.
    STELLAR_JOB_CANCEL_REASON_RESET = 1u << 3,

    /// @brief It was taken out of the ready queue to be run by someone else (stellar_jobsystem_take).
    STELLAR_JOB_CANCEL_REASON_TAKEN = 1u << 4,

    /// @brief The ready queue was cleared before the job ran.
    STELLAR_JOB_CANCEL_REASON_CLEARED = 1u << 5
};

#endif
