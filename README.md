# Mo3 Browser Tool

Mo3 Browser Tool is a Windows desktop app for managing separate Google Chrome profiles. Open multiple accounts side by side and keep each profile's cookies, history, and site data in its own folder.

## Download for Windows

**[Download Mo3 Browser Tool v1.0.0 (.exe)](https://github.com/aymanashrafmounir/mo3-browser-tool/releases/download/v1.0.0/Mo3-Browser-Tool.exe)**

You need 64-bit Windows with Google Chrome and .NET Framework 4.8 or later installed. Save the EXE in a folder you can write to and double-click it. No installer or build step is required. Select **Create profile**, enter a name, then click **Open**.

The app saves your profiles in a `Profiles` folder next to the EXE. Keep them together when moving the app.

![Mo3 Browser Tool showing three profiles](docs/preview.png)

## Build from source

You need 64-bit Windows, Google Chrome, .NET Framework 4.8 or later, and PowerShell. The build script uses the C# compiler included with .NET Framework. It generates the icon and builds the WinForms app without extra packages.

Run these commands in PowerShell from a folder you can write to.

```powershell
git clone https://github.com/aymanashrafmounir/mo3-browser-tool.git
cd mo3-browser-tool
.\Build.ps1
& ".\Mo3 Browser Tool.exe"
```

## Using profiles

- **Create profile** adds a named profile. Choose a unique name.
- **Open** starts Chrome with that profile's own data directory. Repeat for any other profiles you want to use.
- **Close** requests a normal shutdown of that profile's Chrome windows. Closing the manager requests shutdown for all managed profiles. Respond to any Chrome prompts before exiting.
- **Delete** permanently removes a closed profile and its data after confirmation.

## Local storage and cleanup

The app creates a `Profiles` directory beside the executable. Each profile gets a unique ID and three entries.

| Path under `Profiles/<id>/` | Purpose |
| --- | --- |
| `name.txt` | Display name |
| `UserData/` | Chrome settings, cookies, history, and site data |
| `Cache/` | Dedicated browser disk cache |

The app requests a 64 MiB disk cache target per profile. It clears the dedicated cache after the browser exits and checks for leftover caches on startup. Sites may download assets again on the next visit. Login persistence depends on the site's session rules and Chrome's cookie settings.

Keep `Profiles/` private. Git ignores this directory and the generated executable. If you move the app, keep the profiles beside it and close Chrome first.

## Source layout

- [src/Manager.cs](src/Manager.cs) — WinForms interface and profile controls.
- [src/Profile.cs](src/Profile.cs) — Chrome process tracking, storage, and cleanup.
- [tools/Logo.cs](tools/Logo.cs) — Multi-size Windows icon generator.
- [assets/Mo3.ico](assets/Mo3.ico) — Application icon.
- [Build.ps1](Build.ps1) — Build script.

## License

[MIT](LICENSE)
