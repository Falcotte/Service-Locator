# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Development Workflow

This is a Unity project. There are no build scripts or CLI commands. Building, running, and testing all happen inside the Unity Editor. Open `Service Locator.sln` in your IDE for code editing with full IntelliSense support.

Work happens on the `development` branch. `main` is the release branch.

To run the editor inspection tool: **Angry Koala → Services → Service Inspector** (Play Mode only).

Tests live in `Assets/Services/Tests/Editor` (Edit Mode) and `Assets/Services/Tests/Runtime` (Play Mode).

## Distribution

The module is a UPM package. Its root is `Assets/Services`, which holds `package.json`. Consumers install it from git with `?path=/Assets/Services#<tag>`.

## Architecture

The module lives entirely under `Assets/Services/` and implements a static service registry for Unity. Its namespace is `AngryKoala.Services`.

### Assemblies

- `AngryKoala.Services`: runtime code in `Scripts/`.
- `AngryKoala.Services.Editor`: `Scripts/Editor/`, Editor only.
- `AngryKoala.Services.Tests.Editor`: `Tests/Editor/`, Edit Mode tests.
- `AngryKoala.Services.Tests.Runtime`: `Tests/Runtime/`, Play Mode tests.

`AssemblyInfo.cs` grants internal access to the Editor and test assemblies. `ServiceLocator.ResetStatics` and `ServiceLocator.VerboseEditorPrefKey` are internal for that reason.

### Core Abstractions

**`IService`**: The base contract every service implements. Declares `Register()` and `Deregister()`, which the service calls on itself.

**`ServiceLocator`** (static class): The central registry. Stores one service per type in a `Dictionary<Type, IService>`, keyed by the type parameter used at registration. `Register<T>(T)` and `Deregister<T>(T)` require `where T : class, IService`. `Get<T>()` returns null and logs an error when the service is missing. `TryGet<T>` returns false without logging. `WhenRegistered<T>` calls back at once or once when the service registers. Fires `OnServiceRegistered` and `OnServiceDeregistered` (`Action<Type, IService>`) on every change. Routine logs appear only when `Verbose` is on.

**`BaseService<T>`** (abstract MonoBehaviour): The recommended base for concrete services. Registers in `Awake` when `_autoRegister` is true (the default) and deregisters in `OnDestroy`. Both are `protected virtual`, so an override must call `base`.

### Editor Tool

**`ServiceInspectorEditorWindow`** (`Scripts/Editor/`): An EditorWindow that lists registered services in Play Mode. It reads services through `ServiceLocator.GetRegisteredServices` and subscribes to the registration events. A 50 ms auto-refresh is on by default. A toolbar toggle sets `ServiceLocator.Verbose` and saves it to EditorPrefs.

### Registration Flow

1. A service MonoBehaviour inherits `BaseService<IMyService>`.
2. On `Awake`, `BaseService<T>` calls `Register()`, which calls `ServiceLocator.Register<IMyService>(this)`.
3. Consumers call `ServiceLocator.Get<IMyService>()` or `TryGet`, usually once in `Start`.
4. On `OnDestroy`, the service calls `Deregister()` to remove itself.

A duplicate live registration is refused with a warning, and the first service stays. A destroyed service is treated as missing and can be replaced. The statics reset at the start of every Play session, so the locator does not carry services across Play sessions.
