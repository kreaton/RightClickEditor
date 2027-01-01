# Right Click Editor

[![Release](https://img.shields.io/github/v/release/kreaton/RightClickEditor)](https://github.com/kreaton/RightClickEditor/releases/latest)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](LICENSE)
![Windows](https://img.shields.io/badge/platform-Windows-lightgrey)
![.NET 10](https://img.shields.io/badge/.NET-10-lightgrey)
![WPF](https://img.shields.io/badge/UI-WPF-lightgrey)
[![GitHub stars](https://img.shields.io/github/stars/kreaton/RightClickEditor?style=flat&logo=github&color=yellow)](https://github.com/kreaton/RightClickEditor/stargazers)

⭐ If Right Click Editor earns a place on your machine, [star it on GitHub](https://github.com/kreaton/RightClickEditor). It's free, made by one developer, and stars are how other people find it. I'd also be grateful if you <a href="https://www.buymeacoffee.com/phejndorf"><img src="https://img.shields.io/badge/buy%20me%20a%20coffee-FFDD00?style=flat&logo=buymeacoffee&logoColor=black" alt="buy me a coffee ☕" align="top"></a> to show your appreciation.

⬇️ **[Download the installer](https://github.com/kreaton/RightClickEditor/releases/latest/download/RightClickEditor-win-Setup.exe)** · [How to install](#install)

![The Right Click Editor window with programs that are in the right-click menu](images/screenshot.png)

**Adds and removes “Edit with …” in the menu you get when you right-click a file, and hides the lines of Windows apps such as Paint and Photos.**

## Install

**[Download the installer](https://github.com/kreaton/RightClickEditor/releases/latest/download/RightClickEditor-win-Setup.exe)** and run it. If your PC doesn't have the .NET 10 Desktop Runtime yet, the installer adds it.

The installer isn't code-signed and not many people have downloaded it yet, so expect warnings along the way.

The [illustrated install guide](https://kreaton.github.io/WindowsApps/#install) shows each step, and also covers [other blockers](https://kreaton.github.io/WindowsApps/#blocked) such as Smart App Control, antivirus and work PCs.

**You only need to install it once: the app updates itself.** It checks for a newer version each time it starts, downloads it in the background and installs it when you close the app.

## Use

1. Click **Add program…** and pick a program from the list, or use **Browse…** for one that isn't in the Start menu.
2. Right-click a file and choose **Edit with …**. On Windows 11 it is under **Show more options**, or press Shift while you right-click.

- **Only for certain files:** type the file types under a program, such as `md, txt`. Leave the field empty for all files.
- **Remove** takes the line out of the menu. The program itself stays installed.
- **Lines that programs added themselves**, such as “Edit with VS Code”, are shown too if they are yours and not the whole PC's. You are asked before one of those is removed.
- **If a program is gone**, its line says so, and you can remove it.

### Lines from Windows apps

Apps such as Paint, Photos, Clipchamp and Copilot build their lines into Windows, for example “Edit with Paint”. They are listed under **From Windows apps**. Untick one to hide its lines, and tick it to get them back.

- It applies to all of the app's file types at once. The app stays installed, and stays under **Open with**.
- The change shows when Explorer has restarted. **Restart Explorer…** does that; it closes your open folder windows.
- The choice is kept in Windows' list of blocked shell extensions for your user, `HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Shell Extensions\Blocked`.

### Kreaton Text

[Kreaton Text](https://github.com/kreaton/KreatonText) can switch its own line on and off. Both apps use the same line, so you never get two.

### Good to know

Changes to “Edit with” lines work at once. Nothing here needs administrator rights. The “Edit with” lines are kept under `HKEY_CURRENT_USER\Software\Classes`, in `*\shell` for all files and in `SystemFileAssociations\.<type>\shell` for one file type. When you uninstall the app, the lines stay and go on working, and hidden ones stay hidden, so change that first if you want to.

## Credits

Made by Per Hejndorf, with Claude (Anthropic).

- [Velopack](https://velopack.io), for installs and updates

© 2027 Per Hejndorf

---

## For developers

The app is built with WPF on .NET 10.

| Project | What it is |
|---|---|
| `src/RightClickEditor` | The window, the menu lines in the registry, and updates |
| `src/RightClickEditor.Tests` | xUnit tests; they use a registry key of their own |
| `tools/make_icon.py` | Draws the icon |

### Build and run

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```powershell
dotnet run --project src/RightClickEditor
```

To try the app without touching the real menus, add `-- --classes Software\RightClickEditorTest`. It then uses that key under `HKEY_CURRENT_USER`.

### Test

```powershell
dotnet test src/RightClickEditor.Tests
```

### Releases

Every push to `main` runs the tests and, if they pass, builds and publishes the next version as a GitHub release (`.github/workflows/release.yml`, which runs `src/RightClickEditor/BuildRelease.ps1` with [Velopack](https://velopack.io)). To push without releasing, add `[skip ci]` to the commit message. To build an installer locally without publishing, run `src\RightClickEditor\BuildRelease.ps1 -LocalOnly`. It needs the vpk tool at the same version as the Velopack package:

```powershell
dotnet tool install -g vpk --version 1.3.39-g8d2844f
```

The repository must stay public, because the update check reads its releases without logging in.

### Versioning

Major.Minor is set by hand in [`Directory.Build.props`](Directory.Build.props). `BuildRelease.ps1` continues the patch number from the latest GitHub release with that Major.Minor; local builds are x.y.0. The .NET SDK adds the git commit, and `Directory.Build.props` stamps the build time.

## Changelog

See [CHANGELOG.md](https://github.com/kreaton/RightClickEditor/blob/changelog/CHANGELOG.md) for what changed in each release. It is rebuilt from the commit history after every release (`.github/workflows/changelog.yml`).

## License & Authorship

This project is distributed under the terms of the [MIT License](LICENSE).

**AI authorship note:** Most of the source code in this repository was generated with AI coding agents (Claude Code), under my direction and review. Purely AI-generated material may not be eligible for copyright protection in some jurisdictions. To the extent any part of this project is protected by copyright, it is licensed under the MIT License, and the license's warranty and liability disclaimers apply to the project as a whole.

<!-- notices:start -->
### Independent development

Right Click Editor is an independent, personal project developed by Per Hejndorf. It is not affiliated with, endorsed by or sponsored by Microsoft or any other rights holder. Product names and logos are trademarks of their respective owners and are used only to identify the services and tools the project works with.

### Third-party notices and asset provenance

[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) lists every third-party library the project uses, with version, licence, source and whether it was modified. It also records where the icon and images came from and how they are licensed.
<!-- notices:end -->
