#!/usr/bin/env python3
"""The instruction reader (T233) offline: the router model beside the general model, same exam, same choices.

Exam: T232 rows whose answer holds a player or team instruction, and the live T233 sentence. A save player named:
player instructions only, else the team's. Each choice read from the words InstructionKinds uses (name, group and
name, full), then with the game's description added. Printed: the right one first, and among the 3 shown.

Needs the router model (~/.cache/fm-cli/nl/model) and paraphrase-multilingual-mpnet-base-v2 in the Hugging Face cache:
HF_HUB_OFFLINE=1 ~/.cache/fm-cli/nl-venv/bin/python tools/nl-instructions.py [-v] [--examples tests/nl/gen/fast.jsonl]
(-v: the misses; --examples: also each choice with the generated sentences beside its words; a .tsv is read as shipped)
"""
import json, os, sys
import numpy as np, torch, onnxruntime as ort
from tokenizers import Tokenizer
from transformers import AutoModel, AutoTokenizer

ROOT = "/Users/farukkavlak/Documents/GitHub/fm-cli"
NAMES = {"koşar", "rossi", "conti", "ferrari"}
R = os.path.expanduser("~/.cache/fm-cli/nl/model")


def lower(t):
    return t.replace("İ", "i").lower()


sess = ort.InferenceSession(f"{R}/model.onnx")
rtok = Tokenizer.from_file(f"{R}/tokenizer.json")
rtok.no_padding(); rtok.no_truncation()


def router(texts):
    out = []
    for t in texts:
        ids = rtok.encode(lower(t)).ids[:64]
        h = sess.run(None, {"input_ids": np.array([ids], dtype=np.int64), "attention_mask": np.ones((1, len(ids)), dtype=np.int64)})[0][0]
        v = h.mean(0); out.append(v / np.linalg.norm(v))
    return np.array(out)


G = "sentence-transformers/paraphrase-multilingual-mpnet-base-v2"
gtk = AutoTokenizer.from_pretrained(G, local_files_only=True); gmd = AutoModel.from_pretrained(G, local_files_only=True).eval()


def general(texts):
    out = []
    for i in range(0, len(texts), 64):
        b = gtk(texts[i:i + 64], padding=True, truncation=True, max_length=64, return_tensors="pt")
        with torch.no_grad():
            h = gmd(**b).last_hidden_state
        m = b["attention_mask"].unsqueeze(-1).float()
        out.append(torch.nn.functional.normalize((h * m).sum(1) / m.sum(1), dim=1).numpy())
    return np.concatenate(out)


def reset(m):
    return m["Id"].endswith("None") or m["Id"] == "PI_NONE" or "Standard" in m["Id"]


LANG = {"faruk": "turkish", "claude-en": "english"}
exam = [l.rstrip("\n").split("\t") for l in open(f"{ROOT}/tests/nl/fresh/2026-12-03-faruk.tsv", encoding="utf-8") if not l.startswith("#")]
extra = {"turkish": [("Hrelja ceza sahasına daha fazla koşu atsın", "PI_GET_FORWARD_OFTEN|PI_ATTACK_FRONT_ZONE")],
         "english": [("Hrelja should make more runs into the box", "PI_GET_FORWARD_OFTEN|PI_ATTACK_FRONT_ZONE")]}
NAMES.add("hrelja")
EX = sys.argv[sys.argv.index("--examples") + 1] if "--examples" in sys.argv else None
# a .tsv: the shipped file (id, tab, sentence), both languages read together, as InstructionKinds reads it
gen = ([{"id": a, "text": b, "language": "any"} for a, b in (l.rstrip("\n").split("\t") for l in open(EX, encoding="utf-8") if l.strip() and not l.startswith("#"))]
       if EX and EX.endswith(".tsv") else [json.loads(l) for l in open(EX, encoding="utf-8")] if EX else [])
for lang in ("turkish", "english"):
    ms = [m for m in json.load(open(os.path.expanduser(f"~/.config/fm-cli/meanings/{lang}.json"))) if m["Kind"] in ("player", "team") and not reset(m)]
    ids = {m["Id"] for m in ms}
    rows = [(e[6], e[2]) for e in exam if e[2] != "-" and LANG[e[5]] == lang] + extra[lang]
    rows = [(s, set(a.split("|"))) for s, a in rows if set(a.split("|")) & ids]
    for form in ("reader", "+desc") + (("+examples",) if gen else ()):
        texts, owner = [], []
        for m in ms:
            t = [m["Name"]] + ([f"{m['GroupName']} {m['Name']}"] if m["GroupName"] else []) + ([m["Full"]] if m["Full"] and m["Full"] != m["Name"] else [])
            if form == "+desc":
                t += [d for d in m["Description"].split(" | ") if d]
            if form == "+examples":
                t += [r["text"] for r in gen if r["language"] in (lang, "any") and r["id"] == m["Id"]]
            texts += t; owner += [m["Id"]] * len(t)
        for mname, emb in (("router", router), ("general", general)):
            E = emb(texts)
            k1 = k3 = 0; miss = []
            for s, good in rows:
                named = any(w.strip(",.'").lower() in NAMES for w in s.split())
                q = emb([" ".join(w for w in s.split() if w.strip(",.'").lower() not in NAMES)])[0]
                sc = E @ q; best = {}
                for i in np.argsort(-sc):
                    m = owner[i]
                    kind = next(x["Kind"] for x in ms if x["Id"] == m)
                    if (kind == "player") == named and m not in best:
                        best[m] = sc[i]
                order = list(best)
                k1 += bool(good & set(order[:1])); k3 += bool(good & set(order[:3]))
                if not good & set(order[:3]):
                    miss.append(f"{s[:55]:55} -> {', '.join(order[:3])}")
            print(f"{lang[:2]} {form:7} {mname:8} first {k1:2}/{len(rows)}  in 3 {k3:2}/{len(rows)}")
            if "-v" in sys.argv:
                for x in miss: print("     miss:", x)
