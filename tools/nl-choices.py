#!/usr/bin/env python3
"""How near the right game choice comes for exam sentences: by the game's own words (/meanings) alone, and with
example sentences beside them (tools/nl-gen.py), each choice given the same number of examples.

Exams: tests/nl/fresh/2026-12-03-faruk.tsv (rows whose answer is a choice) and 2026-12-02-inmatch.tsv (tweaks).
A save player named in the sentence → only player choices, else only the team's (as the tweak reader keeps them).
Printed: the right one first, among 3 (what is shown to pick from), among 8.

Needs torch and transformers with paraphrase-multilingual-mpnet-base-v2 in the Hugging Face cache; run with the
NL venv: ~/.cache/fm-cli/nl-venv/bin/python tools/nl-choices.py [--examples tests/nl/gen/fast.jsonl] [--per 30]
"""
import argparse
import json
import os
import random

import numpy as np
import torch
from transformers import AutoModel, AutoTokenizer

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
MODEL = "sentence-transformers/paraphrase-multilingual-mpnet-base-v2"
NAMES = {"koşar", "kosar", "bekir", "rossi", "conti", "ferrari", "marco", "luca", "paolo"}
OWN = {"KeepItSimple", "MakeSomethingHappen", "ExpressYourself", "StickToThePlan", "EngageYourOpponent", "EaseOff"}
TURKISH = set("çğıöşüÇĞİÖŞÜ")


def reset(m):
    return m["Id"].endswith("None") or m["Id"] == "PI_NONE" or "Standard" in m["Id"]


def exams():
    rows = []
    lang = {"faruk": "turkish", "claude-en": "english"}
    for line in open(f"{ROOT}/tests/nl/fresh/2026-12-03-faruk.tsv", encoding="utf-8"):
        if line.startswith("#"):
            continue
        e = line.rstrip("\n").split("\t")
        if e[2] != "-":
            rows.append(("T232", lang[e[5]], e[6], set(e[2].split("|"))))
    for line in open(f"{ROOT}/tests/nl/fresh/2026-12-02-inmatch.tsv", encoding="utf-8"):
        e = line.rstrip("\n").split("\t")
        if line.startswith("#") or len(e) < 3 or e[0] != "fm_tweak" or e[1] in ("-", "clear"):
            continue
        s = e[2]
        tr = any(c in TURKISH for c in s) or any(w in ("biraz", "daha", "sakin", "gaza", "topu", "fark", "bir") for w in s.split())
        rows.append(("inmatch", "turkish" if tr else "english", s, {e[1]}))
    return rows


def main():
    a = argparse.ArgumentParser()
    a.add_argument("--examples", default=f"{ROOT}/tests/nl/gen/fast.jsonl")
    a.add_argument("--per", type=int, default=30, help="examples a choice, the same for all (fewer where fewer were written)")
    o = a.parse_args()

    tk = AutoTokenizer.from_pretrained(MODEL, local_files_only=True)
    md = AutoModel.from_pretrained(MODEL, local_files_only=True).eval()

    def emb(texts):
        out = []
        for i in range(0, len(texts), 64):
            b = tk(texts[i:i + 64], padding=True, truncation=True, max_length=64, return_tensors="pt")
            with torch.no_grad():
                h = md(**b).last_hidden_state
            m = b["attention_mask"].unsqueeze(-1).float()
            out.append(torch.nn.functional.normalize((h * m).sum(1) / m.sum(1), dim=1).numpy())
        return np.concatenate(out) if out else np.zeros((0, 768))

    examples = [json.loads(l) for l in open(o.examples, encoding="utf-8")] if os.path.exists(o.examples) else []
    rows = exams()
    rng = random.Random(1)
    for lang in ("turkish", "english"):
        ms = [m for m in json.load(open(os.path.expanduser(f"~/.config/fm-cli/meanings/{lang}.json"))) if not reset(m)]
        ids = [m["Id"] for m in ms]
        desc = emb([" ".join(p for p in (m["GroupName"], m["Name"]) if p) + " — " + m["Description"].split(" | ")[0] for m in ms])
        by = {}
        for r in examples:
            if r["language"] == lang and r["id"] in ids:
                by.setdefault(r["id"], []).append(r["text"])
        kept = [(i, t) for i, ts in by.items() for t in rng.sample(ts, min(o.per, len(ts)))]
        exv = emb([t for _, t in kept])
        exid = np.array([ids.index(i) for i, _ in kept])
        covered = len(by)
        for exam in ("T232", "inmatch"):
            rs = [r for r in rows if r[0] == exam and r[1] == lang]
            if not rs:
                continue
            q = emb([r[2] for r in rs])
            for name, use in (("game words", False), ("+ examples", True)):
                if use and not kept:
                    continue
                k = {1: 0, 3: 0, 8: 0}
                for r, v in zip(rs, q):
                    named = any(w.strip(",.'").lower().split("'")[0] in NAMES for w in r[2].split())
                    s = desc @ v
                    if use:
                        near = exv @ v
                        for i in set(exid.tolist()):
                            s[i] = max(s[i], near[exid == i].max())
                    order = [ids[i] for i in np.argsort(-s) if (ms[i]["Kind"] == "player" or ms[i]["Id"] in OWN) == named]
                    for n in k:
                        k[n] += bool(r[3] & set(order[:n]))
                print(f"{exam:7} {lang[:2]} {name:11} first {k[1]:2}/{len(rs)}  in 3 {k[3]:2}/{len(rs)}  in 8 {k[8]:2}/{len(rs)}"
                      + (f"   [{covered}/{len(ids)} choices with examples, {len(kept)} examples]" if use else ""))


if __name__ == "__main__":
    main()
