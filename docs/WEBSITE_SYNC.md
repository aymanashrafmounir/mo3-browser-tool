# Website and live demo synchronization

| Item | Verified value |
|---|---|
| Stable application and demo target | [v2.2.1](https://github.com/aymanashrafmounir/tymra/releases/tag/v2.2.1) |
| Application commit | `5bd75ed46fa1fd2a1621e54a1f5efe0c005feda4` |
| Browser files, unchanged since | `f5b2f9aa6ca2a273ce24e73381d437d013a80643` |
| Last synchronization | 2026-12-31 UTC |
| Production | [Tymra](https://tymra.aymanashraf.me/) |
| Pages | [Successful deployment](https://github.com/aymanashrafmounir/tymra/actions/runs/52874990284) |

## 2.2.1 window fix and download refresh

The only desktop interaction change is native maximize behavior. The demo already sizes its expanded iframe to the dynamic viewport and keeps its footer outside the scrolling form. The review covered the WPF editor and its web counterpart. No new browser-visible controls or replacement marketing screenshots were needed.

The private browser test revision `1e0aaa0afa44b5c8e4ead85231783f174062dfbb` now checks both Create and Cancel for full visibility before submitting. The private hosted job could not start due to an account billing restriction. Seven resolver tests ran locally. All six Playwright suites passed against production after the refresh. The 16 viewport/theme comparisons and eight axe scans passed. The expanded demo uses synthetic data exclusively.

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

## Future releases

The private website repository owns the source, browser tests and deployment instructions. Serve only its public distribution. The in-page resolver requests the latest stable release from GitHub first. Scheduled private checks refresh a snapshot artifact. Deployment requires a separate reviewed handoff.

For each future stable release follow [the checklist](RELEASE_CHECKLIST.md) and update this document, including when the application has no visible changes. Verify the new desktop binary, manually synchronize the demo and site, verify the production distribution and record all remaining differences. Do not tag an application build for documentation or website-only updates.

[Windows and package verification](releases/2.2.1-verification.md) · [Release notes](releases/2.2.1.md)
