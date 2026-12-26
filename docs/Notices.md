# Tymra for Windows

The application license and Lucide icon notices accompany this build.
Chrome, Edge, Brave and Firefox are installed separately. The optional Chromium download comes
directly from the Chromium Project and is not bundled in the installer.

Windows x64 snapshot 1782511, Chromium 162.0.8241.0, no automatic updates.
https://storage.googleapis.com/chromium-browser-snapshots/Win_x64/1782511/chrome-win.zip
SHA256 CC71EC8AD31143BACFE455D79C7FF79989BB3B4B3E815CEAA7EC7B7B6F46FF57

See chrome://credits for component notices and
https://chromium.googlesource.com/chromium/src/+/main/LICENSE for license terms.
Keep a separate backup of the Profiles folder before upgrading.

The Chromium Project describes snapshot limitations and its download process at
https://www.chromium.org/getting-involved/download-chromium/ .
Tymra does not redistribute Chromium binaries. The browser is fetched on request
from the project. Use Browser to check the current upstream revision. Use an
updated Tymra build to change the pinned revision. Keep Google Chrome updated
through its own installer.

## libsodium 1.0.23

Verified NuGet package libsodium 1.0.23, runtimes/win-x64/native/libsodium.dll, SHA-256 96d67b19ce1d28857feff5b58f59b817ffdca723d95d7338b39b765510e06de6. Embedded as Tymra.Sodium. Source https://github.com/jedisct1/libsodium/tree/e956483f920511b757870378fdb3353b3e03657f

/*
 * ISC License
 *
 * Copyright (c) 2013-2026
 * Frank Denis <j at pureftpd dot org>
 *
 * Permission to use, copy, modify, and/or distribute this software for any
 * purpose with or without fee is hereby granted, provided that the above
 * copyright notice and this permission notice appear in all copies.
 *
 * THE SOFTWARE IS PROVIDED "AS IS" AND THE AUTHOR DISCLAIMS ALL WARRANTIES
 * WITH REGARD TO THIS SOFTWARE INCLUDING ALL IMPLIED WARRANTIES OF
 * MERCHANTABILITY AND FITNESS. IN NO EVENT SHALL THE AUTHOR BE LIABLE FOR
 * ANY SPECIAL, DIRECT, INDIRECT, OR CONSEQUENTIAL DAMAGES OR ANY DAMAGES
 * WHATSOEVER RESULTING FROM LOSS OF USE, DATA OR PROFITS, WHETHER IN AN
 * ACTION OF CONTRACT, NEGLIGENCE OR OTHER TORTIOUS ACTION, ARISING OUT OF
 * OR IN CONNECTION WITH THE USE OR PERFORMANCE OF THIS SOFTWARE.
 */
