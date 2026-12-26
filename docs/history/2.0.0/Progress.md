# Profile expansion

See [current progress and acceptance evidence](../../EXPANSION.md).

# Tymra Windows qualification

Base 0abffb63a00ef9d066786d7805094b3081a524da plus uncommitted WPF V4.
Origin main, sole published tag v1.0.0, proposed 2.0.0. Admin access checked.
No original CI. Keep the existing WPF view models and virtualized grid, since the
WinForms implementation lacks the existing editor and test coverage. Existing MSBuild
and Framework 4.8 run here without an SDK. SDK migration remains unevaluated.

- Baseline build and Smoke / Chrome passed against disposable roots.
- Brand, dashboard, editor, chooser and package changes built.
- Performance budgets before comparison, through 1000 synthetic profiles:
  initial show under 3000 ms, p95 filter plus layout under 150 ms, working set under 350 MiB.
  Harness includes Windows PowerShell and excludes OS startup and display presentation.
- Next gates are full UI coverage, failure tests, clean Windows and upstream preflight.
  Do not rename, tag or publish before these gates pass.

- Local preview passed setup deferral, repair, uninstall, reinstall, Chrome isolation,
  sandboxed Chromium rendering, guarded deletion and archive checks. See QA.md.
- Open release blockers include search p95, complete visual and recovery evidence,
  synchronous storage and launch paths, deployment qualification and clean-account checks.
- Clean local clone passed packaging and safety. Hyper-V access denied. No repository self-hosted runners.

## 2.0.0 follow-up

- Windows Sandbox CLI provided a clean Windows desktop despite Hyper-V enumeration being unavailable.
  Verified install, deferral and managed setup under distinct non-admin accounts with Unicode paths.
- Replaced collection resets with row rebinding. 1000-profile p95 now 22 ms against 150 ms.
- Replaced external signature helper with Windows trust verification. Three consecutive compiled
  WPF lifecycle tests passed. All 46 workflow states captured. See QA.md for actual boundaries.
- Added staged installation recovery, metadata snapshots, read-only fallback, safety checks,
  batch cancellation, compare picker and accessibility improvements. See review branch for CI.

- Installed Chrome and Chromium paths passed UI Automation through real profile start,
  local reading, Stop, running-upgrade rejection, restart, repair, removal and reinstall.
  Windows high contrast and automation peer names checked. Four effective WPF DPIs passed.
- CI found a noncanonical legacy path. The normalization fix passed the Windows workflow.
  Final repository, staging and download checks are tracked in the release handoff.

- Preflight passed clean clone and Windows CI at f25431fa. Renamed the same repository
  (1512052547) in place and verified its original tag, visibility and branches.
