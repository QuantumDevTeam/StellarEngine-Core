// {{ModuleId}}
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file include/{{ModuleIdentifier}}/{{ModuleSymbol}}_interop.h
/// @brief Umbrella for the wrappers: the classes managed code reaches.
///
/// Everything here is C++20 and pulls in no threading header, so a C++/CLI translation unit (/clr) may include it.
/// Include it after Kernel/kernel.h and {{ModuleIdentifier}}/{{ModuleSymbol}}.h.
///
/// A header of the project is included by its name from the project folder, and Windows does not tell case apart:
/// no header there may be named like an umbrella of this folder ({{ModuleIdentifier}}.h would be {{ModuleSymbol}}.h), or this file
/// would include the umbrella instead.
#pragma once
// ReSharper disable CppUnusedIncludeDirective

#include "Counter.h"
