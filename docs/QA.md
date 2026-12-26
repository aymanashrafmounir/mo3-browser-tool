# Windows preview evidence

Windows 11 Pro 10.0.26300 x64, Framework release 534296, Chrome 159.0.8154.113,
Chromium 162.0.8241.0. Local, unsigned. Each row reports the tested subset only.
The original 46 PNGs stay outside Git. Match by ID. Captures use synthetic data.

## Reproduction

Run Build.ps1 and Package.ps1 per AGENTS.md. Run each named script from tests
using Windows PowerShell -NoProfile -STA -File. Smoke and Dialogs use WPF controls
and RenderTargetBitmap. Installed uses native UI Automation with the NSIS binary.
Package verifies digests, allowlisted files and reruns Smoke against the extracted EXE.
Managed downloads 503 MB. Chrome uses disposable user data. Safety uses a junction
and external sentinel. The installed test requires an unused installation and data path.

## Performance

Performance.ps1 BINARY COUNT in a separate process per row. First show and synchronous
UpdateLayout p95 in milliseconds over 20 alternating searches, working set in MiB,
handle count. Each pair is original WPF V4 / final preview on this computer.
These are single runs under variable contention, not cold boot or frame timing.

|Records|Show|Search p95|Working set|Handles|
|---|---|---|---|---|
|0|1763 / 947|1 / 1|138 / 141|809 / 804|
|5|1287 / 928|56 / 51|178 / 187|795 / 810|
|100|1456 / 1007|132 / 215|218 / 220|796 / 804|
|1000|1873 / 1538|255 / 219|234 / 235|806 / 820|

Search exceeded 150 ms at 100 and 1000. Reusing rows and applying a single collection
reset reduced repeated churn but did not consistently meet budget. Scrolling, idle CPU,
repeated-cycle leaks, multi-monitor, screen reader, high contrast and 125–200% DPI
qualification remain open. No clean VM, branch CI, signature or publication evidence.

## Acceptance matrix

|ID|Workflow|Evidence and remaining checks|Capture|
|---|---|---|---|
|01|Manage tags|Dialogs passed trimming, chips and union. Remove mode untested.|[PNG](screens/01.png)|
|02|Organize folders|Dialogs passed repeat assignment. Empty destination creation untested.|[PNG](screens/02.png)|
|03|Delete confirmation|Dialogs passed cancel and default. Chrome passed active exclusion. Race tests pending.|[PNG](screens/03.png)|
|04|Edit notes|Multiline and Ctrl+Enter implemented. Unsaved edits untested.|—|
|05|New folder|Dialogs passed trimmed creation. Keyboard-only path pending.|[PNG](screens/05.png)|
|06|Rename folder|Dialogs passed rename and persisted membership. Templates need coverage.|[PNG](screens/06.png)|
|07|Validation error|Dialogs passed duplicate rejection. Screen reader announcement unverified.|[PNG](screens/07.png)|
|08|Create profile|Smoke rendered the single summary and saved a batch. Full keyboard flow pending.|[PNG](screens/single.png)|
|09|Templates|Template replacement prompts on dirty input. Picker untested.|—|
|10|Save template|Name collision guard present. Reopen untested.|—|
|11|Batch preview|Smoke passed preview, language locks, 100 drafts and interrupted retry. Randomization untested.|[PNG](screens/editor.png)|
|12|Narrow settings|Smoke rendered at 700×600. Final-field keyboard check pending.|[PNG](screens/small-editor.png)|
|13|Narrow preview|Smoke rendered selected row. All focus states unverified.|[PNG](screens/preview.png)|
|14|Compare specs|Smoke passed comparison count. Dedicated draft switcher missing.|Local only|
|15|Discard changes|Dirty guard present. All navigation routes untested.|—|
|16|Edit profile|Dialogs rendered edit. Identity and restart tests pending.|[PNG](screens/16.png)|
|17|Copy profile|Dialogs passed separate ID and absent cloned data. Full copy flow pending.|[PNG](screens/17.png)|
|18|Running and queued|Chrome passed queue cancellation and two independent processes. Position missing.|—|
|19|Running|Chrome passed managed stop and cleanup. External close and timeout pending.|—|
|20|Verification results|Chrome passed local response. Differences and accessibility unverified.|—|
|21|Empty dashboard|Installed passed fresh deferred start. First-use layout needs visual proof.|—|
|22|All profiles|Smoke passed row selection. Mixed selection and inline editing incomplete.|[PNG](screens/dashboard.png)|
|23|Theme selector|Theme choices exercised without open menu capture.|—|
|24|Light mode|Smoke rendered light. Popup contrast pending.|[PNG](screens/light.png)|
|25|System mode|Smoke rendered System. Live OS transition untested.|[PNG](screens/system.png)|
|26|Collapsed sidebar|Responsive collapse implemented. Manual restore untested.|—|
|27|Favorites|Favorite controls and shortcut implemented. Last-row focus untested.|—|
|28|Folder|Smoke passed active view retention. Multiple folder removal untested.|—|
|29|Tag filter|Smoke passed tag filter. Long label handling untested.|—|
|30|Search|Smoke passed Arabic, notes and two of five results. Hidden selection needs more coverage.|[PNG](screens/narrow.png)|
|31|No results|Smoke passed empty results visibility. Clear action path untested.|—|
|32|Narrow window|Smoke rendered 700×500 with selected rows. Overflow incomplete.|[PNG](screens/narrow.png)|
|33|Wide window|Smoke rendered 1550×900. Reorder persistence untested.|[PNG](screens/wide.png)|
|34|Profile details|Details view present. Overlay and focus restoration incomplete.|—|
|35|Profile menu|Context-sensitive actions implemented. Invocation paths untested.|—|
|36|Columns|Smoke passed saved hidden column. Reorder and reset pending.|—|
|37|Bulk actions|Smoke rendered bulk bar. Full progress and retry pending.|[PNG](screens/narrow.png)|
|38|Bulk menu|Mixed favorites filtered. Eligibility explanations and retries incomplete.|—|
|39|Folder menu|Keyboard folder menu implemented. Monitor bounds unverified.|—|
|40|Remove folder|Affected count shown. Template cleanup untested.|—|
|41|Move to folder|Destination saved first. Same-folder guard and interruption untested.|—|
|42|IconChoice|Smoke rendered selected icon. Full picker and details pending.|[PNG](screens/single.png)|
|43|LanguageChoice|Smoke passed ar-EG selection and saved drafts. Browser locale assertion pending.|[PNG](screens/small-editor.png)|
|44|Quantity|Smoke passed empty, zero, overflow, text and upper bound. Paste event untested.|—|
|45|SizeChoice|Editor shows dimension warning. Monitor mismatch test pending.|—|
|46|Status|Safety passed Paused with closed runtime. All picker states untested.|—|
|S01|Installed Chrome|Chrome passed discovery, publisher validation and isolated launch. Wizard confirmation untested.|—|
|S02|Multiple browsers|Discovery deduplicates paths. Multiple real channels untested.|—|
|S03|Browse|Safety rejected renamed app. Picker cancellation and policy tests pending.|—|
|S04|No Chrome|Later exercised. No-browser environment pending.|—|
|S05|Provenance|Managed used real upstream Chromium. Snapshot maintenance and redistribution review pending.|—|
|S06|Installation|Managed passed pinned download and sandboxed local check. Crash-safe activation pending.|—|
|S07|Offline|Offline, proxy and rate limit scenarios untested.|—|
|S08|Storage|Space check present. Low disk and access denial untested.|—|
|S09|Cancel|Cancellation available. Crash staging recovery incomplete.|—|
|S10|Failure|Sandbox denial reproduced and fixed. Archive fault and rollback tests pending.|—|
|S11|Defer|Installed passed defer, Quick Profile and restart. Smoke passed disabled Start.|—|
|S12|Replacement|Launch revalidates. Browser replacement and recovery untested.|—|
|S13|Switch|Family and downgrade guards present. Switch tests pending.|—|
|S14|Maintenance|Managed passed extra-file rejection and removal with a profile sentinel. Repair and update query untested. Trusted automatic update path absent.|—|
|S15|Legacy|In-place root selector implemented. Legacy rollback and interrupted migration tests pending.|—|
