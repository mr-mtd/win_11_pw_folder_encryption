<p align="center"><img src="src/FolderVault/Assets/icon.png" width="96" alt=""></p>

# FolderVault

Lock any folder on Windows 11 with a password. Right-click a folder → **Encrypt with FolderVault**, and it becomes a single `.fvault` file. Double-click that file and enter the password to get the folder back.

## Download and install

1. Go to the [**Releases**](../../releases/latest) page.
2. Download **`FolderVault-Setup-x.y.z.exe`** and run it. No admin rights needed.
3. Done. Right-click any folder to encrypt it.

Prefer no install? Download **`FolderVault-Portable-x.y.z.exe`** instead, run it, and tick *“Show Encrypt with FolderVault when I right-click a folder.”*

> **Windows SmartScreen:** the app isn't code-signed yet, so Windows may say *“Windows protected your PC.”* Click **More info → Run anyway**.

## Using it

| To… | Do this |
|---|---|
| Encrypt a folder | Right-click it → **Show more options** → **Encrypt with FolderVault** (or Shift + right-click). Or drag it onto the FolderVault window. |
| Decrypt | Double-click the `.fvault` file, or right-click → **Decrypt with FolderVault**. |

By default the original folder is deleted once the encrypted file has been **fully decrypted and checked** with your password, so you never lose files to a bad write. You can untick this to keep the original.

⚠️ **There is no password recovery.** Forget the password and the files are gone for good, for you as well as everyone else.

## How it works

- **AES-256-GCM** authenticated encryption, in 1 MiB chunks so folders of any size stream through without using much memory.
- Key from your password via **PBKDF2-HMAC-SHA256, 600,000 iterations**, with a random 16-byte salt per file.
- Every chunk's tag also covers the file header, the chunk's position and an end-of-file marker, so any change, reordering or truncation is detected and decryption stops.
- The folder is packed straight into the encryption stream: **no unencrypted temporary copy** is ever written to disk. Decryption extracts into a hidden temporary folder and only renames it into place once everything checks out.
- Hidden files, read-only flags and modified dates are preserved. Folders that contain symlinks/junctions are refused rather than partly encrypted.
- Refuses drives, the Windows folder, Program Files and your top-level user folders.

File format details are documented at the top of [`VaultFormat.cs`](src/FolderVault/Crypto/VaultFormat.cs).

### Limitations worth knowing

- Deleting the original uses normal Windows deletion. On SSDs, data can't be reliably "shredded" by any app; for strong protection of a whole drive, use BitLocker alongside this.
- While a folder is decrypted, its files are ordinary files on disk.
- On Windows 11 the menu entry sits under **Show more options**. Putting it in the new compact menu needs a signed MSIX package (see the roadmap below).

## Building from source

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download) on Windows.

```powershell
dotnet test tests/FolderVault.Tests
dotnet run --project src/FolderVault
```

Build the installer locally (needs [Inno Setup 6](https://jrsoftware.org/isinfo.php)):

```powershell
dotnet publish src/FolderVault -c Release -r win-x64 --self-contained -o publish/app
& "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe" /DAppVersion=1.0.0 installer\FolderVault.iss
# -> dist\FolderVault-Setup-1.0.0.exe
```

## Releasing a new version

GitHub Actions builds and tests every push. To publish a release with the installer and portable exe attached:

```bash
git tag v1.0.0
git push origin v1.0.0
```

## Command line

```
FolderVault.exe                          open the app
FolderVault.exe encrypt "C:\path\folder"
FolderVault.exe decrypt "C:\path\folder.fvault"
FolderVault.exe --register-menu          add the right-click entries for this user
FolderVault.exe --unregister-menu
```

## Roadmap ideas

- Code signing (removes the SmartScreen warning)
- Entry in the Windows 11 top-level context menu (sparse MSIX package + `IExplorerCommand`)
- Argon2id key derivation
- Encrypt individual files

## License

MIT
