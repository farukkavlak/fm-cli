#!/usr/bin/env python3
"""What came of the sentences typed while playing (T236): read from ~/.config/fm-cli/talk-log.jsonl.

  tools/talk-report.py [--log FILE] [--since 2026-12-04] [--all]

Counts how each ended (ran at once, ran after a pick, nothing ran, failed), then lists the sentences worth a look:
nothing ran, a command failed, or the user had to pick. --all lists every sentence.
"""
import argparse
import collections
import json
import os


def outcome(e):
    ran = e.get("ran") or []
    picked = e.get("picked") or []
    if any(r.get("code", 0) not in (0,) for r in ran if isinstance(r, dict)):
        return "failed"
    if not ran:
        return "nothing ran"
    return "ran after a pick" if picked else "ran at once"


def main():
    a = argparse.ArgumentParser()
    a.add_argument("--log", default=os.environ.get("FM_TALK_LOG") or os.path.expanduser("~/.config/fm-cli/talk-log.jsonl"))
    a.add_argument("--since", default="")
    a.add_argument("--all", action="store_true")
    o = a.parse_args()

    rows = []
    for line in open(o.log, encoding="utf-8"):
        try:
            e = json.loads(line)
        except json.JSONDecodeError:
            continue
        if e.get("at", "") >= o.since:
            rows.append(e)
    if not rows:
        print("nothing logged")
        return

    print(f"{len(rows)} sentences, {rows[0]['at']} to {rows[-1]['at']}, {sum(1 for e in rows if e.get('in_match'))} in a match\n")
    counts = collections.Counter(outcome(e) for e in rows)
    for k in ("ran at once", "ran after a pick", "nothing ran", "failed"):
        print(f"  {k:18} {counts.get(k, 0):4}  ({100 * counts.get(k, 0) // len(rows)}%)")

    commands = collections.Counter(r["command"].split(" ")[0] for e in rows for r in e.get("ran") or [] if isinstance(r, dict))
    print("\ncommands run:", ", ".join(f"{c} {n}" for c, n in commands.most_common(15)))

    for title, keep in (("nothing ran", "nothing ran"), ("failed", "failed"), ("had to pick", "ran after a pick")):
        shown = [e for e in rows if outcome(e) == keep]
        if not shown:
            continue
        print(f"\n## {title} ({len(shown)})")
        for e in shown:
            print(f"- {e['at']}{' [match]' if e.get('in_match') else ''}  {e['sentence']}")
            for p in e.get("picked") or []:
                print(f"    picked {p}")
            for r in e.get("ran") or []:
                if isinstance(r, dict):
                    answer = (r.get("answer") or "").strip().splitlines()
                    print(f"    {r['code']} {r['command']}" + (f"  → {answer[0][:100]}" if answer else ""))
            if not e.get("ran"):
                print(f"    read as: {', '.join(e.get('calls') or []) or ', '.join(e.get('options') or []) or 'nothing'}")

    if o.all:
        print("\n## every sentence")
        for e in rows:
            print(f"- {e['at']}  {outcome(e):16}  {e['sentence']}")


if __name__ == "__main__":
    main()
