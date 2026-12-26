## Tymra 2.0.0 for Windows x64

Install for your Windows account with the Setup executable, or extract the portable ZIP to a writable directory.
Both builds are unsigned. Windows x64 and .NET Framework 4.8 or newer are required.
Verify the SHA-256 digest against SHA256SUMS.txt before running.

- Choose installed Google Chrome, install the pinned Chromium snapshot, or defer setup.
- Create isolated profiles with templates, batch settings, folders, tags, notes and workflow labels.
- Start and stop browsers, cancel queued launches and review local verification results.

### Upgrade and recovery

Close the old manager and all managed browsers. Back up your entire Profiles folder.
Use Browser → Locate previous Profiles folder and review the path and count before restarting.
Tymra opens the original directory in place and keeps a verified metadata backup under Backups.
Browser sessions cannot be guaranteed across products, accounts or machines.

Installed data defaults to %LOCALAPPDATA%\Tymra. Portable data stays beside portable.flag.
To reverse a directory selection, close Tymra and move profiles.location out of its storage directory.
Restore your original backup before reverting to older software. Run Setup again for repair.
Windows Installed apps removes application files and preserves profile data.
Remove managed Chromium separately under Browser if desired.

### Known limits

Chromium snapshot 1782511 (162.0.8241.0) is an optional 503 MB download requiring 2.2 GB free.
It does not auto-update. A newer snapshot requires an updated Tymra integrity pin.
Use current stable Google Chrome if automatic browser updates are required.
Switching browser families may require a fresh profile.

[Qualification and coverage](https://github.com/aymanashrafmounir/tymra/blob/v2.0.0/docs/QA.md)
· [Notices](https://github.com/aymanashrafmounir/tymra/blob/v2.0.0/docs/Notices.md)

## Mandatory Website and Live Demo Synchronization

Every stable release follows the full [release checklist](../../RELEASE_CHECKLIST.md#mandatory-website-and-live-demo-synchronization).
The releasing agent must inspect and run the new application, manually keep the site and demo
in sync with every feature and UI change, validate current downloads, retest, commit, push,
wait for Pages and verify production. Record the outcome in [WEBSITE_SYNC.md](../../WEBSITE_SYNC.md)
and the release report even when no visual change was necessary.
