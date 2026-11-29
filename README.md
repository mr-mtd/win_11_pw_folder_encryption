<p align="center"><img src="src/FolderVault/Assets/icon.png" width="96" alt="FolderVault icon"></p>

<h1 align="center">FolderVault</h1>

<p align="center"><b>Lock any folder on Windows 11 with a password.</b><br>
Right-click a folder, pick <b>Encrypt with FolderVault</b>, and it becomes a single encrypted <code>.fvault</code> file.<br>
Double-click that file and type the password to get the folder back.</p>

<p align="center">
  <a href="https://github.com/mr-mtd/win_11_pw_folder_encryption/actions/workflows/build.yml"><img alt="Build" src="https://github.com/mr-mtd/win_11_pw_folder_encryption/actions/workflows/build.yml/badge.svg?branch=main"></a>
  <a href="https://github.com/mr-mtd/win_11_pw_folder_encryption/releases/latest"><img alt="Latest release" src="https://img.shields.io/github/v/release/mr-mtd/win_11_pw_folder_encryption?include_prereleases&sort=semver&label=release"></a>
  <a href="https://github.com/mr-mtd/win_11_pw_folder_encryption/releases"><img alt="Downloads" src="https://img.shields.io/github/downloads/mr-mtd/win_11_pw_folder_encryption/total?label=downloads"></a>
  <a href="LICENSE"><img alt="License: MIT" src="https://img.shields.io/badge/license-MIT-green.svg"></a>
  <br>
  <img alt="Platform: Windows 10 | 11" src="https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-0078D6?logo=windows&logoColor=white">
  <img alt="Architecture: x64" src="https://img.shields.io/badge/arch-x64-blue">
  <img alt=".NET 10" src="https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet&logoColor=white">
  <img alt="Language: C#" src="https://img.shields.io/badge/language-C%23-239120?logo=csharp&logoColor=white">
  <img alt="UI: Windows Forms" src="https://img.shields.io/badge/UI-Windows%20Forms-5C2D91">
  <img alt="Encryption: AES-256-GCM" src="https://img.shields.io/badge/encryption-AES--256--GCM-critical">
  <img alt="KDF: PBKDF2-SHA256" src="https://img.shields.io/badge/KDF-PBKDF2--SHA256%20600k-orange">
  <img alt="Installer: Inno Setup" src="https://img.shields.io/badge/installer-Inno%20Setup%206-264B99">
  <img alt="No admin required" src="https://img.shields.io/badge/admin%20rights-not%20required-brightgreen">
  <a href="https://github.com/mr-mtd/win_11_pw_folder_encryption/commits/main"><img alt="Last commit" src="https://img.shields.io/github/last-commit/mr-mtd/win_11_pw_folder_encryption"></a>
  <a href="https://github.com/mr-mtd/win_11_pw_folder_encryption/issues"><img alt="Open issues" src="https://img.shields.io/github/issues/mr-mtd/win_11_pw_folder_encryption"></a>
</p>

---

## Contents

- [Features](#features)
- [Requirements](#requirements)
- [Install](#install)
- [Using FolderVault](#using-foldervault)
- [Command line](#command-line)
- [How it works](#how-it-works)
- [Limitations](#limitations-worth-knowing)
- [Uninstall](#uninstall)
- [Building from source](#building-from-source)
- [Continuous integration and releases](#continuous-integration-and-releases)
- [Project layout](#project-layout)
- [Troubleshooting](#troubleshooting)
- [Roadmap](#roadmap)
- [License](#license)

## Features

- 🔒 **Password-protect any folder** into one `.fvault` file, from Explorer's right-click menu, by drag-and-drop, or from the app window.
- 🛡️ **Strong, modern crypto**: AES-256-GCM authenticated encryption with a PBKDF2-HMAC-SHA256 key (600,000 iterations, random salt per file).
- 🧪 **Never loses your files to a bad write**: the original folder is only removed after the new file has been fully decrypted and checked with your password.
- 💾 **No unencrypted temp copies**: the folder is streamed straight into the encryption, so plaintext never hits the disk on the way in.
- 🚫 **Tamper-evident**: any edit, truncation, reordering or extra data in a `.fvault` file is detected and decryption stops.
- 📁 **Keeps file details**: hidden and read-only flags, and modified dates, come back exactly as they were.
- 🧱 **Safety rails**: refuses whole drives, the Windows and Program Files folders, your user profile and its top-level folders (Desktop, Documents, AppData), and any folder that contains one of those.
- 👤 **Per-user install, no admin prompt**, plus a portable single-file exe if you'd rather not install anything.

## Requirements

| | |
|---|---|
| **OS** | Windows 11 (Windows 10 version 1809 or newer also works) |
| **CPU** | 64-bit (x64). Windows on ARM runs it under x64 emulation. |
| **Runtime** | None. The release downloads are self-contained and include .NET. |
| **Rights** | A normal user account. No administrator access needed. |

## Install

### Option 1: Installer (recommended)

1. Open the [**latest release**](https://github.com/mr-mtd/win_11_pw_folder_encryption/releases/latest).
2. Under **Assets**, download **`FolderVault-Setup-x.y.z.exe`**.
3. Run it. It installs for your user only into `%LOCALAPPDATA%\Programs\FolderVault`, so no admin prompt appears.
4. Optionally tick **Create a desktop shortcut**, then click **Install**.

The installer adds **Encrypt with FolderVault** to the folder right-click menu and makes `.fvault` files open with FolderVault. Running a newer installer later upgrades in place.

### Option 2: Portable exe

1. Download **`FolderVault-Portable-x.y.z.exe`** from the [latest release](https://github.com/mr-mtd/win_11_pw_folder_encryption/releases/latest).
2. Put it somewhere permanent (for example `C:\Tools\FolderVault.exe`). The right-click menu points at this exact path, so don't run it from your Downloads folder and then delete it.
3. Run it and tick **Show "Encrypt with FolderVault" when I right-click a folder**.

### Option 3: Latest development build

Every push to `main` produces an installer and portable exe as a build artifact. Open the most recent green run on the [**Actions**](https://github.com/mr-mtd/win_11_pw_folder_encryption/actions/workflows/build.yml) page and download the `FolderVault-0.0.N` artifact (you need to be signed in to GitHub). These builds are versioned `0.0.<run number>` and are not official releases.

### About the Windows SmartScreen warning

The app isn't code-signed yet, so Windows may show **"Windows protected your PC"** the first time you run the installer or exe. Click **More info → Run anyway**. If you want to be sure the file is genuine, only download it from this repository's Releases page.

## Using FolderVault

| To… | Do this |
|---|---|
| **Encrypt a folder** | Right-click it → **Show more options** → **Encrypt with FolderVault** (or hold **Shift** while right-clicking). You can also drag the folder onto the FolderVault window, or click **Encrypt a folder…**. |
| **Decrypt** | Double-click the `.fvault` file, or right-click it → **Decrypt with FolderVault**, or drag it onto the FolderVault window. |
| **Turn the right-click menu on or off** | Open FolderVault and tick or untick the checkbox in the main window. |

When encrypting you choose a password (at least 8 characters; a short sentence works well) and type it twice. By default **Delete the original folder after encrypting** is ticked: FolderVault writes the `.fvault` file, decrypts it in full to prove it opens with your password, and only then deletes the original folder. Untick it to keep the original.

When decrypting, the folder is restored next to the `.fvault` file under its original name. If a folder with that name already exists, the restored one is called `Name (2)` instead, so nothing is ever overwritten. Tick **Delete the encrypted file after decrypting** if you don't want to keep the `.fvault` file.

> [!WARNING]
> **There is no password recovery.** If you forget the password, the files cannot be opened by anyone, including you. Write it down somewhere safe or keep it in a password manager.

## Command line

```text
FolderVault.exe                              open the app
FolderVault.exe encrypt "C:\path\folder"     encrypt a folder (asks for a password)
FolderVault.exe decrypt "C:\path\file.fvault" decrypt a file (asks for a password)
FolderVault.exe "C:\path\folder-or-file"     encrypt a folder or decrypt a .fvault file
FolderVault.exe --register-menu              add the right-click entries for this user
FolderVault.exe --unregister-menu            remove them
```

Passwords are always typed into the dialog, never passed on the command line, so they don't end up in shell history or process lists. Exit codes: `0` success, `1` cancelled, `2` failed.

## How it works

- **AES-256-GCM** authenticated encryption in 1 MiB chunks, so folders of any size stream through using little memory.
- The key comes from your password via **PBKDF2-HMAC-SHA256 with 600,000 iterations** and a random 16-byte salt per file, so the same password gives a different key for every file.
- Every chunk's authentication tag also covers the file header, the chunk's position and an end-of-file marker. Changing, reordering, removing or appending data is detected, and decryption stops with an error.
- A wrong password is detected on the first chunk, before anything is written.
- On encrypt, the folder is packed straight into the encryption stream, so **no unencrypted temporary copy** is written. On decrypt, files are extracted into a hidden temporary folder next to the `.fvault` file and only renamed into place once every byte has been verified. A wrong password, damage or cancelling leaves nothing half-extracted behind.
- Folders that contain symlinks or junctions are refused up front rather than partly encrypted.
- Paths inside an archive are checked on the way out, so a crafted file can't write outside the target folder or to Windows device names such as `CON` or `NUL`.

The exact file format is documented at the top of [`VaultFormat.cs`](src/FolderVault/Crypto/VaultFormat.cs) and the inner archive format in [`FolderArchive.cs`](src/FolderVault/Crypto/FolderArchive.cs).

### Limitations worth knowing

- Deleting the original folder uses normal Windows deletion. On SSDs no app can reliably "shred" data, so for strong protection of a whole drive use **BitLocker** alongside FolderVault.
- While a folder is decrypted, its files are ordinary files on disk. Encrypt it again when you're done.
- With the installer or portable exe, the Windows 11 menu entry sits under **Show more options**. The Microsoft Store (MSIX) version puts it in the compact menu; see [packaging/msix](packaging/msix/README.md).
- Files that are open in another program can't be read, so close them before encrypting.

## Uninstall

- **Installer version:** Settings → Apps → Installed apps → **FolderVault** → Uninstall. This also removes the right-click entries and the `.fvault` file association.
- **Portable version:** open it, untick the right-click checkbox (or run `FolderVault.exe --unregister-menu`), then delete the exe.

Uninstalling does **not** touch your `.fvault` files. Decrypt anything you still need first, or keep a copy of FolderVault to open them later.

## Building from source

**Prerequisites**

- Windows 10/11 x64
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- Optional: [Inno Setup 6](https://jrsoftware.org/isinfo.php) to build the installer
- Optional: Visual Studio 2026 or JetBrains Rider with .NET 10 support (open `FolderVault.sln`)

**Build, test and run**

```powershell
git clone https://github.com/mr-mtd/win_11_pw_folder_encryption.git
cd win_11_pw_folder_encryption
dotnet build FolderVault.sln -c Release
dotnet test  tests/FolderVault.Tests
dotnet run   --project src/FolderVault
```

**Build the installer and portable exe locally**

```powershell
dotnet publish src/FolderVault -c Release -r win-x64 --self-contained -o publish/app
& "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe" /DAppVersion=1.0.0 installer\FolderVault.iss
# -> dist\FolderVault-Setup-1.0.0.exe

dotnet publish src/FolderVault -c Release -r win-x64 --self-contained `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true `
  -o publish/portable
# -> publish\portable\FolderVault.exe
```

## Continuous integration and releases

The [**Build** workflow](.github/workflows/build.yml) runs on GitHub's Windows runners:

| Trigger | What happens |
|---|---|
| Pull request (any branch) | Build, run all tests, build the installer and portable exe, upload them as an artifact. Also build the MSIX package (unsigned for the Store, plus a test-signed copy) as a second artifact. |
| Push or merge to `main` | Same as above, versioned `0.0.<run number>`. This is what the build badge at the top reflects. |
| Tag `v*` (for example `v1.2.0`) | Same as above, versioned from the tag, and a **GitHub Release** is published with both downloads attached and release notes generated from the merged PRs. |
| Manual (**Run workflow** button) | Same as a push. |

To publish a release:

```bash
git checkout main && git pull
git tag v1.0.0
git push origin v1.0.0
```

## Project layout

```text
FolderVault.sln
├─ src/FolderVault/            the app (.NET 10, Windows Forms)
│  ├─ Crypto/                  file format, encrypt/decrypt streams, folder archive, operations
│  ├─ UI/                      main window, password dialog, progress dialog, flows
│  ├─ Shell/                   Windows 11 context menu handler (IExplorerCommand, MSIX only)
│  ├─ ShellIntegration.cs      right-click menu + .fvault association (per user, HKCU)
│  └─ Program.cs               command-line entry point
├─ tests/FolderVault.Tests/    xUnit tests (round trips, tampering, wrong password, unsafe paths…)
├─ installer/FolderVault.iss   Inno Setup script
├─ packaging/msix/             MSIX manifest, logos and build script for the Microsoft Store
└─ .github/workflows/build.yml CI build, tests and releases
```

## Troubleshooting

| Problem | Fix |
|---|---|
| I don't see **Encrypt with FolderVault** | On Windows 11 click **Show more options**, or Shift + right-click. If it's still missing, open FolderVault and tick the right-click checkbox. |
| "Windows protected your PC" | The app isn't signed yet. Click **More info → Run anyway**. |
| "Wrong password, or the file is damaged" | Passwords are case-sensitive. Check Caps Lock and your keyboard layout. |
| "A file couldn't be read or written" | A file in the folder is open in another program, or the disk is full. Close the program and try again. |
| "…is a shortcut link (symlink or junction)" | Remove the link from the folder, or encrypt the folders it points to separately. |
| Encrypted fine, but part of the original folder stayed | Something had a file open. Your `.fvault` file is complete and checked; delete the leftovers yourself. |

## Roadmap

- Code signing (removes the SmartScreen warning)
- Microsoft Store release (MSIX package + `IExplorerCommand` menu entry are in [packaging/msix](packaging/msix/README.md); Store submission pending)
- Argon2id key derivation
- Encrypt individual files
- ARM64 build

## Privacy

FolderVault collects no data and makes no network connections. See the [privacy policy](docs/privacy.md).

## License

[MIT](LICENSE) © 2026 Mason Dyess
