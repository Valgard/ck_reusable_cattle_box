# Changelog

All notable changes to this mod are documented in this file. The format is
loosely based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), without strict adherence — entries describe
what shipped per release, not every commit. The topmost `## [x.y.z]` entry is
the current published version.

## [1.2.0]

Works with Core Keeper 1.3. Nothing about how the mod behaves has changed:
releasing a boxed animal still hands the empty box back.

### Changed

- **Built and verified for Core Keeper 1.3.** This release is listed for 1.3
  only, as is Mod Settings Menu, which it requires.

## [1.1.1]

### Fixed

- **The box is now actually returned.** On most setups 1.1.0 did nothing at all:
  the code that hands the empty box back was never reached, and whether it ran at
  all came down to whether some other installed mod happened to unlock the same
  part of the game first. On its own the mod was inert. It now unlocks that path
  itself, so releasing a boxed animal returns the box no matter what else is
  installed — verified in singleplayer and on a dedicated server.

## [1.1.0]

### Added

- **In-game Enabled toggle.** Switch the mod on or off from **Options → Mod
  Settings** without uninstalling it. When off, releasing a boxed animal consumes
  the box again exactly like vanilla. Applies live — no restart.

### Changed

- New required dependencies: **Mod Settings Menu** and **CoreLib**, which host
  the in-game settings screen. mod.io pulls both in when you subscribe.

## [1.0.0]

- Initial release: the Cattle Transport Box is returned to your inventory when
  you release a boxed animal, making it effectively reusable.
