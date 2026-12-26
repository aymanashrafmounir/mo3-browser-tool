# Profile expansion engineering and data safety review

Scope covers schema 2, application access control, lifecycle, local backup and updates. This is an implementation review with synthetic validation. Device checks, adversarial review and production signing remain separate gates.

## Ownership and data flow

The WPF shell and ToolWindow dialogs collect input and present status. ProfileEditorViewModel validates batches and drives creation. Sessions coordinates launch eligibility, cancellation, grants and polling. BrowserAdapter and BrowserChoice validate executables and construct product-specific arguments. ProcessScan identifies root command lines within the Windows session. ResourceSampler takes a separate read-only snapshot. It joins roots by both profile path and PID and follows same-executable ancestors with plausible creation times. Samples use elapsed monotonic time. Shared or inaccessible processes may distort estimates.

A profile ID is the 32-digit GUID directory name. Profile stores name.txt, UserData, Cache and optional protected proxy data. Organization records browser binding, preferences, templates, guards and organization under that ID. A local directory pointer is reviewed separately. Neither the setup program nor startup redirects a personal browser's normal default profile. Never run an old manager against an upgraded store.

| Event | Safety check | Recovery |
|---|---|---|
| First schema write | Managed browsers closed, copy original catalog, compare hashes, validate staged metadata | Retain pre-v2 copy and previous revision. A mismatch blocks writes. |
| Moved to bin | Validate paths, ownership, closed state and ID. Persist manifest before same-store move. | Startup reconciles a completed move or an interrupted restoration. A collision blocks replacement. |
| Manual purge | Confirm in the UI and recheck each grant. Inspect tree for redirects and processes. | Purge is irreversible. An interrupted confirmed purge can resume. |
| Expiry | Validate deletion time and the full 168-hour interval. Review at startup and every 15 minutes. | A system clock change can affect when an item becomes due. Keep independent backups. |
| Smart Cleanup | Known categories only. Recheck paths, changed files, running state and eligibility. | Report measured bytes and unavailable files. Files already removed are not recoverable through Undo. |
| Restore | Inspect, stage within the storage root, check identities and names, validate every path and verify the final record. | The current account protects the journal with DPAPI bound to the path. Verify the previous catalog digest before rollback. Retain originals until verification and the committed marker. |
| Program update | Check target and manifest signature, then recheck both package digests. | The installation rollback journal is independent of profile recovery. See [updater procedure](UPDATES.md). |

## Access and secret handling

- AccessGate enforces no lock, PIN, key, either and both modes. Grants expire, are revoked when a session closes, and are cleared on Windows session lock. An in-flight challenge cannot renew a revoked grant. The shortcut listener accepts only profile GUIDs in a pipe scoped to Windows user and store. The application refuses conflicting or modified tracked shortcuts.
- PIN and single-use PIN recovery hashes use libsodium Argon2id with independent salts, 64 MiB and three passes. Failed attempts introduce increasing delays up to 15 minutes. No master override. The recovery code cannot replace a required passkey. Store any code separately from the profile.
- Windows WebAuthn requests user verification. Registration is followed by an assertion. Verification checks the relying party, presence and verification flags, credential ID and signature over authenticator data plus the hash of new challenge-bearing client data. This build accepts the supported ES256 encoding. Platform availability detection and policy combinations have been exercised. Successful physical enrollment, assertion, key loss and hardware interoperability remain unverified.
- The application controls its own commands. File access by the same Windows user, local administrators, an already open browser or malware on the device is outside that boundary. Metadata is readable. Long-running operations may already have handled data before cancellation. A lock does not promise to erase it from memory. Use Windows device and account protections.
- Backup archives are versioned. A fresh salt derives a key using Argon2id. The authenticated libsodium secretstream uses XChaCha20-Poly1305 with a fresh header. Compressed file blocks are bounded to 256 KiB of output. The reader enforces declared sizes, file count, relative path components, one authenticated final record and no trailing data. The writer reads back the temporary archive before committing it. Keep trusted copies and check history before removing an older backup.
- Limit archives to trusted sources. Full browser data may contain extensions, tokens, login databases and executable content. Encryption does not make an untrusted profile safe. Proxy credentials require explicit inclusion. Missing credentials block use of the route pending re-entry. Exported templates omit notes and proxy references. Check all remaining free text before sharing.
- Scheduled backup credentials use current-user DPAPI after opt-in. Retention rotates only tracked, matching completed archives. Full and partial jobs, cleanup and expiry run inside the application. Keep the device clock correct and verify access to the destination. Protected or busy items can remain pending.
- The verified x64 native dependency is embedded to preserve the updater's five-file archive. Extraction uses a unique temporary directory, link checks, SHA-256 verification and restricted DLL search. The vendored DLL SHA-256 is 96D67B19CE1D28857FEFF5B58F59B817FFDCA723D95D7338B39B765510E06DE6. The NuGet package and the extracted binary have distinct hashes. See [notices](Notices.md).

## Outstanding checks

Use disposable test accounts on real Windows devices for Windows Hello and an external FIDO2 key, session lock mid-command, loss of the final authenticator, unsupported devices and cross-account restoration. Exercise removable drive failure and power loss as hardware scenarios in addition to synthetic transaction cut points. Verify the exact signed distribution after the protected approval step. Keep candidate results distinct from stable release evidence.

## Follow-up review

The scheduler supplies the serialized consent fields as additional input to Windows data protection. They cover the destination, interval, retention, selection and categories. Recovery requires the same settings and Windows account. See the [Windows data protection contract](https://learn.microsoft.com/en-us/windows/win32/api/dpapi/nf-dpapi-cryptprotectdata). A separate protected path and digest record identifies files eligible for rotation. An old record without this evidence is left untouched. These checks limit accidental changes and reuse. They cannot protect against code already executing as the account owner.

A Windows worker created an encrypted synthetic archive and a disposable schedule. Two other workers recovered the sample archive with the known fixture password and could not open the original schedule secret. Session lock handling was tested with a synthetic notification. No personal authenticator was registered.
