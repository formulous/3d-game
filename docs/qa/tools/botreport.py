#!/usr/bin/env python3
import re
import sys
from pathlib import Path

GAP_LIMIT = 300
TIME = r"t=(\d+):(\d\d)(?::(\d\d))?"


def secs(m):
    a, b, c = m
    return int(a) * 3600 + int(b) * 60 + int(c) if c else int(a) * 60 + int(b)


def clock(s):
    s = int(round(s))
    return f"{s // 3600}:{s % 3600 // 60:02d}:{s % 60:02d}" if s >= 3600 else f"{s // 60}:{s % 60:02d}"


def parse(path):
    run = {"name": Path(path).parent.name, "events": [], "areas": [], "buys": [], "end": None, "endT": 0, "stuck": 0, "exc": 0, "frames": [], "heart": None}
    for line in open(path, errors="ignore"):
        if "Exception" in line and "[UgAuto]" not in line:
            run["exc"] += 1
        if "[UgAuto]" not in line:
            continue
        m = re.search(TIME, line)
        if not m:
            continue
        t = secs(m.groups())
        body = line[m.end():].strip()
        run["endT"] = max(run["endT"], t)
        if body.startswith("buy "):
            label = re.match(r"buy (.+?) price=", body)
            label = label.group(1) if label else body[4:]
            run["buys"].append((t, label))
            run["events"].append((t, "구매 " + label))
        elif body.startswith("area entered"):
            a = re.match(r"area entered (\S+) '([^']*)'", body)
            name = a.group(2) if a else body
            run["areas"].append((t, name))
            run["events"].append((t, "구역 " + name))
        elif body.startswith(("new ore", "new mineral")):
            run["events"].append((t, "새 광물 " + body.split(" ", 2)[2].split()[0]))
        elif body.startswith(("depth record", "new depth")):
            d = re.search(r"(\d+)m", body)
            run["events"].append((t, "깊이 " + (d.group(1) + "m" if d else "")))
        elif body.startswith(("unlock", "new item", "milestone")):
            run["events"].append((t, body.split(" at=")[0]))
        elif body.startswith("sector ") and "loaded" in body:
            run["events"].append((t, body.split(" at=")[0]))
        elif body.startswith("discovery "):
            d = re.match(r"discovery \S+ '([^']*)'", body)
            run["events"].append((t, "발견 " + (d.group(1) if d else "")))
        elif body.startswith("stalled"):
            run["stuck"] += 1
        elif body.startswith("heartstone mined"):
            run["events"].append((t, "심장석"))
            run["heart"] = t
        elif body.startswith(("wall passed", "floor passed")):
            run["events"].append((t, body.split(" at=")[0]))
        elif body.startswith("stuck"):
            run["stuck"] += 1
        elif body.startswith("frames "):
            run["frames"].append(body)
        elif body.startswith("end seed"):
            run["end"] = body.split("reason=", 1)[-1]
    run["events"].sort()
    return run


def gaps(run):
    points = [(0, "시작")] + run["events"] + [(run["endT"], "끝")]
    out = []
    for (a, la), (b, lb) in zip(points, points[1:]):
        if b - a > GAP_LIMIT:
            out.append((a, b, la, lb))
    return out


def report(paths):
    runs = [parse(p) for p in paths]
    print("| 실행 | 끝 | 전체 | 구역별 진입 | 구매 수 | 최대 구매 간격 | 5분 넘게 새것 없음 | 끼임 | 예외 |")
    print("|---|---|---|---|---|---|---|---|---|")
    for r in runs:
        buys = [t for t, _ in r["buys"]]
        bg = max((b - a for a, b in zip([0] + buys, buys)), default=0)
        g = gaps(r)
        areas = " → ".join(f"{n} {clock(t)}" for t, n in r["areas"]) or "-"
        gtxt = "; ".join(f"{clock(a)}~{clock(b)}({clock(b - a)}, {la}→{lb})" for a, b, la, lb in g) or "없음"
        print(f"| {r['name']} | {r['end'] or '미완'} | {clock(r['endT'])} | {areas} | {len(buys)} | {clock(bg)} | {gtxt} | {r['stuck']} | {r['exc']} |")
    print()
    for r in runs:
        starts = [0] + [t for t, _ in r["areas"]]
        names = ["시작 구역"] + [n for _, n in r["areas"]]
        ends = starts[1:] + [r["endT"]]
        if r["heart"] is not None:
            print(f"- {r['name']} 심장석 {clock(r['heart'])} (사람 추정 {clock(r['heart'] * 1.3)}~{clock(r['heart'] * 1.5)})")
        print(f"- {r['name']} 구역 체류: " + ", ".join(f"{n} {clock(e - s)}" for n, s, e in zip(names, starts, ends)))
        for f in r["frames"]:
            print(f"  - {f}")


if __name__ == "__main__":
    if len(sys.argv) < 2:
        print("usage: botreport.py <Player.log>...")
        sys.exit(1)
    report(sys.argv[1:])
