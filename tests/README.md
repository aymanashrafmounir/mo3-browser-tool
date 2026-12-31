# Windows verification

Use Windows PowerShell in STA mode and synthetic stores. Run all paths from the repository root. The stable entry points for smoke, setup, installation, recovery, UI, performance and endurance remain at the top of tests/.

| Suite | Coverage |
|---|---|
| backup/ | Archive integrity, interrupted restore, scheduled jobs, transfer and storage timing |
| browsers/ | Real per-browser process, data and shutdown isolation |
| desktop/ | Profile workflow, dialog automation, access, shortcut relocation, screenshots, motion, maximized work area and DPI layout across supported screen sizes |
| maintenance/ | Cleanup policies, retention of protected data and thresholds |
| proxy/ | Endpoint parsing, credential storage and synthetic browser traffic |
| updates/ | Package replacement, legacy upgrade, update failures and recovery |
| support/ | Compiled harnesses and helpers shared by the top-level tests |

See [AGENTS.md](../AGENTS.md) for commands. Installed.ps1 requires an unused account, and the hosted-only transfer and relocation tests must stay on disposable workers. Do not point tests at an active installation or supply real profiles, credentials or authenticators.
