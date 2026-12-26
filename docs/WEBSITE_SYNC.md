# Website and live demo synchronization

The private Website checkout owns the implementation, deployment tooling and browser tests.
Keep this public record up to date for every stable release. See RELEASE_CHECKLIST.md.

- Last synchronized application and demo target v2.0.0, verified 2026-12-26.
- Application commit 2ffc563c2d31ff18847ef0f3ce89794ed6193e0f.
- Production [Tymra](https://tymra.aymanashraf.me/).
- Profiles, organization, templates, batch creation, browser setup and themes are simulated.
  The demo has no native access. No real browsers or profiles are launched.
- Prior verification covered both themes, release links, HTTPS and responsive layouts.
- The private development preview must be validated against each new stable release.
  Run the private test suite and publish from the private workspace, then verify the live site.
  Record the application SHA, demo version, date, tests, limitations and differences here.

## Development target · 2026-12-26

The private preview targets Windows 2.2.0 from desktop commit 5fa7a4fc44cc3eaa36f8d1dd295a06a699ec123f. Production still targets the stable release above. No deployment or release has been made for the candidate.

The sample dashboard covers five browsers, templates, startup lists, shortcuts, simulated authentication, resource estimates, cache preview, bin recovery and partial scheduled backup. Compared both themes with synthetic WPF captures and corrected action positions, field compatibility and authorization prompts. Desktop credentials, processes, native file prompts and backup transactions are simulated. Template fields, recovery options and grid behavior still differ. No claim of exhaustive interaction parity.

All six local Playwright suites and six resolver tests passed. The repeat covered 16 viewport/theme pairs, zero reported threshold differences and eight axe scans per pass. The GitHub metadata generator resolved the public stable assets. The private workflow checks the snapshot without deployment. Future release owners must refresh it, verify production and record the resulting deployment under the mandatory checklist.

## Backup preview follow-up

The private simulation now remembers schedule scope, keeps proxy credential sharing opt-in, models partial snapshots and retries, and protects the last complete sample. The Windows source is 0b7c6d9100cdbddcc3c73fb918a1928408e1ab47. The private feature branch passed hosted validation on push and manual dispatch. Neither workflow deployed content. A simulated backup does not create files or invoke Windows authentication.
