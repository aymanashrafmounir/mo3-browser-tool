# Local per-profile proxy verification

Build from the project root with Windows PowerShell. Use disposable data only.

    ./Build.ps1 -OutputPath "$env:TEMP\TymraProxyQA.exe"
    python tools/check.py
    git diff --check
    powershell -NoProfile -STA -File tests/proxy/Proxy.ps1 -Binary src/bin/Tymra.exe
    python tests/proxy/proxy-real.py src/bin/Tymra.exe "<installed Chrome executable>" "<verified managed Chromium executable>"

Run Workflows, Safety, Smoke, Dialogs, Recovery, Dpi, Chrome and Managed with the same
STA command and binary. Managed downloads the pinned archive. The browser test needs a
non-loopback IPv4 address, local TCP access and HTTPS access to tymra.aymanashraf.me.
It uses disposable data under the temporary directory and no personal browser profiles.

| Proxy | Chrome | Managed Chromium |
| --- | --- | --- |
| HTTP anonymous | HTTP origin tested | HTTP origin tested |
| HTTP Basic | HTTP and HTTPS tested | HTTP and HTTPS tested |
| HTTPS anonymous or Basic | Implemented, trusted fixture required | Implemented, trusted fixture required |
| SOCKS5 anonymous | HTTP origin tested | HTTP origin tested |
| SOCKS5 with credentials | Rejected before save | Rejected before save |

The two independent proxy fixtures accept different synthetic passwords. Each HTTP
origin request must have the expected fixture marker and no authorization header.
The HTTPS fixture permits CONNECT only to the public Tymra site. It tunnels TLS without
decryption. The browser must load the title and the separate Check must succeed.
A new PowerShell process reloads the same protected assignments for the restart case.
A 407 must produce a rejection and no origin request. Explicit removal restores normal
routing. Test invalid and trusted TLS proxy endpoints separately before release.

Each profile stores its assignment as a CurrentUser DPAPI blob in proxy.dat. Keep that
file with its folder. An unreadable blob blocks launch until explicitly replaced or removed.
A missing file means System default for compatibility with older profiles. Removing the
file outside Tymra therefore also removes the assignment. HTTP Basic credentials travel
unencrypted to an HTTP upstream. Use HTTPS for transport encryption. The loopback adapter
is session-scoped and checks TCP ownership against the browser and its child processes.

## Local results

The STA suites listed above passed, including the managed download and uninstall.
The real browser suite passed all eight stages on both executables. An unrelated
process received no response through the session listener. The HTTPS Check test
observed a TLS ClientHello followed by failure on a closed fixture without a plaintext
retry. A successful TLS upstream connection remains unverified. Actual keyboard
events and fresh application restart through the full WPF shell remain manual checks.

Run the following in the private Website workspace. Local website tests passed with the site served at http://127.0.0.1:8794/.

    node --test tests/site-release.mjs
    python tests/site-integration.py http://127.0.0.1:8794/
    python tests/site-demo.py http://127.0.0.1:8794/
    python tests/site-proxy.py
    python tests/site-visual.py http://127.0.0.1:8794/ local-report path/to/axe.min.js

## Additional browser checks

Run tests/proxy/proxy-real.py with the binary and one or more supported Chromium-family executables. The harness verifies signed local builds or the pinned managed build. Edge and Brave fixtures disable extensions and background networking to isolate the test tab. Normal user launches keep the regular browser behavior.

Brave passed the eight modes locally. Edge passed on the clean hosted Windows job. The local Edge test delivered the correct initial requests but timed out on closure, so local Edge teardown remains a known issue. No browser outside the temporary stores was targeted. These results do not establish support for Firefox proxies, authenticated SOCKS or arbitrary enterprise policies.
