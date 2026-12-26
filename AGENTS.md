# Tymra engineering guide

Windows x64, WPF, C# 5 and Framework 4.8 MSBuild. No NuGet restore required.
Run from the repository root in Windows PowerShell with Python 3 available.

    python tools/check.py
    git diff --check
    ./Build.ps1
    ./src/bin/Tymra.exe
    powershell -NoProfile -STA -File tests/Smoke.ps1
    powershell -NoProfile -STA -File tests/Chrome.ps1
    ./Package.ps1

Keep hand-written code, scripts, styles, tests, markup and workflows within 250 physical
lines per file including comments, blanks and unterminated final lines. Exclude generated
bin/obj output, binary assets, lockfiles, prose, fixtures and vendored dependencies only.
Never compress code or split a class arbitrarily to pass. Use PascalCase types and methods,
four spaces in C#, UTF-8, descriptive names and one responsibility per module.
Desktop/Views and XAML handle accessible rendering and input. ViewModels coordinate
commands, Services own adapters. Domain validation must run without IO or Windows.
Use typed failures, cancellation, serialized writes, stale-result protection and disposal.
Keep blocking work off the dispatcher. Separate workflow, setup, checks and session state.
Centralize eligibility and fail closed on uncertain ownership. Use Base, Panel, Line, Ink,
Muted, Green, Focus and Danger resources with 4/8/12/16/24 spacing.
Never migrate without review, backup, lock check and restartable verification.
Use disposable synthetic fixtures only. Never publish real data, logs or input references.
Require clean CI, accessible packaged UI checks, both real browser paths and clean-machine
upgrade, repair and uninstall before release. Stage a new tag with gh release create
--draft --target FULL_SHA, download with gh release download, verify all hashes and retest
before gh release edit TAG --draft=false. Never replace published assets.

NSIS 3.13 is required for packaging. Pass its absolute makensis.exe path to
Package.ps1 when absent from PATH. Run tests/Package.ps1 after packaging.
Windows PowerShell -NoProfile -STA -File also runs tests/Dialogs.ps1,
tests/Safety.ps1, tests/Managed.ps1 and tests/Installed.ps1. Managed downloads
Chromium. Installed requires an unused per-user location. Use tests/Performance.ps1
with an absolute binary path and count. Use git diff --check for whitespace
and python tools/check.py for line lint. No automatic C# formatter is configured.

## Windows acceptance checks

Use disposable accounts and synthetic profiles exclusively. Run in PowerShell from root.

    powershell -NoProfile -STA -File tests/Workflows.ps1
    powershell -NoProfile -STA -File tests/Recovery.ps1
    ./tests/Download.ps1
    ./tests/Chrome.ps1
    ./tests/Installed.ps1 -Chrome
    ./tests/Installed.ps1 -Chromium

Run each Installed variant separately in a clean account. The Chromium variant
requires online access. Workflows moves its own test window between available
screens. Never commit its local device comparison captures. The managed build is
pinned to a specific Windows x64 snapshot. Changes to Chromium require verifying
the archive, executable, full file-tree digest, component notices and real smoke check.
Avoid weakening signature, digest, profile ownership or launch eligibility rules.

For scaling and endurance checks run Windows PowerShell in STA mode.

    powershell -NoProfile -STA -File tests/Dpi.ps1
    powershell -NoProfile -STA -File tests/Endurance.ps1

## Mandatory Website and Live Demo Synchronization

The agent publishing the release owns every step below. A green deployment or a file diff alone cannot close this checklist.

- [ ] Inspect the entire change set since the previous stable release. Run the newly released
      application. Review all new, modified, deprecated and removed features against the previous UI.
- [ ] Update landing content and manually synchronize the interactive demo. Include each new feature
      and remove retired features from both. Match components, dialogs, menus, workflows, layouts,
      colors, icons, design tokens, interactions, validation, errors, loading and empty states.
- [ ] Refresh screenshots, feature descriptions, requirements, installation instructions, FAQ,
      release documentation and links wherever affected.
- [ ] Use the release resolver to check the new version, installer, ZIP, file sizes, notes and
      checksums against the public GitHub response. Inspect the generated snapshot.
- [ ] Run the website tests and live demo regressions in WEBSITE_SYNC.md. Compare both themes,
      keyboard paths and responsive screens with the actual release.
- [ ] Update docs/WEBSITE_SYNC.md even if there are no visible changes. Explain why no UI changes
      were required and record the checks. Commit and push synchronization work.
- [ ] Wait for the official Pages workflow to complete. Dispatch it manually for suppressed
      release events or docs-only pushes. Open the production URL, verify the page, downloads,
      expanded demo and release parity. Fix mismatches and repeat until synchronized.
- [ ] Record the app and site commits, production URL, workflow result, test evidence, limitations
      and synchronization outcome in the final release report. Never trigger a new app release
      solely for synchronization. Keep the release task open while the website or demo is stale.

This rule applies to every future release agent before reporting a stable release as complete.
Use docs/RELEASE_CHECKLIST.md and update docs/WEBSITE_SYNC.md with the application version,
full SHA, last verified demo version, date, feature coverage, differences, simulation limitations,
deployment URL and actual test results. See docs/WEBSITE_SYNC.md for commands.
Website code follows the same 250-line limit. WOFF2 and TTF are binary font assets only.
Serve only public/ from the separate private website workspace. Do not give the simulation native permissions or add secrets to the client.

## Mandatory updater qualification

For every stable release follow docs/UPDATES.md. Generate both updater-compatible
packages, SHA256SUMS.txt and its detached signature. Verify the production public
key, signature and all package hashes before and after draft download. Upgrade the
previous stable release on installed and portable paths. Test rollback, preservation
of all profile and settings data, restart and uninstall. Maintain website and live
demo parity under the mandatory synchronization checklist above.

## Workspace boundaries and generated files

This Git root is the public desktop repository. Keep the separate private Website
checkout outside this tree. Never copy its sources, demo, tests or build jobs here.
Run website synchronization tasks from that checkout. Only public URLs, desktop
screenshots, synchronization status and documentation belong here.

- Keep root files limited to project metadata, build and package entry points and guides.
- Put desktop sources in src/, brand originals in assets/, tests in tests/, build tools
  in tools/, approved docs in docs/ and reviewed synthetic screenshots in docs/screens/.
- MSBuild writes the development executable and symbols to src/bin/ and intermediates
  to src/obj/. Never install, launch a personal session or keep a loose EXE at root.
- Package output belongs in dist/ only, including installers, portable ZIPs, notices,
  checksums and signatures. Never commit packages or private signing material.
- Run each test in a unique temporary folder. Keep temporary browser binaries,
  screenshots, logs, fixtures and traces there. Use ignored artifacts/ for retained reports.
- Keep the live installation, profile directories, backups and key storage outside Git.
  Never move or clean user data during builds. Use the registered installation for real use.
- Before committing, inspect staged names and check git status for generated files.
  Assign new generated file types to an ignored output location before creating them.

The pinned x64 native library in assets/libsodium-x64.bin is a vendor binary.
Verify the NuGet repository signature and embedded SHA-256 before upgrades.
Keep transient native extraction in a unique local temporary directory only.
Record local expansion measurements under artifacts/expansion/ and commit only
reviewed, synthetic aggregates and test cases.

## Profile expansion qualification

Run these suites from this Git root with a newly built binary. Windows PowerShell
STA tests use synthetic stores. Reserve real user installations and credentials for
their owners. Keep all device-specific logs and measurements out of Git.

    powershell -NoProfile -STA -File tests/desktop/Expansion.ps1
    powershell -NoProfile -STA -File tests/backup/Archives.ps1
    powershell -NoProfile -STA -File tests/backup/Transactions.ps1
    powershell -NoProfile -STA -File tests/backup/StorageBench.ps1
    powershell -NoProfile -STA -File tests/desktop/ExpansionScreens.ps1
    powershell -NoProfile -STA -File tests/desktop/ExpandedWorkflows.ps1
    powershell -NoProfile -STA -File tests/desktop/Access.ps1
    powershell -NoProfile -STA -File tests/browsers/BrowserMatrix.ps1 -Browser ABSOLUTE_PATH

Access requires Chrome and an interactive desktop. Run BrowserMatrix separately
for each approved executable. Verify setup, isolation, close, relock and metrics.
Use a disposable Windows test account and dedicated authenticators for enrollment.
Never register a credential on a personal account for automation.

Keep schema downgrades blocked, independent IDs for browser changes, the 168-hour
retention boundary, opt-in cleanup and encrypted backups. Exercise damaged,
truncated and canceled archives and each interrupted commit before changes ship.
Update app.manifest with BuildVersion.Number and run tools/Version.ps1. Preserve
the updater archive allowlist and production key. Use docs/PROFILE_GUIDE.md,
docs/EXPANSION_SECURITY.md and docs/EXPANSION.md for current limits and open checks.

## Scheduled backup and cross-account checks

Run tests/backup/ScheduleCases.ps1 and tests/maintenance/MaintenanceCases.ps1 in isolated Windows PowerShell STA processes. The hosted Windows workflow runs tests/desktop/ShortcutMove.ps1 on a disposable desktop and tests/backup/Transfer.ps1 between clean workers. Do not run the hosted-only harnesses on a personal desktop. The only transfer outputs belong under ignored artifacts/qualification-transfer/ and are synthetic sample.json and sample.tymra. Keep them out of the release artifact and expire the CI fixture after one day. Use artifacts/expansion/followup/ for local reports. Preserve authorization checks, the explicit credential choice, pending snapshots and verified retention evidence.

## Paired performance checks

Use tests/ComparePerformance.ps1 with -Before and -After pointing to known test
binaries. Do not use a live installation. It runs Windows PowerShell against a
separate synthetic portable store for each measurement. A hosted job checks out
the pinned pre-expansion source under ignored artifacts/benchmark-source/ and
writes aggregate CSV measurements only to artifacts/performance/. Never include
that checkout, its output or the performance CSVs in a release package. Read
docs/EXPANSION.md for the metric definitions and review thresholds before release.

## File placement and release delivery

Keep domain data models under src/ and adapters under src/Desktop/Services/ grouped by Backup, Browsers, Profiles, Protection and Proxy. Put additions to the test suite under the area in tests/README.md. Keep stable command entry points at tests/ root. Place versioned notes under docs/releases/, obsolete reports and images under docs/history/VERSION/ and current captures under docs/screens/. Keep notices in docs/ because both the installer and portable ZIP consume them.

Keep drafts and downloaded release checks in ignored artifacts/qualification-VERSION/ directories. Production verification uses tools/VerifyRelease.ps1 against a directory containing exactly four signed release assets. Recheck both draft and public downloads. The Pages delivery workflow accepts only a digest-checked browser distribution prepared by the private workspace. Never store a site checkout, permanent access token or published frontend sources in this Git tree.
