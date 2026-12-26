# Tymra engineering guide

Windows x64, WPF, C# 5 and Framework 4.8 MSBuild. No NuGet restore required.
Run from the repository root in Windows PowerShell with Python 3 available.

    python tools/check.py
    git diff --check
    ./Build.ps1
    ./Tymra.exe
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
