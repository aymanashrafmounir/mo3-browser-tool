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
