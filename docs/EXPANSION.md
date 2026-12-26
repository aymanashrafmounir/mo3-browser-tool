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

## 5–6. Profile access and shortcuts
- Added per-profile PIN and passkey policy, Windows WebAuthn integration, standard Argon2id PIN storage, expiring grants and shortcut forwarding. Native library verified via signed NuGet package 1.0.23, SHA-256 A0D6370AA78C7FC5B6C9E791CF74AAA9CDEF2788E3CA0A9B4C1DB43785EC1ECE.
- Real Firefox setup handoff and the corrected Workflows test passed. Smoke, Safety, Proxy, Recovery, Dialogs and WindowMotion passed after shortcut integration. Actual credential enrollment, hardware key signing, device loss and cross-account tests remain unverified.

## 7–9. Recycle Bin, Resource Monitor and Smart Cleanup
- Recycle data moves within the resolved storage root. A manifest records UTC expiration, the original ID, metadata and interruption state. Manual early erasure requires confirmation. The automatic path honors the 168-hour minimum.
- Process sampling joins root process identity and creation time. RAM currently reports summed working sets, not private bytes. Shared pages can overlap. Disk scans are separate and on demand.
- Analyzed cache paths are allowlisted per browser. Existing automatic deletion is disabled. 45 Expansion checks passed locally including retention boundaries, restoration, login marker preservation and removal of disposable cache.
- First pushed Windows validation at b3b20db passed. Later changes require new CI.

## 10–11. Encrypted local backups, restore and UI integration
- Single-file executable embeds verified libsodium. Versioned secretstream archives use fixed Argon2id parameters, fresh salts and stream headers, bounded compressed records, authenticated final record and readback before commit. Local scheduled passwords use DPAPI only on explicit opt-in. Partial jobs retain the last complete archive.
- Twelve archive assertions passed including damaged/truncated files, incorrect password, copy restore, unchanged original, opt-in proxy credentials and re-entry on restore.
- Rendered twenty views in light and dark in a disposable WPF host. Fixed capture to verify files, split browser/state labels, improved column titles. Full keyboard/UI coverage and hardware verification still outstanding.
