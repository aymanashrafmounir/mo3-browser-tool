# Tymra for Windows

**2.0.0 preview** is an unsigned development build. No Tymra release is published.
Use synthetic profiles until the [qualification checks](docs/QA.md) are complete.

![Tymra dashboard](docs/screens/dashboard.png)

## Start

On Windows x64 with .NET Framework 4.8 or newer, install for the current account
or extract the entire portable archive into a writable folder. Choose **Browser**
to test installed Google Chrome or download the pinned Chromium snapshot.
Setup opens an isolated local check. Choose **Set up later** to organize profiles offline.
Chromium does not update automatically. See [notices](docs/Notices.md).

Use **Quick Profile** or **Create profile**, then **Start**. Each profile has its own
UserData and Cache directories. **Paused** describes workflow only. Use **Stop**
to close a browser. Ctrl+F searches names and notes. Ctrl+D toggles the focused
row's favorite. Use the menu key for actions. Delete is permanent.

![Batch preview](docs/screens/preview.png)

## Data and recovery

Installed storage defaults to %LOCALAPPDATA%\Tymra. Portable storage uses the
directory containing portable.flag. A Profiles directory beside the executable
is recognized for compatibility. Organization metadata uses organization.json,
with the previous revision in organization.json.bak. Profile names live in
Profiles/ID/name.txt. An unreadable catalog can block startup.

Close all managed windows and the old manager. Back up the entire previous Profiles
folder. For this preview, test with a **copy** in a separate writable directory.
Under Browser choose Locate previous Profiles folder, select organization.json,
check the profile count and restart. This opens files in place. To reverse the
selection, close Tymra and move profiles.location out of the Tymra storage folder.
Restore the untouched backup before returning to an older manager. Login portability
across products, accounts and machines is not guaranteed.

Run setup again for repair. Windows Installed apps removes program files and
preserves profiles and managed downloads. Keep the previous backup until validated.

## Development

[Engineering guide](AGENTS.md) · [Progress](docs/Progress.md) · [WPF project](src/Tymra.Desktop.csproj)
· [MIT](LICENSE) · [Lucide license](docs/Lucide-LICENSE.txt)

Switcher is retained for assembly binding and test compatibility. ChromeProfileManager
is the historical mutex prefix for coordinating access with old installations.
