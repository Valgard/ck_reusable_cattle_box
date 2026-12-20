# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in
this repository.

## What this repo is

A Core Keeper mod that makes the Cattle Transport Box reusable: when you release a boxed
animal (via `PlaceObjectSlot.PlaceItem`), the empty box is returned to your inventory
instead of being consumed. A single in-game **Enabled** toggle (Options → Mod settings)
switches the behaviour on/off live. Built against Pugstorm's official
`CoreKeeperModSDK`, and depends on **Mod Settings Menu** and **CoreLib** (both required
— declared in the ModBuilderSettings `.asset`'s `dependencies:` block). Single-target,
personal-use, non-commercial (Pugstorm EULA).

## Build and deploy

```bash
source .envrc           # exports UNITY_BIN, SDK_PATH, MOD_INSTALL_PATH, MOD_NAME, …
../utils/build.sh      # Unity batchmode build; on Darwin auto-runs install-macos.sh
```

Unity Editor must be closed (it locks the project). The build takes ~90 s on a warm
machine. `utils/install-macos.sh` is the macOS-specific deploy step; opt out with
`SKIP_MACOS_INSTALL=1`.

`utils/link.sh` symlinks the repo's `unity/` mirror into `$SDK_PATH/Assets/`: one
**directory** symlink for `unity/ReusableCattleBox/`, plus three file symlinks for the
Assets-level files beside it (`ReusableCattleBox.asset`, `.asset.meta`, `.meta`).
`build.sh` invokes it idempotently on every run. Run `link.sh` standalone only when
iterating on the SDK side outside of `build.sh`.

There are no automated tests. Verification is manual: capture a farm animal with a
Cattle Transport Box, then release it — the empty box should be in your inventory.

Two log lines make that verifiable without watching the inventory, and they exist
because the alternative cost five weeks:

| Line in `Player.log` | Means |
|---|---|
| `[ReusableCattleBox] Init - enabled=…, burst bypass armed by this pass in N/M live world(s)` | Which ordering this run took — **not** a pass/fail. See below. |
| `[ReusableCattleBox] Refunded one CattleCage at (x, z).` | The refund actually ran. This is the only end-to-end proof; the `Init` line is not. **The count is not a refund count** — see below. |

**`0/6` is the healthy client reading**, measured on a 1.2.1.5 client and again on
1.3.0.2. `Init` runs while six leftover authoring-conversion worlds are still alive and
before `ECSManager` builds `ServerWorld`/`ClientWorld0` — it does that after every mod's
`Init` (`ECSManager: converting authoring data for the server world`, then `… adding
worlds to the update loop`) and arms them itself, by which point this mod's type is
registered. `N ≥ 1` means a world carrying the system already existed at `Init` — on a
1.2 dedicated server this pass was then the one doing the work, on 1.3.0.5 the game
re-arms that world itself afterwards; the count cannot tell which. Both are fine, and no
unhealthy state is observable at `Init` at all — which is why this line deliberately
does not warn. An earlier revision did warn on `M > 0 && N = 0`, on the untested
assumption that live worlds meant *gameplay* worlds; it fired on a perfectly working
client and would have told every subscriber the mod was dead.

**The refund line count is not a refund count.** A server logs exactly one per release —
that is the authoritative add. A client logs several, because NetCode re-predicts the
tick from the last confirmed snapshot and this mod's gate ("timer started *this* tick")
holds on every replay, so the count tracks latency rather than behaviour. Measured
2026-08-22: a host logged 2 per release, and a client attached to a dedicated server
also logged 2 while that server logged 1 — which incidentally rules out the tempting
"predicted plus server pass" reading, since that client carried no local `ServerWorld`
at all. One box is correct however many lines appear.

**Verify with every other mod that calls `DisableBurstForSystemAndJobs` on
`EquipmentUpdateSystem` switched off.** `BurstDisabler` registers a *type*, not a mod,
so such a mod carries this one along and a broken build is indistinguishable from a
working one. (A foreign mod using the *plain* variant on the same system does not — it
leaves the job Bursted. The safe habit is still to switch off everything that touches
the system, since finding out which variant a foreign mod uses is more work than
disabling it.) That is not hypothetical: it hid a fully inert 1.1.0 for five weeks,
because PlacementPlus (`3400322`) happened to be installed. The known sibling in the
same position is `auto-rail-bridges` (`6295455`), which un-Bursts this exact system for
the same reason. Switch them off via `disabledMods` in the mod.io `state.json` with the
game closed — fake-ID dev installs cannot be disabled that way, so uninstall those
instead.

## Publishing to mod.io

`../utils/upload.sh` publishes this mod. It runs the shared Editor class
`CoreKeeperModUtils.CLIPublishHelper.PublishVerified` via Unity batchmode.
The publish reads `MOD_REPO_ROOT` (set in `.envrc`) to locate `CHANGELOG.md`.

- `Editor/ReusableCattleBox.Editor.asmdef` references the mod.io plugin DLL
  via `overrideReferences: true` + `precompiledReferences: ["modio.UnityPlugin.dll"]`.
- The published version comes from the topmost `## [x.y.z]` entry of `CHANGELOG.md`.
- The profile logo is `unity/ReusableCattleBox/Editor/logo.png`.
- The real mod ID lives in `unity/ReusableCattleBox/Editor/ReusableCattleBox_modio.asset`.

## Required external setup

- **Unity Editor `6000.0.59f2`** (exact patch version — pinned in the SDK's
  `ProjectVersion.txt`). Add **Linux Build Support (Mono)** and, on macOS, **Windows
  Build Support (Mono)** modules via Unity Hub.
- **`Pugstorm/CoreKeeperModSDK`** cloned as a sibling at `$SDK_PATH`.
- **`jq`** and standard macOS userland for `utils/install-macos.sh`.

## Architecture

Three runtime classes in the `ReusableCattleBox` namespace:

- **`ReusableCattleBoxMod` (`IMod`)** — bootstrap. `Init` un-Bursts
  `EquipmentUpdateSystem` (see below — without it the patch is inert), then declares one
  Mod Settings Menu section with a single `enabled` toggle (default `true`) via
  `ModSettings.Section(this).Toggle(out …, "enabled", true).Build()` and binds the
  returned handle into `ModConfig`.
- **`ReturnBoxOnReleasePatch` (`[HarmonyPatch]`)** — a postfix on
  `PlaceObjectSlot.PlaceItem`. When `ModConfig.Instance.enabled` is true, on a
  *committed* cattle release it adds one `ObjectID.CattleCage` to the player's
  `InventoryChangeBuffer`; the vanilla consume is left untouched. With the toggle off it
  returns early, restoring vanilla single-use live.
- **`ModConfig`** — a thin singleton adapter holding the live `SettingHandle<bool>` from
  the Mod Settings Menu framework. `enabled` reads that handle, falling back to the
  hardcoded `true` default only in the brief pre-`Bind` window at load. The framework
  persists the value via CoreLib, so the mod's own code touches no file API (the
  RoslynCSharp sandbox blocks `System.IO`).

Patch target: **`PlaceObjectSlot.PlaceItem`** — called when the player releases a caged
animal into the world (the cattle travels as an `ObjectType.Creature` item; placing it
spawns the animal and consumes the item). The postfix gives the empty box back. Key
details: the first parameter is `in EquipmentUpdateAspect`, so the patch needs
`argumentVariations [Ref, Normal, Normal]`; the postfix fires on the host's predicted
**and** server passes, but both adds reconcile to one net item via the
server-authoritative inventory buffer; the refund is gated on `timeSincePlaced` being
(re)started this tick, which is only true once a placement actually commits (so the
various pre-commit early-returns in `PlaceItem` do not trigger spurious refunds).

### Why `Init` calls `DisableBurstForSystemAndJobs`

> Every line number in this section is the **client** decompile of `Pug.Other` from **CK 1.3.0.2-182b**. The server decompile numbers the same code differently (the `UpdateEquipment` call site is `:433198` there), and a game update shifts both. Each number is paired with a symbol name on purpose: when one stops matching, `command grep` the symbol rather than assuming the claim rotted.

`PlaceObjectSlot.PlaceItem` (declared `:321986`) is `private static` and has exactly one
call site, `:321982`, inside `PlaceObjectSlot.UpdateEquipment` (declared `:321960`) —
which itself has exactly one call site, `:437886`, inside the nested `UpdateJob` of
`EquipmentUpdateSystem` (job declared `:437757`, system `:437752`). Both carry
`[BurstCompile]`, so the job runs native code the Harmony patch was never woven into:
the postfix **binds** and never **fires**. `[HarmonyPatch]` reports nothing wrong, and
the loader log looks perfect.

The bypass is a **window**: `DisableBurstForSystemPatch` brackets
`WorldUnmanagedImpl.UpdateSystem` and flips
`BurstCompiler.Options.EnableBurstCompilation` off for the duration of that one system's
update. So the only question is whether the **patch target** executes inside that
window.

| The patch target executes … | Variant |
|---|---|
| during the `OnUpdate` call — `OnUpdate` itself, or anything it calls synchronously | plain `DisableBurstForSystem` |
| only later, out of a job `OnUpdate` scheduled | `DisableBurstForSystemAndJobs` |

`EquipmentUpdateSystem.OnUpdate` (declared `:438556`) only schedules its job: the
assignment `state.Dependency = __ScheduleViaJobChunkExtension_0(…)` is at `:438561`, and
that helper resolves to `.Schedule(ref job, query, dependency)` at `:438664` —
`Schedule`, not `.Run()`. The job body therefore executes after the window has closed
and Burst is back on. This mod patches into that body, so it is the second case.

For an unmanaged `ISystem` the plain variant adds no Harmony patch at all — it still
registers the type and flips the `SystemBaseRegistry` flag, which is exactly what
un-Bursts the `OnUpdate` shell, and that is enough when the target *is* that shell.
`AndJobs` adds one further thing: a postfix on `OnUpdate` calling
`state.Dependency.Complete()`, which drags the job's execution back inside the window.

**Do not shorten this to "does `OnUpdate` schedule a job?"** — that reads as the test
and is not one. `disable-durability`, `faster-talents` and `faster-pet-talents` are all
correct with the plain call, yet all three of their systems schedule exactly like this
one does — the `state.Dependency = …Schedule(…)` assignments sit at
`ChangeDurabilitySystem:435801`, `AddSkillValueSystem:190198` and
`PetHandlerSystem:144878` (whose `OnUpdate` does it five times over). What puts them in
the first case is that they patch `OnUpdate` itself. The `Schedule` line explains *why*
the second case fails; it does not identify it.

The `foreach (var world in World.All) BurstDisabler.AddWorld(world)` pass right after is
the dedicated-server half. `AddWorld` is what turns the registered *type* into the
`SystemHandle` the window's prefix actually tests, its sole caller is
`ECSManager.StartEcs`, and that snapshots the registry at that moment — but through 1.2
a dedicated server ran `IMod.Init()` *after* `StartEcs`, so there the snapshot was
empty. Skipping the pass yielded a mod that worked in singleplayer and silently did
nothing on a dedicated server, which `requiredOn: 3` makes a real case here.

That is measured, not inferred. On a dedicated server (2026-08-22, CK 1.2.1.5) the
`Init` line reported `armed by this pass in 1/12 live world(s)` — one world carried the
system and **this pass** is what registered its handle, because `StartEcs` had already
taken its snapshot before any mod's `Init`. Without the loop the refund never happened
there. The same build on the client reports `0/6`.

**On 1.3.0.5 that ordering is gone, and the same number no longer proves it.** A freshly
started 1.3.0.5 dedicated server (log of 2026-10-08, one start) read `armed by this pass
in 1/12 live world(s)` too, but with the new ordering: `Init` runs after the ServerWorld
exists and before the authoring-data conversion whose completion callback arms the
worlds, and since 1.3 that callback calls `BurstDisabler.ResetWorlds()` right before its
own `AddWorld` loop. So this pass still arms one world and is then wiped and redone by
the game. The counter only shows that a world carrying the system existed at `Init`, not
who armed it. The pass stays regardless: the SDK promises no ordering, and the mod is
still tagged for 1.2. Mechanism and citations: the parent repo's
`docs/ck/harmony-and-ecs.md`, "The dedicated-server trap".

Two constraints on that pass, both from `AddWorld`'s own body: it iterates
`SystemTypesToDisableBurstFor`, so it **must** come after the
`DisableBurstForSystemAndJobs` call or it walks an empty set; and it cannot move to
`EarlyInit`, because `DisableBurstForSystemInternal` (which both variants funnel into)
calls `TypeManager.IsSystemType` as its first statement and `TypeManager` is not
initialised that early, so it throws `NullReferenceException`.

A one-shot loop is enough, and that is not luck: `BurstDisabler.ResetWorlds()` — reached
from `UnloadWorldsInternal` — clears only the *handle* set, never the type registry, so
every later world load re-registers itself through `StartEcs`. The loop only has to
cover the first world, which is exactly the one `StartEcs` missed through 1.2.

**The loader's `BurstDisabler: Patched OnUpdate on … for job burst disabling` line is
not evidence.** It is emitted where the dependency postfix is applied, i.e. by the
`DisableBurstForSystemAndJobs` call itself, and says nothing about whether `AddWorld`
ever ran — yet `AddWorld` fills the set the window's prefix actually tests. The line
therefore appears verbatim on a dedicated server whose bypass is dead. Given that this
mod's entire failure history is "the log looked perfect", treat it as noise, not as a
check.

One benign log line worth recognising: with `auto-rail-bridges` installed alongside,
both mods register the same type and the loader warns `BurstDisabler: system
EquipmentUpdateSystem is already registered`. That is expected and harmless — the second
dependency postfix just calls `state.Dependency.Complete()` again, which is idempotent.

**Shared editor helpers** (`../utils/CLIBuildHelper.cs`, `CLIPublishHelper.cs`,
`LocalizationGenerator.cs`, namespace `CoreKeeperModUtils`) — symlinked into
`unity/ReusableCattleBox/Editor/` by `utils/link.sh`. They compile into the editor-only
`ReusableCattleBox.Editor` asmdef. Mod identity comes from `MOD_NAME` in `.envrc`.

## macOS / CrossOver — critical operational rules

See the parent `CLAUDE.md` (one level up), its `docs/macos-crossover-loader.md` and
`docs/ck/platforms.md` for the full picture. `docs/research/macos-crossover-wine-workaround.md`
is the 2026-05 investigation; several of its conclusions did not hold up, and a note at
its top says which. Key points:

- The fake-ID dev install (`FAKE_MOD_ID=9999993`) populates three locations via
  `install-macos.sh`. Do **not** open the in-game Mods menu while the fake-ID install is
  active.
- The `corekeeper-patch` must be re-applied after each game update.

## Conventions

- Commit messages: Conventional Commits (`type(scope): subject`), imperative mood, lower-case.
- Documentation files are English; chat answers are German.
- Prefer `git commit --amend` and `git reset --soft` over fix-up commits while iterating
  on a personal branch.
- Prefer `git rebase` over `git merge` for branch integration.
- macOS-specific: GNU `sed`/`find`/`xargs` are on PATH (Homebrew). `pgrep -P` and `pgrep
  -x` are unreliable under proctools — prefer `pgrep -f`.

## When picking up work later

1. `source .envrc` — confirm UNITY_BIN, SDK_PATH, MOD_INSTALL_PATH still resolve.
2. Check `git log --oneline | head -5` and `git status`.
3. If the in-game Mods screen has been opened since the last build, re-run
   `../utils/build.sh` — even when the fake-ID files are still there, because the visit
   removes `9999993` from `subscribedMods` in `state.json`.
