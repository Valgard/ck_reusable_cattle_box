# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## What this repo is

A Core Keeper mod that makes the Cattle Transport Box reusable: when you release a boxed animal (via `PlaceObjectSlot.PlaceItem`), the empty box is returned to your inventory instead of being consumed. A single in-game **Enabled** toggle (Options → Mod Settings) switches the behaviour on/off live. Built against Pugstorm's official `CoreKeeperModSDK`, and depends on **Mod Settings Menu** and **CoreLib** (both required — declared in the ModBuilderSettings `.asset`'s `dependencies:` block). Single-target, personal-use, non-commercial (Pugstorm EULA).

## Build and deploy

```bash
source .envrc           # exports UNITY_BIN, SDK_PATH, MOD_INSTALL_PATH, MOD_NAME, …
../utils/build.sh      # Unity batchmode build; on Darwin auto-runs install-macos.sh
```

Unity Editor must be closed (it locks the project). The build takes ~90 s on a warm machine. `utils/install-macos.sh` is the macOS-specific deploy step; opt out with `SKIP_MACOS_INSTALL=1`.

`utils/link.sh` symlinks the repo's `unity/` mirror into `$SDK_PATH/Assets/`: one **directory** symlink for `unity/ReusableCattleBox/`, plus three file symlinks for the Assets-level files beside it (`ReusableCattleBox.asset`, `.asset.meta`, `.meta`). `build.sh` invokes it idempotently on every run. Run `link.sh` standalone only when iterating on the SDK side outside of `build.sh`.

There are no automated tests. Verification is manual: capture a farm animal with a Cattle Transport Box, then release it — the empty box should be in your inventory.

## Publishing to mod.io

`../utils/upload.sh` publishes this mod. It runs the shared Editor class
`CoreKeeperModUtils.CLIPublishHelper.Publish` via Unity batchmode.
The publish reads `MOD_REPO_ROOT` (set in `.envrc`) to locate `CHANGELOG.md`.

- `Editor/ReusableCattleBox.Editor.asmdef` references the mod.io plugin DLL
  via `overrideReferences: true` + `precompiledReferences: ["modio.UnityPlugin.dll"]`.
- The published version comes from the topmost `## [x.y.z]` entry of `CHANGELOG.md`.
- The profile logo is `unity/ReusableCattleBox/Editor/logo.png`.
- The real mod ID lives in `unity/ReusableCattleBox/Editor/ReusableCattleBox_modio.asset`.

## Required external setup

- **Unity Editor `6000.0.59f2`** (exact patch version — pinned in the SDK's `ProjectVersion.txt`). Add **Linux Build Support (Mono)** and, on macOS, **Windows Build Support (Mono)** modules via Unity Hub.
- **`Pugstorm/CoreKeeperModSDK`** cloned as a sibling at `$SDK_PATH`.
- **`jq`** and standard macOS userland for `utils/install-macos.sh`.

## Architecture

Three runtime classes in the `ReusableCattleBox` namespace:

- **`ReusableCattleBoxMod` (`IMod`)** — bootstrap. `Init` declares one Mod Settings Menu section with a single `enabled` toggle (default `true`) via `ModSettings.Section(this).Toggle(out …, "enabled", true).Build()`, then binds the returned handle into `ModConfig`. No `BurstDisabler` is needed: the patch target `PlaceObjectSlot.PlaceItem` is a managed method, so the postfix binds directly.
- **`ReturnBoxOnReleasePatch` (`[HarmonyPatch]`)** — a postfix on `PlaceObjectSlot.PlaceItem`. When `ModConfig.Instance.enabled` is true, on a *committed* cattle release it adds one `ObjectID.CattleCage` to the player's `InventoryChangeBuffer`; the vanilla consume is left untouched. With the toggle off it returns early, restoring vanilla single-use live.
- **`ModConfig`** — a thin singleton adapter holding the live `SettingHandle<bool>` from the Mod Settings Menu framework. `enabled` reads that handle, falling back to the hardcoded `true` default only in the brief pre-`Bind` window at load. The framework persists the value via CoreLib, so the mod's own code touches no file API (the RoslynCSharp sandbox blocks `System.IO`).

Patch target: **`PlaceObjectSlot.PlaceItem`** — called when the player releases a caged animal into the world (the cattle travels as an `ObjectType.Creature` item; placing it spawns the animal and consumes the item). The postfix gives the empty box back. Key details: the first parameter is `in EquipmentUpdateAspect`, so the patch needs `argumentVariations [Ref, Normal, Normal]`; the postfix fires on the host's predicted **and** server passes, but both adds reconcile to one net item via the server-authoritative inventory buffer; the refund is gated on `timeSincePlaced` being (re)started this tick, which is only true once a placement actually commits (so the various pre-commit early-returns in `PlaceItem` do not trigger spurious refunds).

**Shared editor helpers** (`../utils/CLIBuildHelper.cs`, `CLIPublishHelper.cs`, `LocalizationGenerator.cs`, namespace `CoreKeeperModUtils`) — symlinked into `unity/ReusableCattleBox/Editor/` by `utils/link.sh`. They compile into the editor-only `ReusableCattleBox.Editor` asmdef. Mod identity comes from `MOD_NAME` in `.envrc`.

## macOS / CrossOver — critical operational rules

See the parent `CLAUDE.md` (one level up) and `docs/research/macos-crossover-wine-workaround.md` for the full picture. Key points:

- The fake-ID dev install (`FAKE_MOD_ID=9999993`) populates three locations via `install-macos.sh`. Do **not** open the in-game Mods menu while the fake-ID install is active.
- The `corekeeper-patch` must be re-applied after each game update.

## Conventions

- Commit messages: Conventional Commits (`type(scope): subject`), imperative mood, lower-case.
- Documentation files are English; chat answers are German.
- Prefer `git commit --amend` and `git reset --soft` over fix-up commits while iterating on a personal branch.
- Prefer `git rebase` over `git merge` for branch integration.
- macOS-specific: GNU `sed`/`find`/`xargs` are on PATH (Homebrew). `pgrep -P` and `pgrep -x` are unreliable under proctools — prefer `pgrep -f`.

## When picking up work later

1. `source .envrc` — confirm UNITY_BIN, SDK_PATH, MOD_INSTALL_PATH still resolve.
2. Check `git log --oneline | head -5` and `git status`.
3. If the fake-ID install is missing (e.g. after opening Mods menu), re-run `../utils/build.sh`.
