# Reusable Cattle Box

A small Core Keeper mod that makes the Cattle Transport Box reusable. When you release a boxed animal, the empty box is returned to your inventory instead of being consumed. Built on the official Pugstorm `CoreKeeperModSDK`.

## What it does

The Cattle Transport Box is normally a single-use item: placing a caged animal destroys the box. With this mod installed, releasing a boxed animal returns the empty Cattle Transport Box to your inventory, so you can capture and release farm animals as many times as you like.

## Requirements

- Core Keeper (Steam, PC build)
- Pugstorm `CoreKeeperModSDK` toolchain to build (developer-side only)
- For multiplayer: install on both client and server.

## Build (developer)

```bash
source .envrc           # exports UNITY_BIN, SDK_PATH, MOD_INSTALL_PATH, MOD_NAME, …
../utils/build.sh      # Unity batchmode build; on Darwin auto-runs install-macos.sh
```

Unity Editor must be closed during the build. See `CLAUDE.md` for full details.

## Publishing

Publish a new version to mod.io:

1. Bump the topmost `## [x.y.z]` entry in `CHANGELOG.md`.
2. One-time only: open the Pugstorm Mod SDK window in Unity and log in via
   the "Log in" tab.
3. Close the Unity Editor, then run:

   ```bash
   source .envrc
   ../utils/upload.sh            # or: ../utils/upload.sh --dry-run
   ```

A newly created mod.io profile is hidden — open its profile page and set it
visible once you have reviewed it.

## License

Personal-use, non-commercial — Pugstorm Core Keeper EULA. Built against the
official `CoreKeeperModSDK`. Not affiliated with or endorsed by Pugstorm.
