# MixBrain macOS Test Alpha (source + cloud build)

**This is a limited, untested alpha, not a feature-equivalent MixBrain v1.5.1 port.** The Windows version remains unchanged. No compiled Mac application is included. GitHub Actions compiles two separate Mac .app bundles, one for Apple Silicon and one for Intel; this is not a single universal binary.

## What is implemented
- Avalonia macOS window, Notepad text zoom, Notepad-to-Playlist matching (exact artist/title first; simpler substring fallback), missing-file results shown red.
- Read-only SQLite asset scan from manually selected database or common `~/Music/_Serato_/Library/master.sqlite` location.
- History transitions from `history_entry` where that schema is present, plus search and up to five direct next-track transitions.
- Uses a cross-platform SQLite driver, rather than Windows DLLs. Does not ship personal database or preferences.

## Known limitations / do not advertise as full MixBrain
- Does NOT read .mixbrain cache files, export Serato playlists, scan every Serato layout, fully resolve Serato portable IDs / external drives, implement the original fuzzy Best Match algorithm, two-step suggestions, themes, drag-to-Serato, splash screen, database merging, or the original complete UI.
- Path resolution intentionally marks non-absolute portable paths missing; beta testers can help determine their Mac location schema.
- History ordering/transition calculation is simplified, and has not been validated against actual macOS Serato data.
- Requires a Mac to test. No Apple Developer ID signing/notarization. Ad-hoc signing in CI is NOT notarization, so macOS may block launch. Testers should understand the origin of software before choosing to open it.

## Build without owning a Mac
1. Create a **private** GitHub repository and upload the contents of this folder, including `.github/workflows/build-macos.yml`.
2. Open GitHub **Actions → Build macOS test alpha → Run workflow**.
3. After success, download both artifacts: `MixBrain_Mac_AppleSilicon_TEST_ALPHA` and `MixBrain_Mac_Intel_TEST_ALPHA`.
4. Share the appropriate ZIP with each tester. They unzip it and move `MixBrain.app` into Applications. This is a ZIP-distributed app, not a DMG installer.
5. Ask testers to send a screenshot of any error and a description of where Serato keeps their database. Do not request their music collection or private library files.

## Data safety
The database is opened with SQLite read-only mode. No modifications to Serato databases are intended. Avoid sharing private music paths or history data publicly. This project is provided as source and is not tested on Mac hardware.

## Next development steps
Implement full Serato macOS path resolution and schema tests, port original ranking algorithm and .mixbrain serialization, verify with anonymized test fixtures, restore all UI and features, then add signing/notarization and optional DMG.
