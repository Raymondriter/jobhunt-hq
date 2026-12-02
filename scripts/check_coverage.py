#!/usr/bin/env python3
"""Coverage gate: fail CI if Cobertura line/branch coverage drops below coverage-threshold.json.

Usage: python3 scripts/check_coverage.py <coverage.cobertura.xml> [coverage-threshold.json]
Free, stdlib-only. Also writes a Markdown summary to $GITHUB_STEP_SUMMARY when set.
"""
import json, os, sys
import xml.etree.ElementTree as ET
from collections import defaultdict

xml_path = sys.argv[1]
cfg_path = sys.argv[2] if len(sys.argv) > 2 else "coverage-threshold.json"
cfg = json.load(open(cfg_path))
root = ET.parse(xml_path).getroot()
line = float(root.get("line-rate")) * 100
branch = float(root.get("branch-rate")) * 100

files = defaultdict(lambda: [0, 0])
for cls in root.iter("class"):
    fn = cls.get("filename", "?")
    for ln in cls.iter("line"):
        files[fn][0] += 1
        files[fn][1] += 1 if int(ln.get("hits")) > 0 else 0
worst = sorted(((h / t * 100, t, f) for f, (t, h) in files.items() if t >= 40), key=lambda r: r[0])[:10]

fails = []
rows = []
for name, val in (("line", line), ("branch", branch)):
    floor = float(cfg[name])
    ok = val >= floor
    rows.append((name, val, floor, ok))
    if not ok:
        fails.append(f"{name} coverage {val:.2f}% is below the {floor:.2f}% floor")

out = ["## Coverage gate", "", "| Metric | Actual | Floor | Result |", "|---|---|---|---|"]
for name, val, floor, ok in rows:
    out.append(f"| {name} | {val:.2f}% | {floor:.2f}% | {'PASS' if ok else 'FAIL'} |")
out += ["", "Least-covered files (>=40 lines):", ""] + [f"- {p:.1f}% ({t} lines) `{os.path.relpath(f)}`" for p, t, f in worst]
for name, val, floor, ok in rows:
    if ok and val - floor >= 3:
        out.append(f"\nRatchet hint: {name} is {val - floor:.1f} points above its floor; raise it in {cfg_path}.")
text = "\n".join(out)
print(text)
if os.environ.get("GITHUB_STEP_SUMMARY"):
    with open(os.environ["GITHUB_STEP_SUMMARY"], "a") as fh:
        fh.write(text + "\n")
if fails:
    print("\nCOVERAGE GATE FAILED:\n  " + "\n  ".join(fails), file=sys.stderr)
    sys.exit(1)
