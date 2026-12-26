# Tymra release checklist

Use AGENTS.md for the Windows commands. Run the checklist on the reviewed commit.

- [ ] Verify the upstream identity, changes since the last stable tag, semantic version and CI.
- [ ] Check line limits, build, storage recovery, browser isolation, setup and UI automation.
- [ ] Install the package under a clean standard account and check repair, upgrades and uninstall.
- [ ] Stage the Windows binaries, checksums and notices. Download, compare and test the exact bytes.
- [ ] Publish the stable release, then verify the public tag, commit, files and download paths.

## Mandatory Website and Live Demo Synchronization

The agent publishing the release owns every step below. A green deployment or a file diff alone cannot close this checklist.

- [ ] Inspect the entire change set since the previous stable release. Run the newly released
      application. Review all new, modified, deprecated and removed features against the previous UI.
- [ ] Update landing content and manually synchronize the interactive demo. Include each new feature
      and remove retired features from both. Match components, dialogs, menus, workflows, layouts,
      colors, icons, design tokens, interactions, validation, errors, loading and empty states.
- [ ] Refresh screenshots, feature descriptions, requirements, installation instructions, FAQ,
      release documentation and links wherever affected.
- [ ] Use the release resolver to check the new version, installer, ZIP, file sizes, notes and
      checksums against the public GitHub response. Inspect the generated snapshot.
- [ ] Run the website tests and live demo regressions in WEBSITE_SYNC.md. Compare both themes,
      keyboard paths and responsive screens with the actual release.
- [ ] Update docs/WEBSITE_SYNC.md even if there are no visible changes. Explain why no UI changes
      were required and record the checks. Commit and push synchronization work.
- [ ] Wait for the official Pages workflow to complete. Dispatch it manually for suppressed
      release events or docs-only pushes. Open the production URL, verify the page, downloads,
      expanded demo and release parity. Fix mismatches and repeat until synchronized.
- [ ] Record the app and site commits, production URL, workflow result, test evidence, limitations
      and synchronization outcome in the final release report. Never trigger a new app release
      solely for synchronization. Keep the release task open while the website or demo is stale.

## Updater gate

- [ ] Follow [packaging and signing](UPDATES.md) and verify the pinned production key.
- [ ] Recheck both packages, hashes and signature from the draft against the build SHA.
- [ ] Test previous stable to candidate, installed and portable, repair, relocation,
      downgrade prevention, rollback, restart, uninstall and user data preservation.
- [ ] Verify website and demo parity including update notifications and failure states.

## Profile expansion gate

- [ ] Match the application manifest, assembly and product versions. Review candidate evidence in EXPANSION.md.
- [ ] Use a disposable copy to migrate twice and verify ownership, protection, startup pages, IDs, templates, tags and login markers.
- [ ] Run Transactions, Archives, Expansion, StorageBench, Access and BrowserMatrix. Confirm separate browser roots and shutdown on every supported family.
- [ ] Check physical Windows Hello and external FIDO2 registration, assertion, cancellation, recovery, timeout, session lock and loss of the only key.
- [ ] Exercise removable storage faults, interrupted restore, early confirmed purge, expiry and locked scheduled backups.
- [ ] Repeat packaged keyboard, screen reader, scaling, endurance and performance checks. Review exceptions and verify the private demo in both themes.
- [ ] Verify native notices, protected signing, exact downloaded bytes and manual stable-to-candidate upgrades on both distribution paths. Record failures explicitly.
