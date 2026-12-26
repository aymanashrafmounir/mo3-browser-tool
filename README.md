# Mo3 Browser Tool

Mo3 Browser Tool is a Windows desktop app for managing separate Google Chrome profiles. Open multiple accounts side by side and keep each profile's cookies, history, and site data in its own folder.

## Download for Windows

**[Download Mo3 Browser Tool v1.0.0 (.exe)](https://github.com/aymanashrafmounir/mo3-browser-tool/releases/download/v1.0.0/Mo3-Browser-Tool.exe)**

You need 64-bit Windows with Google Chrome and .NET Framework 4.8 or later installed. Save the EXE in a folder you can write to and double-click it. No installer or build step is required. Select **Create profile**, enter a name, then click **Open** in v1 or **Start** in v3.

The app saves your profiles in a `Profiles` folder next to the EXE. Keep them together when moving the app.

![Mo3 Browser Tool showing profile folders, tags, and bulk actions](docs/preview.png)

## Build from source

The source includes the v3 dashboard. The download above is the earlier v1 release. To upgrade, close the old manager and place the new EXE beside the existing Profiles folder.

You need 64-bit Windows, Google Chrome, .NET Framework 4.8 or later, and PowerShell. The build script uses the C# compiler included with .NET Framework. It generates the icon and builds the WinForms app without extra packages.

Run these commands in PowerShell from a folder you can write to.

```powershell
git clone https://github.com/aymanashrafmounir/mo3-browser-tool.git
cd mo3-browser-tool
.\Build.ps1
& ".\Mo3 Browser Tool.exe"
```

## Creating profiles in v3

![Profile editor with a batch preview](docs/create.png)

Choose **Quick Profile** for a new profile with default settings. In **Create profile**, enter a name and quantity. Select a template or choose your own language, startup URL, folders, window size and icon. Use the locks to keep settings fixed across the batch. Generate cycles through available choices. Randomize changes unlocked choices. Review the batch before creating it. Save template stores the current settings and locks locally.

Right-click a profile to edit it, copy its settings or verify it. Copies have independent Chrome data. Click a note to edit it and press Enter to commit. The status column tracks work progress separately from the browser state. Use Columns to hide optional fields or drag headers to reorder them. The sidebar can collapse. Choose Dark, Light or System in the header.

## Local verification

The first launch and the next launch after a change to language, window size or startup URL open a temporary local check tab. Use Verify to repeat the check. Open Edit and select Compare specs to view the last result. The local page reports the values available to that page. Hardware details are informational. A missing value is marked unavailable. The check does not request camera access or send data to an external service.

## Using profiles

- **Create profile** adds a named profile. Choose a unique name.
- **Start** starts Chrome with that profile's own data directory. Repeat for any other profiles you want to use.
- **Stop** requests a normal shutdown of that profile's Chrome windows. Closing the manager requests shutdown for all managed profiles. Respond to any Chrome prompts before exiting.
- Search by name or note, filter by tag, or choose Running, Favorites, or a folder. Click a name to see its notes and use **Edit** to update it.
- Use **+ Folder** to create a folder. A profile can belong to multiple folders. **Remove from folder** removes just that membership.
- Select rows to start, stop, organize, or clean profiles together. Starts are staggered. Cleaning skips open profiles.
- **Delete** appears only in **All Profiles**. Review the names before confirming permanent deletion of closed profiles and their data.

## Local storage and cleanup

The app creates a `Profiles` directory beside the executable. Each profile gets a unique ID. The local organization.json file stores folders, tags, favorites and notes by ID. Existing profiles appear in All Profiles automatically.

| Path under `Profiles/<id>/` | Purpose |
| --- | --- |
| `name.txt` | Display name |
| `UserData/` | Chrome settings, cookies, history, and site data |
| `Cache/` | Dedicated browser disk cache |

The app requests a 64 MiB disk cache target per profile. It clears the dedicated cache after the browser exits and checks for leftover caches on startup. Sites may download assets again on the next visit. Login persistence depends on the site's session rules and Chrome's cookie settings.

Keep `Profiles/` private. Git ignores this directory and the generated executable. If you move the app, keep the profiles beside it and close Chrome first.

## Source layout

- [src/Manager.cs](src/Manager.cs) — WinForms interface and profile controls.
- [src/Dashboard.cs](src/Dashboard.cs) — Profile table, filters and selection.
- [src/Actions.cs](src/Actions.cs) — Profile editing and group commands.
- [src/Editor.cs](src/Editor.cs) — Templates, locks and batch creation.
- [src/Appearance.cs](src/Appearance.cs) — Themes, menus and launch integration.
- [src/Specs.cs](src/Specs.cs) — Startup preferences and local verification.
- [src/Organization.cs](src/Organization.cs) — Local JSON storage.
- [src/Profile.cs](src/Profile.cs) — Chrome process tracking, storage, and cleanup.
- [tools/Logo.cs](tools/Logo.cs) — Multi-size Windows icon generator.
- [assets/Mo3.ico](assets/Mo3.ico) — Application icon.
- [Build.ps1](Build.ps1) — Build script.

## License

[MIT](LICENSE)
