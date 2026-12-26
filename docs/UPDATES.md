# Desktop updates and packaging

The source for the next release is BuildVersion.Number in src/Desktop/AssemblyInfo.cs.
Use three decimal components without leading zeroes. Keep Desktop/app.manifest at the same
version with a trailing .0. tools/Version.ps1 checks both. The detached manifest signature
covers the package checksums. Windows Authenticode signing is separate. The first updater-enabled build
requires manual installation. Versions before it have no polling code.

UpdatePanel starts eight seconds after the shell opens. UpdateFeed uses the official
latest stable GitHub release, a six-hour cache under LocalAppData/TymraUpdates keyed
by directory and install type, and an explicit manual refresh. Release notes are plain
text supplied by GitHub. Only Update fetches the package and signed checksums.
The signed bytes bind both exact filenames (including version) and SHA-256 hashes.
The release notes are not signed. No service or Chromium updater is involved.

Restart requires a closed editor and stopped sessions. Only the Closed event launches
a temporary copy of the running executable. It waits for the parent, checks the existing
binary, verifies the pending package under a lock, then stages the five-entry ZIP or
runs NSIS silently. Setup extracts to its plugin directory and invokes the new binary
to handle discovery, confirmation, replacement and per-user registration.
Only distribution filenames are reserved. Keep personal files outside those names.
The portable marker and profile storage remain in place. No data migration occurs.

Replacement journals original hashes protected by Windows DPAPI under .tymra-rollback.
A caught replacement failure restores old files. After an interruption retain the
journal and retry the same package under the same Windows account. Preserve an
incomplete backup separately if there is no journal. Do not delete profile folders.
Recovery does not cover failure after the new process starts. A relocated install
can be opened once to repair registration. If detection fails use Locate in Setup.

## Signing and release procedure

1. The existing production pin is RSA 4096. Keep it unchanged for routine releases.
   The release-signing environment restricts jobs to main and requires owner approval.
   Use the remaining key setup instructions only for initial provisioning or planned rotation.
   Generate a dedicated RSA 3072-bit or stronger signing key in an isolated trusted
   environment. Store its private XML export in the protected GitHub environment
   release-signing as TYMRA_SIGNING_KEY. Require trusted main and reviewer approval.
   Keep an encrypted offline backup. Never log the export or store it in the repo.
   Pin only the matching public ToXmlString(false) value in UpdateTrust.cs before
   shipping the first client. Empty trust fails closed. Keep the key stable across
   releases. A key change requires planning a bridge release with the old key.
2. Change BuildVersion.Number, review all changes, merge to main and qualify the SHA.
   Run Build.ps1, Package.ps1 with NSIS 3.13, tests/Package.ps1 and tests/updates/Upgrade.ps1
   with the absolute compiler path. Run the complete clean-account acceptance matrix.
   The upgrade harness uses isolated registration, synthetic data and disposable keys.
3. Dispatch Windows on main. Approve signing only after confirming the exact SHA and
   clean job results. Download signed-tymra from that run. In a clean directory verify
   the two checksums, the detached RSA PKCS#1 SHA-256 signature over the exact
   SHA256SUMS.txt bytes and assembly, installer and archive versions.
4. With explicit publication authorization, set $version from tools/Version.ps1 and
   $sha to the full qualified commit. Stage all four files in a private draft.

       gh release create "v$version" ./signed-tymra/* --draft --target $sha --generate-notes
       gh release download "v$version" --dir ./verify

5. Reverify all downloaded bytes and signature. Test the previous published version,
   custom and moved installation, portable update, rollback and preservation. Complete
   RELEASE_CHECKLIST.md before publishing with gh release edit "v$version" --draft=false.
   Never replace public assets. Verify the API and finish WEBSITE_SYNC.md including Pages.

## Verify downloaded assets

Run ./tools/VerifyRelease.ps1 -Directory PATH with exactly the installer, portable ZIP,
SHA256SUMS.txt and SHA256SUMS.txt.sig from the same release. Run it from the trusted
checkout matching the release tag. The script checks the pinned public key, both digests,
the installer metadata, portable assembly version, five-entry allowlist and component notices.
Keep the four downloaded files separate from locally built packages.
