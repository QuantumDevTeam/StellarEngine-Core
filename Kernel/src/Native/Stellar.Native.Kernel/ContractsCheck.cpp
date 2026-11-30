// StellarEngine
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file ContractsCheck.cpp
/// @brief Compiles every contract header of the kernel.
///
/// The kernel is header-only, so without this file a broken contract is noticed only by the modules that use it.
/// The checks of a type (must_be_abstract, static_assert of a layout) stand next to the type in its own header; this
/// file only makes the build of the kernel compile them all. A new umbrella header of the kernel goes here.
#include "pch.h"
// ReSharper disable CppUnusedIncludeDirective

#include "include/Kernel/math.h"

#include "include/Kernel/platform.h"
#include "include/Kernel/platform_contracts.h"

#include "include/Kernel/graphic.h"
#include "include/Kernel/graphic_contracts.h"

#include "include/Kernel/video.h"
#include "include/Kernel/video_contracts.h"

#include "include/Kernel/jobs.h"
#include "include/Kernel/jobs_contracts.h"

#include "include/Kernel/memory.h"

#include "Resources/ResourceContainer.h"
