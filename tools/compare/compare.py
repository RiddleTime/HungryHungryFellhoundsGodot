#!/usr/bin/env python3
"""Phase 7: compare OUR telemetry against the OG video-track CSVs.

Reads our --telemetry CSV (tick + event rows) and one or more video track CSVs
(frame,t,entity,x,y_corrected — the Phase 5 outputs), then prints diff tables:
speed curves (hound / players), turn-rate curve (ours only — heading is not
observable in the video tracks), and stone flight time vs distance (ours only —
the OG pass is an instant swap per the recovered map data, so there is no
flight to compare). Optional plots if matplotlib is available.

Video-track coords are at the extraction scale (640x360 from a 1920x1080
source): multiply by --scale (default 3) to get true pixels. y is already
squash-corrected (y_corrected).

Usage: python compare.py <telemetry.csv> <track.csv>... [--scale N] [--plot]
"""
import csv
import math
import sys
from collections import defaultdict


def quantile(sorted_vals, q):
    if not sorted_vals:
        return float("nan")
    i = min(int(q * len(sorted_vals)), len(sorted_vals) - 1)
    return sorted_vals[i]


def stats(vals):
    vals = sorted(vals)
    n = len(vals)
    if n == 0:
        return {"n": 0, "median": float("nan"), "p90": float("nan"), "max": float("nan")}
    return {
        "n": n,
        "median": vals[n // 2],
        "p90": quantile(vals, 0.9),
        "max": vals[-1],
    }


def wrap(a):
    while a > math.pi:
        a -= 2 * math.pi
    while a < -math.pi:
        a += 2 * math.pi
    return a


def read_telemetry(path):
    """Tick rows map onto the CSV header; event rows (kind,t,event,a,b) use a
    different column layout, so they are parsed positionally."""
    ticks, events = [], []
    with open(path, newline="") as f:
        header = f.readline().strip().split(",")
        for line in f:
            parts = line.rstrip("\r\n").split(",")
            if not parts or parts[0] == "":
                continue
            if parts[0] == "tick":
                ticks.append(dict(zip(header, parts)))
            else:
                events.append({"t": float(parts[1]), "event": parts[2],
                               "a": int(parts[3]), "b": int(parts[4])})
    return ticks, events


def read_tracks(path, scale):
    by_entity = defaultdict(list)
    with open(path, newline="") as f:
        for row in csv.DictReader(f):
            by_entity[row["entity"]].append(row)
    return by_entity


def ours_hound(ticks):
    speeds, turns = [], []
    prev = None
    for row in ticks:
        t = float(row["t"])
        x, y = float(row["hound_x"]), float(row["hound_y"])
        heading = float(row["hound_heading"])
        if prev is not None:
            dt = t - prev["t"]
            if 0 < dt <= 0.1:
                speeds.append(math.hypot(x - prev["x"], y - prev["y"]) / dt)
                turns.append(abs(wrap(heading - prev["heading"])) / dt)
        prev = {"t": t, "x": x, "y": y, "heading": heading}
    return stats(speeds), stats(turns)


def ours_players(ticks):
    per_player = defaultdict(list)
    prev = {}
    for row in ticks:
        t = float(row["t"])
        for i in range(8):
            x, y = row.get(f"p{i}_x"), row.get(f"p{i}_y")
            if x is None or y is None:
                continue
            x, y = float(x), float(y)
            if math.isnan(x) or math.isnan(y):
                continue
            if i in prev:
                pt = prev[i]
                dt = t - pt["t"]
                if 0 < dt <= 0.1:
                    per_player[i].append(math.hypot(x - pt["x"], y - pt["y"]) / dt)
            prev[i] = {"t": t, "x": x, "y": y}
    all_speeds = []
    for vals in per_player.values():
        all_speeds.extend(vals)
    return stats(all_speeds), per_player


def ours_flight(ticks, events):
    """Pass -> next catch: flight duration + straight-line stone distance."""
    flights = []
    pos_at = {}
    for row in ticks:
        pos_at[float(row["t"])] = (float(row["stone_x"]), float(row["stone_y"]))
    last_pass = None
    for ev in events:
        if ev["event"] == "pass":
            last_pass = float(ev["t"])
        elif ev["event"] == "catch" and last_pass is not None:
            t = float(ev["t"])
            a, b = pos_at.get(last_pass), pos_at.get(t)
            dist = math.hypot(b[0] - a[0], b[1] - a[1]) if a and b else float("nan")
            flights.append((t - last_pass, dist))
            last_pass = None
    if not flights:
        return {"n": 0, "median": float("nan"), "p90": float("nan"), "max": float("nan")}
    durs = sorted(d for d, _ in flights)
    return {"n": len(flights), "median": durs[len(durs) // 2],
            "p90": quantile(durs, 0.9), "max": durs[-1]}


def video_hound(by_entity, scale):
    rows = by_entity.get("felhound", [])
    speeds = []
    prev = None
    for row in rows:
        t = float(row["t"])
        x, y = float(row["x"]) * scale, float(row["y_corrected"])
        if prev is not None:
            dt = t - prev["t"]
            if 0 < dt <= 0.2:
                speeds.append(math.hypot(x - prev["x"], y - prev["y"]) / dt)
        prev = {"t": t, "x": x, "y": y}
    return stats(speeds)


def video_players(by_entity, scale):
    speeds = []
    for ent, rows in by_entity.items():
        if ent == "felhound":
            continue
        prev = None
        for row in rows:
            t = float(row["t"])
            x, y = float(row["x"]) * scale, float(row["y_corrected"])
            if prev is not None:
                dt = t - prev["t"]
                if 0 < dt <= 0.2:
                    speeds.append(math.hypot(x - prev["x"], y - prev["y"]) / dt)
            prev = {"t": t, "x": x, "y": y}
    return stats(speeds)


def fmt(s):
    return (f"n={s['n']}, med={s['median']:.1f}, p90={s['p90']:.1f}, max={s['max']:.1f}"
            if s["n"] else "n=0")


def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    scale = 3.0
    plot = "--plot" in sys.argv
    for a in sys.argv[1:]:
        if a.startswith("--scale"):
            scale = float(a.split("=", 1)[1]) if "=" in a else float(sys.argv[sys.argv.index(a) + 1])
    if len(args) < 2:
        print(__doc__)
        return 1

    telem = args[0]
    ticks, events = read_telemetry(telem)
    oh, ot = ours_hound(ticks)
    op, per_player = ours_players(ticks)
    of = ours_flight(ticks, events)

    print(f"telemetry: {telem} ({len(ticks)} ticks, {len(events)} events)")
    print()
    print(f"{'METRIC':<22} {'OURS (telemetry)':<46} {'OG (video tracks)':<46} NOTE")
    print("-" * 130)

    for track in args[1:]:
        by_entity = read_tracks(track, scale)
        vh = video_hound(by_entity, scale)
        vp = video_players(by_entity, scale)
        print(f"{'hound speed':<22} {fmt(oh):<46} {fmt(vh):<46} {track}")
        print(f"{'player speed':<22} {fmt(op):<46} {fmt(vp):<46} (all entities pooled)")
        print(f"{'hound turn rate':<22} {fmt(ot):<46} {'n/a':<46} heading not observable in video tracks")
        print(f"{'stone flight time':<22} {fmt(of):<46} {'n/a':<46} OG pass = instant swap (map data)")
        print()

    # Per-player breakdown (ours) for the tuning table.
    print("Per-player speed (ours, med/p90):")
    for i in sorted(per_player):
        s = stats(per_player[i])
        print(f"  p{i}: med={s['median']:.1f} p90={s['p90']:.1f} n={s['n']}")

    if plot:
        try:
            import matplotlib
            matplotlib.use("Agg")
            import matplotlib.pyplot as plt
        except ImportError:
            print("(matplotlib unavailable — skipping plots)")
            return 0
        out = "tools/compare/out"
        import os
        os.makedirs(out, exist_ok=True)
        for track in args[1:]:
            by_entity = read_tracks(track, scale)
            vh_vals = []
            rows = by_entity.get("felhound", [])
            prev = None
            for row in rows:
                t = float(row["t"])
                x, y = float(row["x"]) * scale, float(row["y_corrected"])
                if prev is not None and 0 < t - prev["t"] <= 0.2:
                    vh_vals.append(math.hypot(x - prev["x"], y - prev["y"]) / (t - prev["t"]))
                prev = {"t": t, "x": x, "y": y}
            fig, ax = plt.subplots(figsize=(7, 4))
            ax.hist(sorted(vh_vals), bins=30, color="#c0392b", alpha=0.7)
            ax.set_title(f"OG felhound speed px/s ({track})")
            ax.set_xlabel("px/s")
            fig.savefig(f"{out}/og-hound-speed.png")
            plt.close(fig)
        hound_vals = []
        prev = None
        for row in ticks:
            t = float(row["t"])
            x, y = float(row["hound_x"]), float(row["hound_y"])
            if prev is not None and 0 < t - prev["t"] <= 0.1:
                hound_vals.append(math.hypot(x - prev["x"], y - prev["y"]) / (t - prev["t"]))
            prev = {"t": t, "x": x, "y": y}
        fig, ax = plt.subplots(figsize=(7, 4))
        ax.hist(sorted(hound_vals), bins=30, color="#2980b9", alpha=0.7)
        ax.set_title("OUR felhound speed px/s (telemetry)")
        ax.set_xlabel("px/s")
        fig.savefig(f"{out}/our-hound-speed.png")
        plt.close(fig)
        print(f"plots written under {out}/")
    return 0


if __name__ == "__main__":
    sys.exit(main())
