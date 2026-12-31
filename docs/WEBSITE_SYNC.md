# Website and live demo synchronization

| Item | Verified value |
|---|---|
| Stable application and demo target | [v2.2.1](https://github.com/aymanashrafmounir/tymra/releases/tag/v2.2.1) |
| Application commit | `5bd75ed46fa1fd2a1621e54a1f5efe0c005feda4` |
| Browser files, unchanged since | `f5b2f9aa6ca2a273ce24e73381d437d013a80643` |
| Last synchronization | 2026-12-31 UTC |
| Production | [Tymra](https://tymra.aymanashraf.me/) |
| Pages | [Successful deployment](https://github.com/aymanashrafmounir/tymra/actions/runs/52877148660) |

## Automation verification · 2026-12-31

[Stable trigger rehearsal](https://github.com/aymanashrafmounir/tymra/actions/runs/52877123527) dispatched the [successful production run](https://github.com/aymanashrafmounir/tymra/actions/runs/52877148660) on main using the job token. This exercised the same dispatch step used for a stable publication, with the existing v2.2.1 release. No new release or tag was created.

The hosted validation passed line checks, release resolution, six browser suites, the 16 viewport/theme cases and eight axe scans before deploying. Loopback browser checks use the freshly verified snapshot for repeated API reads. Integration tests also simulate outages and future releases. Earlier failures in the visual stage blocked deployment as intended. The corrected suite waits for the active iframe, animation completion and a fresh demo generation after reset.

The Pages archive digest and all 36 files were checked independently. The archive contained only 35 public browser files and release.json. Live HTTPS verification matched all four release assets and checked 12 distinct destinations. A local replay of the scheduled comparison skipped identical content and detected a changed snapshot. The first actual scheduled event was not required for this rehearsal.

## 2.2.1 window fix and download refresh

The only desktop interaction change is native maximize behavior. The demo already sizes its expanded iframe to the dynamic viewport and keeps its footer outside the scrolling form. The review covered the WPF editor and its web counterpart. No new browser-visible controls or replacement marketing screenshots were needed.

The private browser test revision `1e0aaa0afa44b5c8e4ead85231783f174062dfbb` now checks both Create and Cancel for full visibility before submitting. The previous private hosted job could not start due to an account billing restriction. Seven resolver tests ran locally. All six Playwright suites passed against production after the refresh. The 16 viewport/theme comparisons and eight axe scans passed. The expanded demo uses synthetic data exclusively.

The Pages job verified the content digest of all 35 unchanged browser files against the private checkout, then regenerated release.json from the latest stable release. Production verification confirmed HTTPS, all 12 link destinations, both installer buttons, the portable link, notes, checksums and detached signature. GitHub reported 684578 bytes for the installer and 601501 for the portable archive. Repeat the full private distribution workflow whenever browser files change.

## Coverage and differences

The 2.2.0 Windows run produced 20 captures across two themes. The review compared the dashboard layout and key workflows with the interactive demo. The web version models the dashboard, filters, columns, multi-selection, queues, profile editor, folders, templates, batch preview, startup pages and browser compatibility. It includes proxy samples, shortcut actions, profile protection, resource monitoring, cleanup, the seven-day recycle bin, scheduled backups, pending retries, recovery and update dialogs. The landing page describes the five browsers, Firefox limitations, storage, upgrade options and detached checksum signature.

The demo runs in memory with sample data. Native file pickers, process measurements, Windows authentication, browser launches, proxy tests, disk operations, credentials, scheduling and installation are simulations. The example update is illustrative. Responsive layout, template fields, recovery prompts, font rendering and table resizing still differ from WPF. Real credentials, enrollment, disk recovery and operating-system permissions cannot be tested through the demo.

## Earlier 2.2.0 verification

- Production and the [Pages entry point](https://aymanashrafmounir.github.io/tymra/) reached the HTTPS custom domain with valid TLS and HTTP 200. All 36 deployed files matched the reviewed distribution after text line-ending normalization and JSON comparison.
- The live API, fallback snapshot, two installer links, portable link, release notes, checksums and signature matched the published release. Both package sizes agreed with GitHub. All 12 distinct link destinations checked were reachable.
- Seven release resolver tests passed. Six Playwright suites passed on production, including keyboard interaction, sample data, expansion and reset, proxy and updater workflows, failure handling, future releases, missing files, rate limits and offline fallback.
- The production comparison covered 568×320, 667×375, 375×812, 390×844, 768×1024, 1366×768, 1440×900 and 1920×1080 in dark and light modes. All 16 comparisons passed. The largest mean pixel difference from local rendering was 0.105 on a 255-point scale. Eight axe scans of the landing page and dashboard at 375 and 1440 pixels reported no violations under the tested rules. No browser errors were reported in the visual pass.
- On this machine the median of 16 Chrome reload measurements was 158 ms for largest contentful paint and 199 ms for page load. Recorded layout shift was zero. These are local lab results. They do not establish field performance or full screen-reader coverage.

## Automatic website checks and deployment

The [stable-release trigger](https://github.com/aymanashrafmounir/tymra/actions/workflows/site-release.yml) requests [Website CI and Pages](https://github.com/aymanashrafmounir/tymra/actions/workflows/pages.yml) on main for stable publication. Drafts and prereleases do not select a download. The build always resolves the repository's current latest stable release, even when an older tag was edited or republished.

- The public project uses standard Linux runners. Only main can access the website-source environment. A read-only deploy key fetches the private default branch into runner temporary storage. Remove the key file before running validation and keep private output off public logs.
- The private suite checks line limits, release resolution, browser workflows, accessibility and responsive layouts. The build compares the generated snapshot with GitHub and exports tracked public assets plus release.json only. A separate deployment job checks the current tag again and verifies the HTTPS site after publishing.
- Scheduled checks every three hours pick up private main changes and missed events, including releases published using the workflow token. They skip publishing when live bytes match. GitHub can delay scheduled runs and suspend schedules after prolonged inactivity.
- A future automated release job using GITHUB_TOKEN should explicitly run `gh workflow run pages.yml --ref main --repo aymanashrafmounir/tymra` after successful stable publication, with actions write permission on the dispatch job only. This avoids waiting for the next scheduled check.
- If verification fails, inspect the public job stage and reproduce failures privately. Correct the source on the responsible branch and rerun the workflow. Never publish a second app release just to retry deployment. Keep the private repository private, use standard public-project runners and do not enable paid overages.

Automation updates downloads and runs the tests. Each release owner still reviews changes, manually updates the demo and documentation where required, and verifies production.

For every stable release, complete the [release checklist](RELEASE_CHECKLIST.md) and update this record.

[Windows and package verification](releases/2.2.1-verification.md) · [Release notes](releases/2.2.1.md)
