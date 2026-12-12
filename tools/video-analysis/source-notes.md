# Phase 0 — Source Notes (OG behavior clone)

Evidence + provenance for the sources the og-behavior-clone plan analyses.
Media lives under `tools/video-analysis/src/` and `frames/` (gitignored);
this doc and the recovered text data are committed.

## Main source: LemexWC3 showcase (YouTube) — the plan's primary video

- URL: `https://www.youtube.com/watch?v=nYePTS5gaXY` — "Warcraft 3: Hungry
  Hungry Felhounds", uploader/channel **LemexWC3**.
- Local copy: `tools/video-analysis/src/hhf-showcase.mp4.mkv` (yt-dlp native
  download, no re-encode; 567,672,399 B).
- `ffprobe`: 1920x1080, h264, **29.97 fps** (30000/1001), duration **1697.24 s**
  — matches the yt-dlp metadata duration (1697 s) exactly, so this is the FULL
  showcase runtime, not a clip.
- Genuine-OG-gameplay confirmation (`frames/phase0/showcase_t{10,60,300,600,
  900,1200,1500}.png`): classic HHF — circular/polygonal lava arena with stone
  rim, fiery felhound, contestants, felstone item icon in the inventory panel,
  "Remaining Points" scoreboard, WC3 UI; clan session "Clan HHF Europe"
  (Tufyu, MOCLAC, victorwg, Scarminl3, w3c|[Needl], reecen, L'Andu,
  khaeren[gur]). Chat shows headshot/lose-a-point/eliminated events.

## Secondary source: `video-src/hhf3.mp4` — NOT the showcase (different recording)

- `ffprobe`: 1920x1080, **60 fps**, duration **1085.70 s** (643,489,303 B).
- Verified NOT the same video as the YouTube showcase: at t=300 s the showcase
  shows roster Tufyu/MOCLAC/… with a "Remaining Points" panel, while hhf3 shows
  roster Kikexu2/guygrandago9/Kikexu3/Emperor_Jackal/EffLeaderMike with a
  "Points to win" panel and tag "Version [28] Bp DO3c16t"; hhf3 also shows a
  green grass arena variant (t=900) and chat charge tags
  "KAMEHAMEHA [x1.560]" / "[x20.510]" — i.e. a modified/charge-flavored HHF
  variant or a different build/session.
- Decision: keep hhf3 as a **secondary 60 fps source** for extra tracking
  samples in Phase 3 (higher temporal resolution than the showcase's 29.97),
  but the **main source stays the showcase** (user instruction + plan).

## Bonus: OG map file (epicwar) — acquired and unpacked

- `wc3maps.com` returned 403 (re-confirmed). Hiveworkshop threads exist but
  downloads are gated. **EpicWar is open**: "Hungry Hungry Felhounds 0.99" by
  RaVeN.34 (submitted 2007-06-21; 32x32 tileset; playable 32x32; 0.35 MB; game
  version 1.19–1.21b; Clan KE6 / RaVeN.34-ReZorTeR). Downloaded to
  `tools/video-analysis/src/hhf-0.99.w3x` (368,935 B). A "No Crash" variant
  (epicwar map 52839, 2008-05-11) also exists.
- Container: valid w3x — 512-byte `HM3W` pre-header (magic + map name), MPQ
  archive at offset 512.
- Extraction: StormLib/smpq are NOT available on this machine (the vendored
  wenbinio/wc3 `lib/mpq.js` needs the native stormlib-node module or the smpq
  CLI; pip `mpq` fails to build) → recovered with a brute-force zlib block scan
  (`tools/video-analysis/mpq-zlib-recover.py`): every `78 xx` zlib stream in
  the file is decompressed; text-like streams carrying JASS tokens are
  concatenated in offset order, binary-magic members dumped with sniffed
  extensions.
  - `war3map.j`: **77,812 B** of JASS (a run of consecutive 4096 B blocks plus
    a final 123 B block). The tail is truncated mid-statement — the archive's
    last JASS block is unrecoverable without the MPQ block table, so the final
    init/round-end statements are missing; mechanics are read from the
    recovered ~99.8%.
  - Binary members: `member_0000557.w3e` (terrain), `member_0021494.blp`,
    `member_0024122.doo`, `member_0349824.wtg` (trigger file).
  - Object/unit data (`war3map.w3u`, `Units\*.sl2`/`*.slk`) is NOT recoverable
    by this method (stored raw/other compression) → **unit move speeds remain
    video-derived** (Phase 5/6); documented as gated, per the plan's escape
    hatch.
- Provenance caveat: 0.99 (2007) is an early OG-era version; the showcase may
  play a later version. Map-derived values are reference only — video + live
  playtest are the feel ground truth (feel-first rule; v0.5.3.0 history).
