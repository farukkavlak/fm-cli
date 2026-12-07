#!/usr/bin/env python3
"""What a person is shown, scored: the calls run or offered by the router with the model (`FM_NL_OFFERED=1 fmcli __route`).

For each case of one split of tests/nl (held by default; final only to confirm a decision) with one right command:
the right one first, the right one among those shown. For chat sentences (no command): how many are shown something.

  tools/nl-offered.py [fmcli binary] [--split held|final]
"""
import glob, json, os, subprocess, sys, tempfile

args = [a for a in sys.argv[1:] if not a.startswith("--")]
split = sys.argv[sys.argv.index("--split") + 1] if "--split" in sys.argv else "held"
binary = args[0] if args and args[0] != split else "fmcli"
cases = []
for f in sorted(glob.glob("tests/nl/[0-9]*.jsonl")):
    for line in open(f, encoding="utf-8"):
        c = json.loads(line)
        if c.get("split") != split or isinstance(c.get("call"), list):
            continue
        cases += [(c[lang], c.get("call")) for lang in ("tr", "en") if lang in c]
feed = "".join(json.dumps({"text": t}, ensure_ascii=False) + "\n" for t, _ in cases)
env = dict(os.environ, FM_NL_OFFERED="1", FM_LEARNED=os.path.join(tempfile.mkdtemp(), "learned.json"))
out = subprocess.run([binary, "__route", "--model", os.path.expanduser("~/.cache/fm-cli/nl/model")],
                     input=feed, capture_output=True, text=True, env=env).stdout.splitlines()
first = shown = calls = chat = chat_shown = 0
for (_, call), line in zip(cases, out):
    offered = json.loads(line).get("offered") or []
    if call is None:
        chat += 1
        chat_shown += bool(offered)
    else:
        calls += 1
        first += bool(offered) and offered[0] == call
        shown += call in offered
print(f"{split}: right one first {first}/{calls}, among those shown {shown}/{calls}; chat sentences shown something {chat_shown}/{chat}")
