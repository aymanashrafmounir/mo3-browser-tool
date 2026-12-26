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
