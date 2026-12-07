<!--
    The README of StellarEngine-Mono, the mirror: scripts/mirror.ps1 puts it at the root of every snapshot in place of
    the README of the core (links rewritten for the root by scripts/readme.ps1), with the table of the components in
    place of the "orchestra" comment below. It is not a page of the docs site: Docs/Engine/index.md is the home page.
-->
# StellarEngine

Licensed under PolyForm Noncommercial 1.0.0. See [LICENSE.md](../../LICENSE.md).

<img alt="StellarEngine" height="256" src="../../Shared/Branding/stellar_1x1.svg" width="256"/>

A hypermodular game engine: a minimal contractual kernel, a core over it, and modules that each do one thing and can be
taken out, replaced or reused in another product. See [the architecture](Architecture.md) and
[the design philosophy](DesignPhilosophy.md).

This repository is the mirror of the engine: every release of the orchestra, the core at the root and each module in
its folder, at the commits that make it. It is never worked in: every component lives in a repository of its own, and
each commit here is a snapshot of them. Issues and pull requests go to the repository of the component.

## What it is made of

<!-- orchestra -->

`.orchestra` at the root says the same for the installer: the version of the orchestra and the commit of each
component.

## Installing

You need Git, the .NET 9 SDK (9.0.300 or later) and Visual Studio with the C++ workload. The installer checks all of
it, then installs the latest release: the core and every module at the commits of `.orchestra`, built on the machine.

```powershell
irm https://quantumdevteam.github.io/StellarEngine-Core/install.ps1 | iex
```

See [Installing](Install.md) for the options and [Setting up the machine](PostInstallSetup.md)
for what comes after.

## Documentation

The engine:

- [Installing](Install.md) and [the layout of an installation](Repository.md)
- [Architecture](Architecture.md) and [design philosophy](DesignPhilosophy.md)
- [Modules: how they are found, built, referenced and checked](Modules.md)
- [Marks](Marks.md), [writing the documentation](Documentation.md), [questions](FAQ.md)
- [Git policy](GitPolicy.md), [versioning](Versioning.md), [contributing](../../CONTRIBUTING.md)

The core: [its README](https://github.com/QuantumDevTeam/StellarEngine-Core#readme) and [its documentation](../index.md).
Each module has its own README and `Docs/` in its folder under `modules/`.
