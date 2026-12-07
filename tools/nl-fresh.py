#!/usr/bin/env python3
"""Scores the router's tool choice on a fresh exam (tests/nl/fresh/*.jsonl): never taught, measured once per model.

Right: the router's call is the case's call or one of its `or`. Top 3: among the three best votes.
Sure and wrong: the pick's share of the 15 nearest ("share", what Router.Understand holds against Sure, 0.8) is
at least 0.8, so the CLI runs it unasked, and it is wrong. The "votes" (50 nearest) only give the top 3. Printed per language, and the misses with -v.

  tools/nl-fresh.py tests/nl/fresh/2026-12-05-tools.jsonl --model ~/.cache/fm-cli/nl/mpnet-l-q [-v]

A case may also hold `ask` (the argument asked; "" when none must be) and `near` (a pattern one of the first three
asked between must match, by the game's words for it: --meanings LANGUAGE[+LANGUAGE] reads the kept choices).

--cloud also asks smart mode's cloud model (set up by `fmcli ai` or FM_AI_*) where the router is not sure, and
scores what comes first then: the cloud's own pick, or the router's when the cloud agrees or picks none.
"""
import argparse, json, os, re, subprocess
from collections import defaultdict
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
FM = ROOT / "cli/fm/bin/Debug/net10.0/fmcli"
SURE = 0.8

ap = argparse.ArgumentParser()
ap.add_argument("exam")
ap.add_argument("--model", required=True)
ap.add_argument("-v", action="store_true")
ap.add_argument("--cloud", action="store_true")
ap.add_argument("--meanings")
a = ap.parse_args()

# a choice's id to its name as the game shows it, from the choices kept for the languages read
names = {m["Id"]: m["Name"] for lang in (a.meanings or "").split("+") if lang
	for m in json.load(open(os.path.expanduser(f"~/.config/fm-cli/meanings/{lang}.json"), encoding="utf-8"))}
cases = [json.loads(l) for l in open(a.exam, encoding="utf-8") if l.strip()]
for c in cases:
	c["lang"] = "tr" if "tr" in c else "en"
feed = "".join(json.dumps({"text": c[c["lang"]]}, ensure_ascii=False) + "\n" for c in cases)
out = subprocess.run([str(FM), "__route", "--model", str(Path(a.model).expanduser()), *(["--cloud"] if a.cloud else []), *(["--meanings", a.meanings] if a.meanings else [])], input=feed, capture_output=True, text=True, check=True).stdout
got = [json.loads(l) for l in out.splitlines() if l.strip()]
assert len(got) == len(cases), (len(got), len(cases))

tot = defaultdict(lambda: defaultdict(int))
for c, g in zip(cases, got):
	want = {c["call"]} | {o["call"] for o in c.get("or", [])}
	call = g.get("call")
	call = call[0] if isinstance(call, list) else call
	call = g.get("cloud_first", call)
	asked = "cloud_s" in g
	votes = g.get("votes") or []
	sure = call is not None and g.get("share", 0) >= SURE
	right = call in want
	top3 = right or any(v["call"] in want for v in votes[:3])
	# the argument asked, and the few it is asked between, by the game's words for them
	asks = g.get("ask") or []
	ask_right = None if "ask" not in c else (c["ask"] in asks if c["ask"] else not asks)
	near = [names.get(x, x) for v in (g.get("near") or {}).values() for x in v[:3]]
	near_right = None if "near" not in c else right and any(re.search(c["near"], n, re.I) for n in near)
	for k in (c["lang"], "all"):
		t = tot[k]
		t["n"] += 1; t["right"] += right; t["top3"] += top3; t["sure wrong"] += sure and not right; t["asked"] += asked
		if ask_right is not None: t["ask n"] += 1; t["ask"] += ask_right
		if near_right is not None: t["near n"] += 1; t["near"] += near_right
	if a.v and (ask_right is False or near_right is False):
		print(f"  [{c['lang']}] {c[c['lang']]!r}: ask {asks} (want {c.get('ask')!r}), near {near} (want {c.get('near')!r})")
	if a.v and not right:
		print(f"  [{c['lang']}] {c[c['lang']]!r}: want {sorted(map(str, want))}, got {call} {'SURE' if sure else ''}{' CLOUD' if 'cloud_first' in g else ''} share {g.get('share', 0):.2f} "
			f"{[(v['call'], round(v['weight'], 2)) for v in votes[:3]]}")
for k in ("tr", "en", "all"):
	t = tot[k]
	print(f"{k:4} right {t['right']}/{t['n']}  top3 {t['top3']}/{t['n']}  sure and wrong {t['sure wrong']}" + (f"  cloud asked {t['asked']}" if a.cloud else "")
		+ (f"  ask {t['ask']}/{t['ask n']}" if t['ask n'] else "") + (f"  near {t['near']}/{t['near n']}" if t['near n'] else ""))
