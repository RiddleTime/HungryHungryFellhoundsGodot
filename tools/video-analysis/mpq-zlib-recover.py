#!/usr/bin/env python3
"""Recover WC3 map (.w3x/.w3m) contents without StormLib/smpq.

WC3 maps are MPQ archives behind a 512-byte "HM3W" pre-header. Each archive
member is stored as one or more zlib-compressed blocks. Instead of parsing the
MPQ tables (hash table + block table), we brute-force every zlib stream
(`78 9c` etc.) in the file and keep the ones that decompress to plausible
content:

  - text-like streams (printable ASCII ratio >= 0.95) that also contain JASS
    tokens are concatenated, in file-offset order, into `war3map.j` (the JASS
    script is stored as a run of consecutive equal-size blocks, so offset
    order == script order). Plain text members (listfile, .wts) are skipped.
  - binary streams with a known magic (WTG!, W3do, MDLX, BLP1/2, W3E!, ...)
    are dumped under `_members/` with a sniffed extension.

Usage: python mpq-zlib-recover.py <map.w3x> <outdir>

Provenance notes live in og-map-data.md; this tool exists because the
vendored StormLib-based extractor (wenbinio/wc3 lib/mpq.js) needs a native
module / smpq CLI that this machine lacks.
"""
import re
import sys
import zlib
from pathlib import Path

ZLIB_MAGICS = (b"\x78\x9c", b"\x78\xda", b"\x78\x01", b"\x78\x5e", b"\x78\xdc")

BIN_MAGICS = {
    b"WTG!": "wtg",
    b"W3do": "doo",
    b"MDLX": "mdx",
    b"BLP1": "blp",
    b"BLP2": "blp",
    b"W3E!": "w3e",
    b"MPQ\x1a": "mpq",
}


JASS_MARKERS = (b"function", b"endfunction", b"call ", b"return ", b"then")


def is_texty(buf: bytes) -> bool:
    n = min(len(buf), 512)
    if n == 0:
        return False
    good = sum(1 for b in buf[:n] if b in (9, 10, 13) or 32 <= b <= 126)
    return good / n >= 0.95


def is_jass(buf: bytes) -> bool:
    # A 4 KB slice of the JASS script virtually always contains one of these
    # tokens; plain text members (listfile, .wts strings) never do.
    return any(m in buf for m in JASS_MARKERS)


def sniff_ext(buf: bytes):
    for magic, ext in BIN_MAGICS.items():
        if buf[: len(magic)] == magic:
            return ext
    return None


def main() -> int:
    if len(sys.argv) != 3:
        print(__doc__)
        return 2
    src, outdir = Path(sys.argv[1]), Path(sys.argv[2])
    data = src.read_bytes()
    outdir.mkdir(parents=True, exist_ok=True)

    chunks = []  # (offset, bytes) zlib streams that decompressed cleanly
    for m in re.finditer(rb"\x78[\x9c\xda\x01\x5e\xdc]", data):
        off = m.start()
        try:
            d = zlib.decompressobj()
            out = d.decompress(data[off:])
        except zlib.error:
            continue
        if len(out) >= 64:
            chunks.append((off, out))

    jass = bytearray()
    members = []
    for off, out in sorted(chunks):
        ext = sniff_ext(out)
        if ext:
            dest = outdir / "_members" / f"member_{off:07d}.{ext}"
            dest.parent.mkdir(parents=True, exist_ok=True)
            dest.write_bytes(out)
            members.append(dest.name)
        elif is_texty(out) and is_jass(out):
            jass += out

    # Strip leading non-printable junk (a stray partial-stream prefix) so the
    # file is clean text for reading/grep.
    i = jass.find(b"\r\n")
    if 0 <= i <= 64:
        del jass[:i]
    while jass and not (jass[0] in (9, 10, 13) or 32 <= jass[0] <= 126):
        del jass[0]
    (outdir / "war3map.j").write_bytes(bytes(jass))
    print(f"streams recovered: {len(chunks)}")
    print(f"war3map.j bytes:   {len(jass)}")
    print(f"binary members:    {len(members)} ({', '.join(members[:12])}{'...' if len(members) > 12 else ''})")
    return 0


if __name__ == "__main__":
    sys.exit(main())
