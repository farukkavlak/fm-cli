#!/usr/bin/env python3
"""Checks the sentences tools/nl-gen.py wrote: each is read by another model than the one that wrote it,
against the game's whole list of choices in that language, and kept only if that model names the same choice.

Sentences go 40 to a request, shuffled across choices, so the reader cannot guess from their order.
Verdicts go to tests/nl/gen/check.jsonl (one row per sentence); rows already there are not asked again.

  tools/nl-check.py [--jobs 8] [--batch 40]
"""
import argparse
import json
import os
import random
import re
import subprocess
import sys
import tempfile
import threading
from concurrent.futures import ThreadPoolExecutor

sys.path.insert(0, os.path.dirname(__file__))
gen = __import__("nl-gen")

PROMPT = {
    "turkish": (
        "Aşağıda Football Manager'da maç sırasında verilebilecek talimatlar var (kimlik: ad — açıklama). Altında oyuncuların "
        "asistanına yazdığı numaralı cümleler var. Her cümle için, cümlenin istediği talimatın kimliğini yaz. Hiçbiri tam "
        "uymuyorsa ya da cümle belirsizse NONE yaz. Bir oyuncunun adı geçen cümle büyük ihtimalle oyuncu talimatı (PI_...) "
        "ya da oyuncu ince ayarıdır.\nYalnız şu biçimde cevap ver, her satıra bir tane: <numara>: <kimlik>\n\nTALİMATLAR\n{options}\n\nCÜMLELER\n{sentences}"
    ),
    "english": (
        "Below are the instructions a Football Manager player can give during a match (id: name — description), then numbered "
        "sentences players typed to their assistant. For each sentence write the id of the instruction it asks for. If none fits "
        "well or the sentence is unclear, write NONE. A sentence naming a player is most likely a player instruction (PI_...) or "
        "a player's own tweak.\nAnswer only like this, one per line: <number>: <id>\n\nINSTRUCTIONS\n{options}\n\nSENTENCES\n{sentences}"
    ),
}


def options(language):
    lines = []
    for r in gen.load(language):
        if gen.is_reset(r):
            continue
        who = "oyuncu" if r["Kind"] == "player" else ("ince ayar" if r["Kind"] == "tweak" else "takım")
        if language == "english":
            who = {"oyuncu": "player", "ince ayar": "tweak", "takım": "team"}[who]
        name = " → ".join(p for p in (r["GroupName"], r["Name"]) if p)
        desc = r["Description"].split(" | ")[0][:160]
        lines.append(f"{r['Id']}: [{who}] {name} — {desc}")
    return "\n".join(lines)


def main():
    a = argparse.ArgumentParser()
    a.add_argument("--jobs", type=int, default=8)
    a.add_argument("--batch", type=int, default=40)
    a.add_argument("--raw", default="tests/nl/gen/raw.jsonl")
    a.add_argument("--out", default="tests/nl/gen/check.jsonl")
    o = a.parse_args()

    rows = [json.loads(l) for l in open(o.raw, encoding="utf-8")]
    done = set()
    if os.path.exists(o.out):
        for l in open(o.out, encoding="utf-8"):
            r = json.loads(l)
            done.add((r["model"], r["language"], r["text"]))
    todo = [r for r in rows if (r["model"], r["language"], r["text"]) not in done]

    # each sentence is read by the next model after its writer
    groups = {}
    for r in todo:
        # read by another model of the same set as the writer (the fast ones read the fast ones' sentences)
        models = gen.FAST if r["model"] in gen.FAST else gen.MODELS
        reader = models[(models.index(r["model"]) + 1) % len(models)] if r["model"] in models else models[0]
        groups.setdefault((r["language"], reader), []).append(r)
    jobs = []
    rng = random.Random(7)
    for (language, reader), rs in groups.items():
        rng.shuffle(rs)
        for i in range(0, len(rs), o.batch):
            jobs.append((language, reader, rs[i:i + o.batch]))
    print(f"{len(todo)} sentences, {len(jobs)} requests", flush=True)

    opts = {l: options(l) for l in ("turkish", "english")}
    folder = tempfile.mkdtemp(prefix="nl-check-")
    lock = threading.Lock()
    stopped = threading.Event()

    def one(job):
        language, reader, rs = job
        if stopped.is_set():
            return
        sentences = "\n".join(f"{i + 1}: {r['text']}" for i, r in enumerate(rs))
        prompt = PROMPT[language].format(options=opts[language], sentences=sentences)
        try:
            run = subprocess.run(["opencode", "run", "-m", f"opencode-go/{reader}", "--agent", "plan", prompt],
                                 cwd=folder, capture_output=True, text=True, timeout=600)
            if "usage limit" in run.stdout + run.stderr:
                if not stopped.is_set():
                    print("usage limit reached: run again when it resets", flush=True)
                stopped.set()
                return
            text = re.sub(r"\x1b\[[0-9;]*m", "", run.stdout)
        except subprocess.TimeoutExpired:
            text = ""
        said = {}
        for line in text.splitlines():
            m = re.match(r"\s*(\d+)\s*[:.)-]\s*([A-Za-z_]+)", line)
            if m:
                said[int(m.group(1))] = m.group(2)
        if not said:
            print(f"{reader:16} {language[:2]} no answer", flush=True)
            return
        with lock:
            with open(o.out, "a", encoding="utf-8") as f:
                for i, r in enumerate(rs):
                    got = said.get(i + 1, "")
                    f.write(json.dumps({**r, "reader": reader, "read": got, "ok": got == r["id"]}, ensure_ascii=False) + "\n")
            ok = sum(said.get(i + 1) == r["id"] for i, r in enumerate(rs))
            print(f"{reader:16} {language[:2]} {ok}/{len(rs)}", flush=True)

    with ThreadPoolExecutor(o.jobs) as pool:
        list(pool.map(one, jobs))


if __name__ == "__main__":
    main()
