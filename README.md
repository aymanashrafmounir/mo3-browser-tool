# Tymra for Windows

[![Windows checks](https://github.com/aymanashrafmounir/tymra/actions/workflows/windows.yml/badge.svg?branch=main)](https://github.com/aymanashrafmounir/tymra/actions/workflows/windows.yml)

[**Visit Tymra and try the live demo**](https://tymra.aymanashraf.me/)

[![Download Tymra for Windows](docs/download.svg)](https://tymra.aymanashraf.me/#quickstart)
[Latest release and checksums](https://github.com/aymanashrafmounir/tymra/releases/latest)

**Tymra 2.2.1** keeps browser profiles separate on Windows x64. Choose a browser per profile,
launch saved pages from a desktop shortcut and keep encrypted backups on your own storage.

[Release notes](docs/releases/2.2.1.md) · [User guide](docs/PROFILE_GUIDE.md) · [Documentation](docs/README.md) · [Changelog](CHANGELOG.md)

The updater verifies a detached signature over the checksums. The Windows binaries do not have Authenticode signatures.
Read [verification and limitations](docs/releases/2.2.1.md#verification-and-limitations) before enabling passkeys.

![Tymra dashboard with synthetic profiles](docs/screens/expansion/Dark-dashboard.png)

## Start

On Windows x64 with .NET Framework 4.8 or newer, install for the current account
or extract the entire portable archive into a writable folder. Choose **Browser**
to test a local browser or download the pinned Chromium snapshot.
Tymra supports signed Chrome, Edge, Brave and Firefox installations.
See the matrix for Firefox limits and browser-specific checks.
Setup opens an isolated local check. Choose **Set up later** to organize profiles offline.
Chromium does not update automatically. Browser settings can check the upstream revision, repair or remove only the managed installation. A newer snapshot requires an updated integrity pin in a new Tymra release. See [notices](docs/Notices.md).

Use **Quick Profile** or **Create profile**, then **Start**. Each profile has its own
UserData and Cache directories. **Paused** describes workflow only. Use **Stop**
to close a browser. Ctrl+F searches names and notes. Ctrl+D toggles the focused
row's favorite. Use the menu key for actions. In 2.2.0, removed profiles
go to the Recycle Bin for seven days unless you confirm early permanent deletion.
Automatic cleanup, scheduled backups, shortcuts and access protection start disabled.
Check the installed version before deleting profiles. Older releases delete immediately.

![Profile editor](docs/screens/expansion/Dark-editor.png)

## Data and recovery

Installed storage defaults to %LOCALAPPDATA%\Tymra. Portable storage uses the
directory containing portable.flag. A Profiles directory beside the executable
is recognized for compatibility. Organization metadata uses organization.json,
with the previous revision in organization.json.bak. Profile names live in
Profiles/ID/name.txt. An unreadable catalog opens read-only recovery.

Close all managed windows and the old manager. Back up the entire previous Profiles
folder. For initial migration, test with a **copy** in a separate writable directory.
Under Browser choose Locate previous Profiles folder, select organization.json,
check the profile count and restart. Tymra backs up and verifies metadata under Backups before opening files in place. To reverse the
selection, close Tymra and move profiles.location out of the Tymra storage folder.
Restore the untouched backup before returning to an older manager. Login portability
across products, accounts and machines is not guaranteed.

Run setup again for repair. Windows Installed apps removes program files and
preserves profiles and managed downloads. Keep the previous backup until validated.

## Development

[Engineering guide](AGENTS.md) · [Qualification](docs/EXPANSION.md) · [WPF project](src/Tymra.Desktop.csproj)
· [MIT](LICENSE) · [Lucide license](docs/Lucide-LICENSE.txt)

Switcher is retained for assembly binding and test compatibility. ChromeProfileManager
is the historical mutex prefix for coordinating access with old installations.

[Release checklist](docs/RELEASE_CHECKLIST.md) · [Website and demo synchronization](docs/WEBSITE_SYNC.md)

### Desktop updates

Tymra checks GitHub for stable releases. Select the down arrow
to check manually. Choose Update to download, then Restart & Update when ready.
Close the editor and stop active profiles first. The first updater-enabled version
requires a manual install. See [packaging and signing](docs/UPDATES.md).

## Repository map

| Directory | Contents |
|---|---|
| [src/](src/) | WPF application, domain models, views, grouped services and updater |
| [assets/](assets/) | Branding and the verified native dependency |
| [tests/](tests/) | Windows acceptance entry points and suites organized by area |
| [tools/](tools/) | Line checks, version checks, packaging and signature verification |
| [docs/](docs/) | User guides, current evidence, release notes and archived QA |
| [.github/workflows/](.github/workflows/) | Windows CI, protected release signing and Pages delivery |

The landing page and browser simulator are maintained separately. The MIT license applies to the desktop repository.
