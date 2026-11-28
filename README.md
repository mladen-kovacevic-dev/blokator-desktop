# Blokator Desktop & Chromium Guard

A **C# / .NET 8** Windows desktop utility paired with a **Chromium Manifest V3** extension (`Blokator Guard`) for distraction-free focus, DNS-level adult content protection, short-form feed redirection (YouTube Shorts, Instagram Reels, TikTok), and tracker/ad blocking.

![Blokator Desktop — Cyber Neon Control Center & Architecture Preview](docs/desktop-ui.png)

## Architecture & Key Features

- **System DNS Protection (`DnsProxy.cs` / `SystemProtection.cs`):** Configures adapters to use public family-filtering DNS servers instead of an intrusive `127.0.0.1` proxy so connectivity remains stable even after closing the desktop UI.
- **Enterprise Browser Policy Automation:** Writes and manages Chrome, Edge, and Firefox enterprise policies via the Windows Registry (`URLBlocklist`, `ExtensionInstallForcelist`, `3rdparty` managed storage) with JSON state backups stored under `%ProgramData%\BlokatorDesktop`.
- **Chromium Manifest V3 Extension (`browser-extension/chromium/`):**
  - Declarative ad/tracker blocking via `declarativeNetRequest`
  - Short-form video feed redirection and risky media overlay filtering (`content.js` + `background.js`)
  - Managed policy schema integration (`schema.json`)
- **One-Click Network & Policy Restoration:** Includes built-in restoration (`VRATI_INTERNET.bat` / `scripts/emergency-restore-network.ps1`) to revert DNS settings to DHCP and remove managed browser policies cleanly.

## Tech Stack

- **Desktop App:** C#, .NET 8 (`net8.0-windows`), Windows Forms, Windows Registry API
- **Browser Extension:** JavaScript, Chromium Manifest V3 (`declarativeNetRequest`, `storage`, `tabs`, `webNavigation`)
- **Automation / Recovery:** PowerShell, Batch, Node.js extension ID utility (`scripts/compute-extension-id.js`)

## Build & Run (Windows)

Requires the .NET 8 SDK on Windows.

```powershell
dotnet build Blokator.Desktop.csproj --configuration Release
```

For packaging the Chromium `.crx` extension locally, generate your own local `.pem` key (never committed to source control) and run `scripts/compute-extension-id.js` to compute the extension ID.
