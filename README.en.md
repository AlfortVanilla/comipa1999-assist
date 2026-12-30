# comipa1999-assist

[日本語](README.md)

A tool that makes the 1999 Windows release of **Comic Party** (こみっくパーティー, Leaf, 2 CDs, Japanese) playable on 64-bit Windows.
It extracts the data from your own CDs into a new folder. The CDs are not modified.

The `SETUP.EXE` on the CD is a 16-bit program and cannot run on 64-bit Windows, so this tool extracts the files without the installer.

## Features

- Recognizes the two discs (CP1 and CP2) and tells you when to swap them. One CD drive is enough
- Verifies all 49 extracted files with SHA-256
- Adjusts drive letters while the game runs so that the music plays even with two or more CD drives

No command line and no extra software is needed.

## Requirements

- Both CDs and a CD drive
- About 750 MB of free disk space

## Usage

1. Choose **Code** → **Download ZIP** on this page and extract the whole zip.
2. Double-click `かんたん準備.bat`. The screen is in Japanese.
3. Insert CP1 and press「はじめる」(Start).
4. Swap to CP2 when asked. Extraction continues automatically.
5. Press「ゲームを起動」(Launch), or use the desktop shortcut from then on.

Keep CP2 in the drive while playing. The music is played from its audio tracks.

## Test status

Tested on one PC with Windows 11 Pro (64-bit), using images of the CDs in a virtual drive: extraction, disc swap, startup and music.
**Not tested yet:** physical CDs, Windows 11 Home, Windows 10, other PCs, and playing through to the end.

Only the exact version of the CDs that was tested is supported. With any other version the tool stops.

## Not included

This repository does not contain the game's executable or data. You need legitimately obtained CDs.
This is an unofficial tool, not affiliated with Leaf or AQUAPLUS.

## License

MIT License. See [LICENSE](LICENSE). It covers only the tools and documents in this repository.
Part of the decompression code is a C# port of blast by Mark Adler. See [THIRD_PARTY.md](THIRD_PARTY.md).
