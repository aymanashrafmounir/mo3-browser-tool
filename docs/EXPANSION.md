# Profile expansion qualification
Starting desktop 823b7c97277fb8d62736148e59a4b71d577a9881, site 0d91f19ffa09602cf1bd26f59107b77b5463118d, stable v2.0.0. Work on feature/profile-expansion. No public release or replacement of the personal installation.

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
- Added per-profile PIN and passkey policy, Windows WebAuthn integration, standard Argon2id PIN storage, expiring grants and shortcut forwarding. Native library verified via signed NuGet package 1.0.23, package SHA-256 A0D6370AA78C7FC5B6C9E791CF74AAA9CDEF2788E3CA0A9B4C1DB43785EC1ECE.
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

## 12. Regression and performance · 2026-12-26

Candidate Windows source 5fa7a4fc44cc3eaa36f8d1dd295a06a699ec123f. [Windows run](https://github.com/aymanashrafmounir/tymra/actions/runs/52008769895) passed qualification and both independent installed-browser jobs. Signing was skipped on the feature branch. The documentation and additional WPF interaction test follow this build. All profile fixtures were disposable.

### Counted local acceptance runs

The inventory below counts each named suite once at its last outcome. The first two rows use one Windows PowerShell invocation per suite or per browser. Nested assertions, repeat captures, performance samples and CI reruns do not inflate the totals.

| Group | Passed | Failed | Skipped | Blocked | Not run |
|---|---:|---:|---:|---:|---:|
| Windows suite list below | 18 | 0 | 0 | 0 | 0 |
| BrowserMatrix on five executable paths | 5 | 0 | 0 | 0 | 0 |
| Package and real proxy harness | 2 | 0 | 0 | 0 | 0 |
| Private site Playwright suites | 6 | 0 | 0 | 0 | 0 |
| Release resolver unit cases | 6 | 0 | 0 | 0 | 0 |
| Additional manual qualification groups listed below | 0 | 0 | 0 | 4 | 4 |
| Total in this inventory | 37 | 0 | 0 | 4 | 4 |

Windows suites were Expansion, Archives, Transactions, StorageBench, Safety, Recovery, Dialogs, Dpi, WindowMotion, Smoke, Workflows, Proxy, Chrome, UpdateGuards, Access, ExpansionScreens, Download and ExpandedWorkflows. The first two contain 62 and 22 checks respectively. Transactions replayed recovery twice at each of five write boundaries and simulated interrupted bin moves and protected expiry. ExpandedWorkflows interacted with the WPF editor, page ordering, monitor scan/filter, cleanup preview, invalid PIN and bin restore. The proxy harness exercised eight modes on each of Chrome and managed Chromium using synthetic infrastructure. The browser matrix verified two separate data roots, local probes, different PIDs, three resource samples, and closing the first while the second remained.

Additional evidence outside this count includes Managed download, signed test-key upgrade/restart with disposable installation identity, repair, interrupted installation, downgrade blocking, legacy upgrade and uninstall. These local runs preceded the final manifest-only version correction. CI repeated the installation and upgrade checks on the corrected build. No production key was used locally.

Blocked manual groups require dedicated test equipment or accounts. They cover platform credential enrollment and assertion, a separate external FIDO2 key and loss scenarios, physical multi-monitor and mixed-scale accessibility hardware, and physical drive removal or power-loss testing. Platform availability was detected without enrolling a personal credential.

Unexecuted manual groups cover real Windows lock and cross-account recovery, exhaustive keyboard and screen-reader navigation across every dialog, full-duration daily/weekly schedule observation and the entire browser-specific policy and proxy matrix beyond the tested combinations. Synthetic clock checks, schedule retention tests and dashboard/editor scaling checks do not establish those results. Production signing, public release and deployment are expressly outside this run.

### Feature status

| Feature | Implemented | Unit | Integration | E2E | Performance | Status |
|---|---|---|---|---|---|---|
| Browser families | Yes | Safety | Browser validation | Five real pairs | Sampled below | Further policy checks open |
| Startup pages | Yes | URL and order | Editor save | WPF and demo paths | Batch included | Session restore matrix open |
| Templates | Yes | Numbering, export privacy | Presets and import | Workflows and demo | Batch included | No extension provisioning |
| Protection | Yes | Five policies and salted hash | Negative PIN and DPAPI | Real PIN and shortcut | KDF included in archives | Hardware blocked |
| Shortcuts | Yes | Arguments and target | Second-instance pipe | Launch after rename, cancel, failed and valid PIN | No separate launch budget | Moved links need more device checks |
| Recycle Bin | Yes | UTC boundaries | Recovery and conflicts | WPF selected restore | Timed ten moves and restores | Physical interruption open |
| Resource Monitor | Yes | Ownership checks | Three real samples per family | Filter and disk scan | Process table below | Estimates, shared pages can overlap |
| Smart Cleanup | Yes | Cache allowlist and markers | Reparse rejection, scan | WPF preview, service cleanup | Timed ten profiles | Long-term scheduling open |
| Encrypted backup | Yes | Wrong secret and damage | Copies, replacement, opt-in proxy, retention | Service round trip, simulated browser UI | Timed ten profiles | Physical media faults open |

### Performance comparison

The baseline was a single run. After values use the median of three runs of Performance.ps1 from the packaged application at b3a9c81, before aligning the manifest and notices. The application logic is identical. Each process includes Windows PowerShell. Show excludes actual browser launch. Search includes layout over twenty changes per run. Differences are descriptive only. The existing budget applies through 1,000 records.

| Metric | Before | After | Difference | Result |
|---|---:|---:|---:|---|
| Show ms, 10 | 3379 | 1556 | -1823 | Under 3000 |
| Show ms, 100 | 1964 | 1401 | -563 | Under 3000 |
| Show ms, 500 | 2131 | 1413 | -718 | Under 3000 |
| Show ms, 1000 | 2282 | 1550 | -732 | Under 3000 |
| Show ms, 5000 | 5168 | 3678 | -1490 | Stress only |
| Search p95 ms, 10 / 100 / 500 | 91 / 28 / 19 | 71 / 22 / 10 | -20 / -6 / -9 | Under 150 |
| Search p95 ms, 1000 / 5000 | 18 / 75 | 21 / 65 | +3 / -10 | 1000 within budget |
| Working set MiB, 10 / 100 / 500 | 174 / 170 / 166 | 193 / 174 / 170 | +19 / +4 / +4 | Under 350 |
| Working set MiB, 1000 / 5000 | 187 / 146 | 173 / 149 | -14 / +3 | 1000 within budget |
| Idle one-core percent | 98.59 | 0.62 | -97.97 pp | Noisy baseline |
| Scroll p95 ms, 1000 | 146 | 73 | -73 | Range 49–130 on repeat |

Endurance handle pairs were 833→835, 798→825, 808→812 across twenty editor cycles each. CPU and scroll were variable during concurrent checks. These short observations cannot certify long-duration performance.

StorageBench used ten synthetic profiles each with 1 MiB of data and 1 MiB of cache. Generate and commit took 270 ms, scan 60 ms, encrypted save including readback 1239 ms, inspection 226 ms, copy restore 801 ms, cleanup 4593 ms, recycle 8099 ms and bin restore 4688 ms. The harness compared the original payload hashes and checked cache exclusion. Ownership checks are repeated before destructive operations.

| Real browser | Two trees, process counts | Three elapsed samples in ms | Test host CPU ms across samples |
|---|---|---|---:|
| Chrome | 29 / 26 | 1506, 573, 669 | 265.625 |
| Chromium | 12 / 11 | 465, 422, 461 | 156.25 |
| Edge | 18 / 18 | 542, 536, 464 | 250 |
| Brave | 8 / 7 | 867, 684, 534 | 187.5 |
| Firefox | 10 / 10 | 385, 392, 321 | 156.25 |

### Issue review

| Observation | Cause and handling | Verification |
|---|---|---|
| Menu regression and early WPF process exits | Index-based action lookup and missing dispatcher context after asynchronous saves. Select commands by label and await completion. | Smoke and Workflows passed again. |
| Firefox probe lost its root | The launcher handed off to another process. Resolve the actual isolated root before checking it. | Real Firefox probe and two-profile test passed. |
| Chrome samples initially took 3180–4883 ms | Enumerating modules and counters per process was costly. Use one read-only WMI snapshot and parent identity checks. | All five matrix runs completed. |
| Edge and Chrome could outlive the first close request | Extension windows and process exit can lag. Keep visible close guidance and never terminate unrelated browsers. Chrome and Access hit local shutdown deadlines during overlapping QA. Exact cause of both delays is unconfirmed. | Same package and deadlines passed on separate reruns. CI installed and protected shortcut checks passed. |
| Restore metadata and grant changes during work | Bind the recovery journal to account and location, verify previous metadata, and recheck grants at commit. | Untrusted journal rejected. Five interruption points recovered twice. |
| Conflicting version in Windows manifest | Assembly and application identity were maintained separately. Check both before packaging. | Corrected to 2.2.0.0 and rebuilt both packages. |
| Demo mismatch | Tag order, proxy position, Firefox-only controls and repeated confirmation differed from WPF. | Updated the private simulation. Browser regressions repeated. |

## 13. Documentation and website

See [guide and browser matrix](PROFILE_GUIDE.md), [engineering and security review](EXPANSION_SECURITY.md), [website status](WEBSITE_SYNC.md), [release gates](RELEASE_CHECKLIST.md) and [synthetic screens](screens/expansion/). Twenty captures cover ten desktop views in dark and light modes. The private simulation is a development preview. It has no native permissions. The stable resolver returned v2.0.0. All six web suites passed, including 16 responsive scenarios and eight axe page/frame checks per visual pass. Repeat mean pixel differences were 0.000 for the tested captures. Local repeat load ranged from 60.5 to 986.7 ms with CLS 0. No public deployment was performed.

## 14. Earlier candidate handoff · superseded by the follow-up below

NSIS 3.13 and Framework 4.8 produced the following local artifacts. Both digests matched. The extracted executable matched the build and passed the portable smoke test. These are local bytes. CI-built packages can differ. No production signature, tag, draft, release, daily installation change or publication was performed.

| File | SHA-256 |
|---|---|
| Tymra-Setup-2.2.0-win-x64.exe | 13CF3A110AE023998B204E1B85494790355AD268153EEF2033A2068CF5947B0D |
| Tymra-Portable-2.2.0-win-x64.zip | 6D8B28492DA9B5C5F1E80CF5304D6A468DD87085D7779061BBAAF71357EBD18B |

Candidate status is pending device and manual qualification. Keep the production release gated.

## Follow-up qualification · 2026-12-26

Current application source **0b7c6d9100cdbddcc3c73fb918a1928408e1ab47**. The following documentation-only commit supplies this record. Use the [Windows workflow](https://github.com/aymanashrafmounir/tymra/actions/workflows/windows.yml?query=branch%3Afeature%2Fprofile-expansion) for its exact final status. The previous [schedule and transfer run](https://github.com/aymanashrafmounir/tymra/actions/runs/52013167021) and [Edge qualification run](https://github.com/aymanashrafmounir/tymra/actions/runs/52013476228) passed without production signing. All new data was synthetic.

| Additional suite | Outcome | Evidence |
|---|---|---|
| ScheduleCases | Passed | 23 checks including daily and weekly boundaries, saved controls, pending counts, completing a partial run, a simulated Windows session lock and rejection of changes to the authorized data selection |
| MaintenanceCases | Passed | Seven WPF maintenance cases including off by default, exact and exceeded thresholds, weekly due and not due, before and after close. Every case retained the locked cache and both login markers. |
| ShortcutMove | Passed | Repaired a link targeting a relocated copy in a disposable Windows account. Verified rename, missing link recreation and refusal to remove or replace a modified link. |
| Transfer | Passed | A hosted worker produced the sample. Two different fresh Windows workers restored the encrypted data and refused the original account's schedule secret. Counted once. |
| Brave proxy | Passed locally | Eight modes using two synthetic profiles. The test confirms the close-tabs prompt only on its own verified temporary browser roots. |
| Edge proxy | Passed on hosted Windows | Eight modes. Local HTTP reached its two intended endpoints but local teardown timed out. A clean worker completed the full sequence. The local timing issue is still a limitation. |

**Cumulative inventory** counts each suite at its last outcome across the candidate builds. The previous 37 plus six new qualifications give 43 passing entries. No remaining failing or skipped entries in that inventory. The four hardware groups remain blocked. Four larger manual groups still need full coverage. Cross-runner restoration, the simulated Windows event and timer-boundary tests reduce those gaps but do not exercise a real workstation lock, physical I/O failures, actual waits of a week or every managed browser policy. The production signing job intentionally stays outside these counts.

### Changes verified

- Reopening a saved schedule previously lost the original subset and category choices. The dialog now restores them. Proxy login consent must be renewed on save. Current-user DPAPI binds the password to the selected policy and destination. A separate protected record binds each rotating archive to its path and digest. Pre-change schedules stay paused until reviewed and saved again.
- A duplicate shortcut during browser startup could raise a blocking window error. The application now waits briefly for a window, checks ownership, current grant and active request again, and reports unavailable windows in the status area. The test observes a real second-request acknowledgment and reads the committed metadata without locking out replacement. Two consecutive local Access runs passed after the correction.
- The updated private demo includes saved schedule scope, retention, backup estimates, partial backup completion and reauthorization. Existing stable download links are unchanged.
- No published release changed. Keep the user installation separate. This candidate still requires real authenticator, accessibility and fault qualification before production approval.

### Final scope check · 2026-12-27

The disabled profile list in the dark theme could render light text on white. The list now remains readable and selectable. A specific row clears All, and All clears the old subset. Two new WPF checks and dark and light renders verified the behavior. The private simulator mirrors these selection transitions.

A concurrent rerun during rebuilding and visual verification measured first show of 2,840 / 3,059 / 2,532 / 3,488 / 5,738 ms for 10 / 100 / 500 / 1,000 / 5,000 profiles. Ten-profile search p95 was 295 ms. The 100 and 1,000 startup samples also exceeded their targets. Keep these individual results separate from the earlier three-run medians and repeat on an idle machine before production sign-off.

### Historical unsigned development build

These hashes identify the earlier local test packages only. Verify official downloads with the signed checksums attached to their release.

| Artifact | SHA-256 |
|---|---|
| Tymra-Setup-2.2.0-win-x64.exe | DF2BB17B0FCABB0FEA34748A108AF1C13438168ED73D0F1A4EA8255B9EB7099D |
| Tymra-Portable-2.2.0-win-x64.zip | 621CA7332354E5D0E58E389C20DB052D5D2E8310131490E1BD1DE02EFB624541 |
| Extracted Tymra.exe | F0B99BE93336579DB3FBBFA24452279698DCA1AC9A4292C7152F21A60D79EF78 |

Package tests verified the updater allowlist, hashes, binary match and portable smoke test. Local packages are unsigned.

## Reproducible paired measurement

The Windows performance jobs compare pre-expansion source 823b7c97277fb8d62736148e59a4b71d577a9881 with the checked-out candidate. Each profile count has three pairs with alternating order. The standard group covers 10, 100 and 500 profiles. The large group covers 1,000 and 5,000. Compare values for a given size on the same worker. Download the two performance artifacts for samples.csv and medians.csv. The jobs report warnings for time or memory targets. Always review the values even if the jobs finish successfully.

All times are elapsed milliseconds. Show is the first window in a fresh process after profile creation, including assembly load, catalog construction and layout. It does not simulate a cold Windows boot. Render is the initial window construction and layout portion. Warm closes and rebuilds the window and catalog in the same process. Search is p95 over 20 alternating query changes, including layout. Filter is the median over seven transitions between Favorites and All. Sort is the median of seven alternating name sorts of the WPF collection view. MiB and Handles include the test host at the end of the search pass. OS-level presentation and opening an actual browser are measured separately.

The local machine reached full CPU utilization during the follow-up. A single interleaved 2.1.0 / 2.2.0 run on this host reported 1,000-profile first show of 3,419 / 3,107 ms and search p95 of 120 / 26 ms. At ten profiles the same comparison reported 2,635 / 3,971 ms and 193 / 426 ms. Avoid inferring a general speedup from this host. Keep the previous three-run and concurrent results as separate observations.
