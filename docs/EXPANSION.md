# Profile expansion qualification
Starting desktop 823b7c9, site 0d91f19, stable v2.0.0. Work on feature/profile-expansion. No public release or replacement of the personal installation.

## 1. Baseline
Synthetic Performance.ps1 in isolated Windows PowerShell processes. First show ms, search layout p95 ms, working set MiB and handles. A single run, not an estimate of real browser startup.

| Profiles | Show | Search | RAM | Handles |
|---|---:|---:|---:|---:|
|10|3379|91|174|832|
|100|1964|28|170|832|
|500|2131|19|166|825|
|1000|2282|18|187|832|
|5000|5168|75|146|825|

First 10-record sample exceeded 3000 ms. Endurance idle 98.59% of one core, scrolling 146 ms, handles 851 to 854. Investigate before qualification. Build and line checks passed. Audited settings, fixed catalog cap, session ownership, publisher checks, update and package shape. Keep the five-file ZIP and current update trust. Integrate window motion without dropping registration or update startup.

## 2–4. Storage, browser adapters and reusable configurations
- Initial schema backup, startup pages, per-profile browser binding, templates and editor integration on the feature branch. Default cache deletion removed. Portable test startup now uses portable.flag to isolate profiles.location.
- Window motion including actual maximized startup passed. Smoke, Safety, Recovery, Dialogs passed on intermediate builds. Chrome lifecycle passed. Workflows failed its index-based Notes selection after menu expansion. Updated it to select by command. Retest pending.
- Real isolated Chrome, Edge and Brave setup probes passed after suppressing extensions during setup. Firefox returned a launcher process. Rechecking process ownership after handoff.
