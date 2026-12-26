# Working with the 2.2.0 candidate

The stable download remains on the last published release. Use synthetic data to evaluate this candidate. Keep all previous profile storage separate. Only the Windows application can open a real browser.

## Choose a browser

Open Browser settings, refresh discovery or choose a local executable. Check the product, path and version. Run the isolated check and set the default. The default applies to unbound profiles. Once a profile has opened, the previous family and minimum browser version protect its data.

| Windows x64 browser | Version exercised | Setup | Profile-specific limits |
|---|---|---|---|
| Google Chrome | 159.0.8154.113 | Installed | Full Chromium-style settings |
| Managed Chromium | 162.0.8241.0, snapshot 1782511 | Download, repair, remove | Pinned revision, no automatic browser upgrades |
| Microsoft Edge | 159.0.4402.78 | Installed | Policy or extension windows can delay closing |
| Brave | 159.1.101.68 | Installed | Browser-specific privacy controls remain in Brave |
| Mozilla Firefox | 162.0.2 | Local signed x64 build | System language, Default size, no Tymra proxy, restart for another check or reopening pages. Set session restoration in Firefox. |

Installed browser validation requires a recognized signed product, major version 120 or newer and a local path. A minimum version check alone cannot determine compatibility. The table lists tested builds. The real proxy matrix covers Chrome, managed Chromium, Brave and Edge. Edge completed on a hosted Windows runner after a local close timeout. Browser policy and extension combinations still need separate review. Extension installation remains under browser control. Close or resolve any prompts in the owned browser window if Stop times out. Tymra does not force-close the rest of the browser.

For an unrecognized legacy folder, select the original Chrome or managed Chromium build and use **Confirm previous browser** only when its origin is known. Otherwise use **Copy to another browser**. Rename the copy, review compatible settings and explicitly set its proxy and protection. It has a separate ID and storage. Cookies, saved logins and the original lock are not transferred by this command. Do not copy UserData between browser families.

## Create, reuse and open

1. Choose **Quick Profile** for the default template, or **Create profile** for an editable draft. Use the browser filter to find profiles of a particular family.
2. Under **Manage startup pages**, choose browser default, blank, ordered pages or session restore when supported. Add HTTP or HTTPS URLs one per line, including an explicit scheme for localhost. Update a selected page to save its enabled state. Reorder by dragging or using Up and Down. TXT exchange transfers addresses. The Test URL action asks before opening the Windows default browser outside the profile. Focusing a running browser does not repeat its pages.
3. Use **Templates** to add a preset, create, edit, rename, duplicate, delete, import or export a template. Set a default to reuse it with Quick Profile. For numbered batches use Work-{number} or Testing-{date}-{number}. Review the preview, locks and proxy assignments before creating 1–100 profiles. Generation locks constrain variations. Security controls access separately.
4. Saved profiles are independent of their source template. A local template may contain notes. JSON export removes notes and proxy references and rejects query strings and fragments. Review addresses, names, tags, patterns and descriptions for private information before sharing.
5. Use **Desktop shortcuts** in the menu or editor to create or repair a link. Bulk operations use the individual names. The optional automatic setting applies on creation. To rename a tracked link, remove it there and recreate it. After moving a portable build, open the moved manager and repair the links. Modified or unrelated shortcuts are left alone.

## Protection

Use the row menu's **Security** command. Choose no protection, PIN, passkey, either factor or both. A PIN has 6–64 digits. Set a 1–60 minute timeout. Add each passkey through the Windows prompt and complete its verification. A spare is optional and strongly recommended. Save a generated one-time PIN recovery code separately if you choose to create one. It resets the PIN only. A passkey is still required in both-factor mode. Losing every required key can make a profile inaccessible.

**Lock now**, timeout, closing the browser or locking the Windows session revoke further access. Existing windows, files on disk and information already visible are outside this guarantee. The operating system account and device storage remain the security boundary. Avoid using real authentication factors for candidate testing.

## Storage and recovery

- **Resource Monitor** samples browser processes every two seconds by default. Use 0 to pause, or 1, 2, 5 or 10 seconds. The first sample establishes a CPU baseline. Blank means unavailable. Shared pages can appear in several working sets. Filter, sort, inspect, focus or stop a profile. **Scan storage** timestamps the disk estimate separately. A running profile may change during the scan.
- **Smart Cleanup** previews disposable files by category. Check the selection before cleaning. Keep scheduled cleanup off unless you want a weekly, after-close or threshold policy. Scheduling works while Tymra is open. Locked and active profiles are skipped. Cancel stops further work. Previously removed cache files stay removed. Rescan for updated sizes.
- **Move to Recycle Bin** preserves the folder and its ID in the same store. Use Undo or open the bin to search, select and restore. Choose another name on conflict. An ID conflict requires review. Early permanent deletion needs confirmation and protected profiles require authentication. Automatic removal is authorized at move time, including locked profiles. It can run at startup or on a periodic check once 168 hours have elapsed in UTC. The bin is not a backup.
- **Backup & Restore** accepts a selection or all profiles. Stop browsers and unlock profiles. Choose settings only or full browser files, templates, preferences, cache and proxy options. Proxy logins require explicit inclusion. If omitted, enter them again before launch. Choose an existing folder outside the store and a password of at least 12 characters. A full archive can contain active sessions and sensitive browser databases.
- Verify with **Inspect & restore**, choose the items and prefer independent copies. Full backups may replace matching IDs after confirmation. Review conflicts, available space, the browser version and the new names. Preferences are optional. Device-bound keys and browser logins may remain unusable after moving systems. Keep the original and a tested offline copy.
- Scheduling is optional, daily or weekly, and requires permission to store the password under the Windows account. Review retention. If only some profiles are eligible, the partial backup does not retire the last complete one. Stop remaining browsers and use **Complete pending** to authorize a fresh snapshot. Review history for failures.

## Upgrades and troubleshooting

Installed storage defaults to %LOCALAPPDATA%\Tymra. Portable storage is beside portable.flag. Existing adjacent Profiles and a reviewed profiles.location keep their original paths. Close other managers and browsers, make an offline copy of the **whole store**, review the count and test upgrading the copy. Schema 2 keeps a verified organization.json.before-v2 before the first write to an older catalog. organization.json.bak is only the previous metadata revision.

- If a browser is missing, locate and validate the same family or repair the managed build. A policy overriding profile or cache paths must be resolved before launch.
- For a damaged catalog or a backup mismatch, stop writes, retain the entire store, and inspect the recovery warning. Do not discard a restore journal or staging directory. Reopen from the same path under the same Windows user. If verification still fails, recover a known-good copy into a separate location.
- To revert after an upgrade, close all processes and restore an untouched pre-upgrade store together with the older application. An older binary cannot be trusted to understand newer fields. Keep legacy managers away from upgraded directories.
- If backup authentication fails, verify the password and try an intact archive. There is no master password. When unexpected files or links block cleanup, keep the original intact for review.

### Reviewing automatic backups

When a schedule is active, its saved profiles and categories populate the backup window. Select a row to switch from **All profiles** to a subset. Selecting All clears the previous subset. Enter the password again when saving a new policy. Confirm the selection and destination. Proxy credentials are unchecked on each new edit, even if the saved job includes them. Cancel to keep the existing job. Earlier candidate schedules must be reviewed and saved again. Changes to the saved destination, profile selection, retention or included data outside this dialog can prevent automatic backup until the job is reauthorized. Disabling a schedule removes its saved password and preserves prior archives.
