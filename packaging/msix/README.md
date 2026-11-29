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

CI builds both on every pull request and uploads them as the `FolderVault-MSIX-<version>` artifact. A tag build (`v1.2.3`) also attaches all three files to the GitHub Release.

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
5. **Restricted capability `runFullTrust`**: the package declares it because FolderVault is a regular desktop app. Partner Center asks why in the submission's **Submission options** → *Restricted capabilities*. Paste:

   > FolderVault is a Win32 desktop app (.NET, Windows Forms) packaged with MSIX. It needs runFullTrust to read and write the folders the user chooses to encrypt or decrypt anywhere on their drives, and to run as the out-of-process COM server that provides its "Encrypt with FolderVault" File Explorer context menu command (IExplorerCommand). It makes no network connections and collects no data.

6. **Privacy policy URL**: required because the app handles user files. The policy is [`docs/privacy.md`](../../docs/privacy.md). You don't need your own website; use either:
   - **GitHub Pages (nicer):** once this is merged to `main`, go to repo Settings → Pages → *Build and deployment* → Source **Deploy from a branch**, Branch **main**, folder **/docs** → Save. After a minute the policy is at
     `https://mr-mtd.github.io/win_11_pw_folder_encryption/privacy.html`
   - **No setup:** the file on GitHub, once it's on `main`:
     `https://github.com/mr-mtd/win_11_pw_folder_encryption/blob/main/docs/privacy.md`

   Enter it in the Store listing (**Store listings** → *Privacy policy URL*) and in **Properties** → *Privacy policy URL*.

   Also in **Properties**, answer "Does this product access, collect, or transmit personal information?" with **No**.

   Then fill in pricing, the age rating questionnaire, and the Store listing (description and at least one screenshot).
7. **Version numbers**: each upload needs a higher version than the last. Build from a tag (`v1.0.0`, `v1.0.1`, …); CI builds from branches are numbered `0.0.<run>.0` and are only for testing.
