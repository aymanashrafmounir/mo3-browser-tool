"""Check tracked and new files, including nested paths."""
from pathlib import Path
import subprocess
import tempfile

LIMIT = 250


def count(path):
    with path.open('rb') as source:
        return sum(1 for line in source)


def test():
    with tempfile.TemporaryDirectory() as root:
        path = Path(root) / 'nested folder' / 'test file.cs'
        path.parent.mkdir()
        for newline in (b'\r\n', b'\n'):
            for n in (250, 251):
                for ending in (b'', newline):
                    path.write_bytes(newline.join([b'x'] * n) + ending)
                    assert count(path) == n
                    assert (count(path) > LIMIT) == (n == 251)


def main():
    test()
    names = subprocess.check_output(
        ['git', 'ls-files', '-co', '--exclude-standard', '-z']
    ).decode('utf-8').split('\0')
    prose = {'.md', '.txt', '.png', '.ico', '.webp', '.jpg', '.zip', '.lock'}
    binary_fonts = {'.woff2', '.ttf'}
    files = {Path(name) for name in names if name}
    sizes = sorted(((count(p), p) for p in files if p.is_file() and p.as_posix() != 'assets/libsodium-x64.bin'
                    and p.suffix.lower() not in (prose | binary_fonts) and p.name != 'LICENSE'), reverse=True)
    failures = [(n, p) for n, p in sizes if n > LIMIT]
    for n, path in sizes[:max(10, len(failures))]:
        print(f'{path} {n} lines, over by {max(0, n - LIMIT)}')
    print(f'{len(failures)} over limit out of {len(sizes)}')
    return bool(failures)


if __name__ == '__main__':
    raise SystemExit(main())
