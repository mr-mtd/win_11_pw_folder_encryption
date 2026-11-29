# MSIX package (Microsoft Store)

This folder builds FolderVault as an MSIX package for the Microsoft Store.

| File | What it is |
|---|---|
| `Package.appxmanifest` | The package manifest. Copied to `AppxManifest.xml` at build time. |
| `Assets/` | Store, Start menu and taskbar logos (generated from `src/FolderVault/Assets/icon.png`). |
| `build-msix.ps1` | Publishes the app and packs the `.msix` with the Windows SDK tools. |

## What the package adds to Windows

- **Encrypt with FolderVault** in the Windows 11 right-click menu for folders, in the compact menu (not under *Show more options*). It is an `IExplorerCommand` handler in `src/FolderVault/Shell/`, registered as a packaged out-of-process COM server (`com:ExeServer`) and attached to folders with the `desktop4`/`desktop5` `fileExplorerContextMenus` extension. When Explorer needs it, COM starts `FolderVault.exe -Embedding`. Clicking it opens the normal FolderVault encrypt window for each selected folder.
- The `.fvault` file type: double-clicking one opens FolderVault to decrypt it.
- A Start menu entry.

In the packaged app the "Show Encrypt with FolderVault…" checkbox is hidden and `--register-menu` does nothing, because the package provides the menu itself.

## Build

Needs the .NET 10 SDK and the Windows 10/11 SDK (for `makeappx`, `makepri` and `signtool`).

```powershell
# Store package (unsigned: upload this one)
.\packaging\msix\build-msix.ps1 -Version 1.0.0

# Also a test-signed copy you can install on your own PC
.\packaging\msix\build-msix.ps1 -Version 1.0.0 -TestSign
```

Output goes to `dist-msix\`:

- `FolderVault_1.0.0.0_x64.msix`: unsigned. Upload this to Partner Center; the Store signs it.
- `FolderVault_1.0.0.0_x64_TestSigned.msix` and `FolderVault_TestCertificate.cer` (with `-TestSign`): for testing only.

CI builds both on every pull request and uploads them as the `FolderVault-MSIX-<version>` artifact.

## Try it on your PC before submitting

1. Double-click `FolderVault_TestCertificate.cer` → **Install Certificate** → **Local Machine** → **Place all certificates in the following store** → **Trusted People**.
2. Double-click `FolderVault_..._TestSigned.msix` → **Install**.
3. Right-click a folder: **Encrypt with FolderVault** should be in the compact menu. If Explorer was already running it can take a moment, or restart Explorer once.
4. Uninstall from Settings → Apps when done, and remove the certificate from Trusted People.

If you also have the Inno Setup version installed, you'll see the old entry under *Show more options* too. Uninstall it (or untick its checkbox) to avoid two entries.

## Things to do in Partner Center (only you can do these)

1. **Register as a developer** at [Partner Center](https://partner.microsoft.com/dashboard) (individual accounts are free).
2. **Reserve the app name**: Apps and games → New product → MSIX or PWA app → reserve "FolderVault" (or the name you want; it must be unique in the Store).
3. **Copy the product identity**: in the new product, Product management → **Product identity**. Note:
   - `Package/Identity/Name` (looks like `12345YourName.FolderVault`)
   - `Package/Identity/Publisher` (looks like `CN=XXXXXXXX-XXXX-XXXX-XXXX-XXXXXXXXXXXX`)
   - `Package/Properties/PublisherDisplayName`
4. **Put those values in the build**, either:
   - in `Package.appxmanifest` (`Identity/@Name`, `Identity/@Publisher`, `PublisherDisplayName`), or
   - as GitHub repository **variables** (Settings → Secrets and variables → Actions → Variables): `MSIX_IDENTITY_NAME`, `MSIX_PUBLISHER`, `MSIX_PUBLISHER_DISPLAY_NAME`. CI passes them to the build script. They aren't secret, so variables (not secrets) are fine.
   If they don't match, Partner Center rejects the upload.
5. **Restricted capability `runFullTrust`**: the package declares it because FolderVault is a regular desktop app. In the submission's *Submission options* you'll be asked why; something like "FolderVault is a Win32 desktop app packaged with MSIX; it needs full trust to read and write the folders the user chooses to encrypt and to provide the File Explorer context menu."
6. **Submission details**: pricing, age rating questionnaire, Store listing (description, at least one screenshot), and a **privacy policy URL** (required since the app handles user files; it can state that FolderVault collects no data and never sends anything over the network).
7. **Version numbers**: each upload needs a higher version than the last. Build from a tag (`v1.0.0`, `v1.0.1`, …); CI builds from branches are numbered `0.0.<run>.0` and are only for testing.
