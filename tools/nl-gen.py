#!/usr/bin/env python3
"""Example sentences for the game's choices, written by several models through OpenCode.

Each choice of /meanings (kept by the CLI in ~/.config/fm-cli/meanings/<language>.json) is described to a model
in the game's own words, with a player persona, and the model writes a few sentences a player might type.
Only the game's descriptions go into a prompt: no exam sentence (tests/nl/fresh) is ever shown to a model.
The output is examples, never an exam. Rows go to tests/nl/gen/raw.jsonl; a (choice, language, model) already
there is not asked again.

  tools/nl-gen.py [--only Id,Id] [--models a,b] [--per 6] [--jobs 8]
"""
import argparse
import hashlib
import json
import os
import re
import subprocess
import tempfile
import threading
from concurrent.futures import ThreadPoolExecutor

MODELS = ["deepseek-v4-pro", "qwen4-max", "kimi-k3.1-pro", "glm-5.3", "gpt-6-luna", "gemini-4-argon", "mimo-v2.6-pro", "grok-4.7"]
OWN_TWEAKS = {"KeepItSimple", "MakeSomethingHappen", "ExpressYourself", "StickToThePlan", "EngageYourOpponent", "EaseOff"}
NAMES = ["Yılmaz", "Demir", "Kaya", "Şahin", "Öztürk", "Aydın", "Silva", "Müller", "Jensen", "Rossi", "Kowalski", "Diallo"]

PERSONAS = {
    "turkish": [
        "acelesi var, telefondan yazıyor, noktalama ve büyük harf umurunda değil",
        "maçı kaybediyor ve sinirli",
        "FM'e yeni başlamış, oyunun terimlerini bilmiyor, futbolu maç izleyerek biliyor",
        "yıllardır FM oynuyor, rahat ve kısa konuşuyor",
        "tribün dilinde, argo ve deyimlerle konuşuyor",
        "iki üç kelimeyle kesip atıyor",
    ],
    "english": [
        "in a hurry, typing on a phone, no capitals, sloppy punctuation",
        "losing the match and annoyed",
        "new to FM, does not know the game's terms, knows football from watching it",
        "a long-time FM player, relaxed and brief",
        "talks like a fan in the stands, slang and idioms",
        "says it in two or three words",
    ],
}

PROMPT = {
    "turkish": (
        "Football Manager oynayan sıradan bir Türk oyuncususun; {persona}. Maç sırasında asistanına yazıyorsun.\n"
        "İstediğin şey (oyunun kendi açıklaması): {what}\n"
        "{who}"
        "Bunu kendi ağzınla {n} farklı cümleyle yaz: kısa ve gündelik; bazıları yarım cümle, bazıları dolaylı (durumu anlatıp ne "
        "istediğini sezdir), bazıları argo. Oyunun terimini (\"{name}\") ve açıklamadaki kalıpları kopyalama.\n"
        "Her satıra bir cümle; numara, tırnak, açıklama yok; başka hiçbir şey yazma."
    ),
    "english": (
        "You are an ordinary Football Manager player; {persona}. You are typing to your assistant during a match.\n"
        "What you want (the game's own description): {what}\n"
        "{who}"
        "Write it {n} different ways in your own words: short and casual; some half sentences, some indirect (describe the situation "
        "and let what you want show), some slang. Do not copy the game's term (\"{name}\") or the description's phrases.\n"
        "One sentence per line; no numbers, quotes or notes; write nothing else."
    ),
}

WHO = {
    "turkish": "Bu tek bir oyuncu için: her cümlede oyuncunun adını kullan (soyadı yeter): {names}.\n",
    "english": "This is for one player: name him in each sentence (surname is enough): {names}.\n",
}

lock = threading.Lock()
stopped = threading.Event()
failed = [0]  # failures in a row: the usage limit can also show as requests that hang


def load(language):
    path = os.path.expanduser(f"~/.config/fm-cli/meanings/{language}.json")
    return json.load(open(path, encoding="utf-8"))


def is_reset(row):
    """A group's default ("Standard", "Balanced"): asked for as 'less of the other', so left out."""
    return row["Id"].endswith("None") or row["Id"] == "PI_NONE" or "Standard" in row["Id"]


def what(row, language):
    parts = [p for p in (row["GroupName"], row["Name"]) if p]
    return f"{' → '.join(parts)}: {row['Description']}"


def for_player(row):
    return row["Kind"] == "player" or row["Id"] in OWN_TWEAKS


def pick(seq, *key):
    h = int(hashlib.sha1("|".join(key).encode()).hexdigest(), 16)
    return seq[h % len(seq)]


def ask(model, prompt, folder):
    run = subprocess.run(
        ["opencode", "run", "-m", f"opencode-go/{model}", "--agent", "plan", prompt],
        cwd=folder, capture_output=True, text=True, timeout=150)
    if "usage limit" in run.stdout + run.stderr:
        raise SystemExit("usage limit reached: run again when it resets")
    text = re.sub(r"\x1b\[[0-9;]*m", "", run.stdout)
    lines = []
    for line in text.splitlines():
        line = line.strip().strip('"').strip()
        line = re.sub(r"^(\d+[.)]|[-*•])\s*", "", line)
        if not line or line.startswith(">") or len(line) > 160:
            continue
        lines.append(line)
    return lines, run.returncode


def main():
    a = argparse.ArgumentParser()
    a.add_argument("--only")
    a.add_argument("--models")
    a.add_argument("--languages", default="turkish,english")
    a.add_argument("--per", type=int, default=6)
    a.add_argument("--jobs", type=int, default=8)
    a.add_argument("--out", default="tests/nl/gen/raw.jsonl")
    o = a.parse_args()

    models = o.models.split(",") if o.models else MODELS
    only = set(o.only.split(",")) if o.only else None
    os.makedirs(os.path.dirname(o.out), exist_ok=True)
    done = set()
    if os.path.exists(o.out):
        for line in open(o.out, encoding="utf-8"):
            r = json.loads(line)
            done.add((r["kind"], r["group"], r["id"], r["language"], r["model"]))

    jobs = []
    for language in o.languages.split(","):
        for row in load(language):
            if only and row["Id"] not in only or is_reset(row):
                continue
            for model in models:
                key = (row["Kind"], row["Group"], row["Id"], language, model)
                if key not in done:
                    jobs.append((language, row, model))
    print(f"{len(jobs)} requests")

    folder = tempfile.mkdtemp(prefix="nl-gen-")

    def one(job):
        language, row, model = job
        persona = pick(PERSONAS[language], row["Id"], language, model)
        who = WHO[language].format(names=", ".join(pick([NAMES[i:] + NAMES[:i] for i in range(len(NAMES))], row["Id"], model)[:3])) if for_player(row) else ""
        prompt = PROMPT[language].format(persona=persona, what=what(row, language), who=who, n=o.per, name=row["Name"])
        if stopped.is_set():
            return
        try:
            lines, code = ask(model, prompt, folder)
        except SystemExit as e:
            if not stopped.is_set():
                print(e, flush=True)
            stopped.set()
            return
        except subprocess.TimeoutExpired:
            lines, code = [], -1
        with lock:
            failed[0] = 0 if lines else failed[0] + 1
            if failed[0] >= 5 and not stopped.is_set():
                print("5 failures in a row (usage limit?): run again later", flush=True)
                stopped.set()
            with open(o.out, "a", encoding="utf-8") as f:
                for s in lines[: o.per + 2]:
                    f.write(json.dumps({"kind": row["Kind"], "group": row["Group"], "id": row["Id"], "language": language,
                                        "model": model, "persona": persona, "text": s}, ensure_ascii=False) + "\n")
            print(f"{model:16} {language[:2]} {row['Id']:34} {len(lines):2}" + ("" if code == 0 else f"  exit {code}"), flush=True)

    with ThreadPoolExecutor(o.jobs) as pool:
        list(pool.map(one, jobs))


if __name__ == "__main__":
    main()
