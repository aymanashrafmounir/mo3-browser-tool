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
