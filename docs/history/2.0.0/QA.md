# Tymra 2.0.0 qualification

Windows 11 Pro x64 build 26300, Framework release 534296, Chrome 159.0.8154.113.
Clean Windows Sandbox build 26100 used a new non-administrator account with a non-ASCII name.
Unsigned. The matrix records the exercised scope, not blanket certification of every fault variant.

## Tests

Run commands in AGENTS.md. Windows PowerShell STA drives named WPF controls in Smoke,
Dialogs and Workflows. Installed uses Windows UI Automation. Chrome builds a separate STA
harness, BrowserLifecycle.cs. The original PowerShell browser harness exited intermittently
with code 2. Three consecutive runs of the compiled harness succeeded. Package checks
both digests and the ZIP allowlist. Safety uses synthetic metadata and a junction with an
outside sentinel. Recovery simulates interrupted staging, exclusive access and metadata rollback.
Download uses a local HttpMessageHandler. Managed performs a real download, rejects a
modified tree and removes the managed files. No test reads personal Chrome history.

All 46 UI states were rendered from synthetic records. Device comparison images 14 and 20
stay local. Three physical display work areas were exercised. The 100/125/150/200 percent
WPF layout transforms were supplemented by Dpi.ps1, which sets the WPF visual root to
96, 120, 144 and 192 DPI, verifies the effective control DPI and measures the bounds
of each primary action. These tests do not change host display settings. Workflows passed
in Windows high contrast inside Sandbox after confirming SystemParameters.HighContrast.
UI Automation labels were checked programmatically. Live screen-reader speech was not tested.

## Performance

Separate processes, Performance.ps1 BINARY COUNT. Each pair compares the previous
preview with 2.0.0. First window show and layout p95 in ms for 20 alternating searches.
Memory in MiB including PowerShell. These measure synchronous layout, not frame presentation.

|Records|Show|Search p95|Working set|Handles|
|---|---|---|---|---|
|0|947 / 1078|1 / 1|141 / 140|804 / 803|
|5|928 / 1119|51 / 35|187 / 173|810 / 802|
|100|1007 / 1112|215 / 23|220 / 174|804 / 807|
|1000|1538 / 1688|219 / 22|235 / 178|820 / 809|

The 3000 ms startup, 150 ms filter and 350 MiB budgets passed.
Endurance.ps1 measured 1.87% of one core while idle, p95 scrolling of 59 ms and
796 to 799 handles across 20 editor cycles on 1,000 synthetic records.

## Evidence by case

|ID|Workflow|Suite|Observed coverage|Capture|
|---|---|---|---|---|
|01|Manage tags|Dialogs|Add and remove modes, case-insensitive union and unrelated tag preservation|[PNG](screens/01.png)|
|02|Organize folders|Dialogs|Repeat destination assignment preserved a single membership|[PNG](screens/02.png)|
|03|Delete confirmation|Dialogs|Cancel and safe default, live browser excluded, junction sentinel|[PNG](screens/03.png)|
|04|Edit notes|Workflows|Two-line edit from row menu persisted|[PNG](screens/04.png)|
|05|New folder|Dialogs|Trimmed folder creation|[PNG](screens/05.png)|
|06|Rename folder|Dialogs|Rename survived a catalog reload|[PNG](screens/06.png)|
|07|Validation error|Dialogs|Duplicate inline validation left Save disabled|[PNG](screens/07.png)|
|08|Create profile|Smoke / Workflows|Single profile summary at 1366×768|[PNG](screens/08.png)|
|09|Templates|Workflows|Active template picker|[PNG](screens/09.png)|
|10|Save template|Workflows|Saved template reopened from disk|[PNG](screens/10.png)|
|11|Batch preview|Smoke / Workflows|Six profiles with locked Arabic language and retry after interrupted metadata write|[PNG](screens/11.png)|
|12|Narrow settings|Smoke / Workflows|Narrow settings at 700×600|[PNG](screens/12.png)|
|13|Narrow preview|Smoke / Workflows|Selected preview at 700×600|[PNG](screens/13.png)|
|14|Compare specs|Workflows|Switched to draft five and returned to same preview index|Local only|
|15|Discard changes|Workflows|Keep editing retained draft name|[PNG](screens/15.png)|
|16|Edit profile|Dialogs|Edit view rendered with quantity hidden|[PNG](screens/16.png)|
|17|Copy profile|Dialogs|Fresh ID and no copied browser data directory|[PNG](screens/17.png)|
|18|Running and queued|Chrome|Two real sessions, queue position, cancel queued item|[PNG](screens/18.png)|
|19|Running|Chrome|Running filter, independent external closure, automatic cache removal|[PNG](screens/19.png)|
|20|Verification results|Chrome|Local result persisted, requested English verified, camera unrequested|Local only|
|21|Empty dashboard|Workflows|Fresh dashboard with deferred browser|[PNG](screens/21.png)|
|22|All profiles|Workflows|Real rows and selection|[PNG](screens/22.png)|
|23|Theme selector|Workflows|Open theme selector|[PNG](screens/23.png)|
|24|Light mode|Workflows|Light mode render|[PNG](screens/24.png)|
|25|System mode|Workflows|System mode render|[PNG](screens/25.png)|
|26|Collapsed sidebar|Workflows|Collapsed preference persisted|[PNG](screens/26.png)|
|27|Favorites|Workflows|Favorite filter returned exactly one row|[PNG](screens/27.png)|
|28|Folder|Workflows|Five Quick Profiles inherited Research|[PNG](screens/28.png)|
|29|Tag filter|Smoke / Workflows|Open tag picker and filter|[PNG](screens/29.png)|
|30|Search|Smoke / Workflows|Arabic, note and name queries. Hidden selections dropped|[PNG](screens/30.png)|
|31|No results|Workflows|Clear restored all five without resurrecting hidden selections|[PNG](screens/31.png)|
|32|Narrow window|Smoke / Workflows|700×500 overflow visible and sidebar collapsed|[PNG](screens/32.png)|
|33|Wide window|Workflows|1550×900 grid render|[PNG](screens/33.png)|
|34|Profile details|Workflows|Narrow details overlay|[PNG](screens/34.png)|
|35|Profile menu|Workflows|Context menu applied notes to the intended profile|[PNG](screens/35.png)|
|36|Columns|Workflows|Favorite column hidden and reset|[PNG](screens/36.png)|
|37|Bulk actions|Workflows|Two rows selected with eligibility counts|[PNG](screens/37.png)|
|38|Bulk menu|Workflows|Mixed favorites shown in bulk menu|[PNG](screens/38.png)|
|39|Folder menu|Workflows|Targeted folder menu|[PNG](screens/39.png)|
|40|Remove folder|Workflows|Removal preserved all five profiles and cleared template references|[PNG](screens/40.png)|
|41|Move to folder|Workflows|Same destination disabled and unrelated membership preserved on move|[PNG](screens/41.png)|
|42|IconChoice|Workflows|Icon glyph picker|[PNG](screens/42.png)|
|43|LanguageChoice|Workflows|Arabic Egypt label and stored code|[PNG](screens/43.png)|
|44|Quantity|Smoke / Workflows|Empty, zero, text, overflow, 100 and six-draft stepper|[PNG](screens/44.png)|
|45|SizeChoice|Workflows|Size picker with multiplication signs|[PNG](screens/45.png)|
|46|Status|Workflows|All four workflow labels changed without starting a process|[PNG](screens/46.png)|
|S01|Installed Chrome|Installed|Installed Chrome wizard, Start, loopback reading, Stop, repair and restart|—|
|S02|Multiple browsers|Safety|Canonical alias deduplication and stored path restoration. Multiple physical Chrome channels not installed|—|
|S03|Browse|Safety|Unrelated executable rejected. Unicode installed location exercised in Sandbox|—|
|S04|No Chrome|Installed|Windows Sandbox without system Chrome, defer and managed download|—|
|S05|Provenance|Managed|Chromium 162.0.8241.0 x64 snapshot 1782511, HTTPS and pinned archive and file-tree hashes|—|
|S06|Installation|Managed|Real 503 MB download, extraction, sandbox render, installed launch, local reading, Stop and restore|—|
|S07|Offline|Download|Controlled network fault, proxy 407, HTTP 429 and 404|—|
|S08|Storage|Download / Smoke|Low-space fixture, locked file and non-admin installation|—|
|S09|Cancel|Recovery / Download|Canceled token, persisted choice, interrupted staging, exclusive installer|—|
|S10|Failure|Managed / Recovery|Truncation, tampered tree rejection, sandbox failure regression and previous-build recovery|—|
|S11|Defer|Installed / Smoke|Deferred setup, Quick Profile, restart, disabled Start and available local cleanup|—|
|S12|Replacement|Safety|Missing configured path rejected during restore|—|
|S13|Switch|Safety|Compatibility guard rejected downgrade and cross-product reuse, accepted newer same family|—|
|S14|Maintenance|Managed|Real install and managed removal with outside sentinel. Updates require a fresh Tymra pin|—|
|S15|Legacy|Recovery|Legacy fixture rerun, invalid catalog rejection, verified snapshot and rollback|—|
