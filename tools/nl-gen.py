#!/usr/bin/env python3
"""Example sentences for the game's choices, written by several models through OpenCode.

Each choice of /meanings (kept by the CLI in ~/.config/fm-cli/meanings/<language>.json) is described to a model
in the game's own words, with a player persona, and the model writes a few sentences a player might type.
Only the game's descriptions go into a prompt: no exam sentence (tests/nl/fresh) is ever shown to a model.
The output is examples, never an exam. Rows go to tests/nl/gen/raw.jsonl; a (choice, language, model) already
there is not asked again.

  tools/nl-gen.py [--only Id,Id] [--models a,b] [--per 6] [--batch 5] [--jobs 8]

Several choices go in one request (--batch), numbered; the answer's lines start with the choice's number.
FAST are the models for that: cheap on the usage limit (the thinking ones used it up in an hour, 3 Dec).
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
FAST = ["deepseek-v4.1-flash", "qwen3.8-flash", "glm-5.3-flash"]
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

BATCH = {
    "turkish": (
        "Football Manager oynayan sıradan bir Türk oyuncususun; {persona}. Maç sırasında asistanına yazıyorsun.\n"
        "Aşağıda numaralı istekler var (oyunun kendi açıklamasıyla). Her biri için kendi ağzınla {n} farklı cümle yaz: kısa ve "
        "gündelik; bazıları yarım cümle, bazıları dolaylı (durumu anlatıp ne istediğini sezdir), bazıları argo. Oyunun terimini "
        "ve açıklamadaki kalıpları kopyalama. [oyuncu] yazanlar tek bir oyuncu için: her cümlede bir oyuncu adı kullan ({names}).\n"
        "Her satır isteğin numarasıyla başlasın, şöyle: 3: cümle. Başka hiçbir şey yazma.\n\n{items}"
    ),
    "english": (
        "You are an ordinary Football Manager player; {persona}. You are typing to your assistant during a match.\n"
        "Below are numbered things you want (the game's own descriptions). For each write {n} different sentences in your own words: "
        "short and casual; some half sentences, some indirect (describe the situation and let what you want show), some slang. "
        "Do not copy the game's terms or the descriptions' phrases. Those marked [player] are for one player: name a player in each "
        "sentence ({names}).\nStart every line with the number, like this: 3: sentence. Write nothing else.\n\n{items}"
    ),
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


def ask_raw(model, prompt, folder):
    run = subprocess.run(
        ["opencode", "run", "-m", f"opencode-go/{model}", "--agent", "plan", prompt],
        cwd=folder, capture_output=True, text=True, timeout=240)
    if "usage limit" in run.stdout + run.stderr:
        raise SystemExit("usage limit reached: run again when it resets")
    return re.sub(r"\x1b\[[0-9;]*m", "", run.stdout), run.returncode


def main():
    a = argparse.ArgumentParser()
    a.add_argument("--only")
    a.add_argument("--models")
    a.add_argument("--languages", default="turkish,english")
    a.add_argument("--per", type=int, default=6)
    a.add_argument("--batch", type=int, default=5)
    a.add_argument("--jobs", type=int, default=3)
    a.add_argument("--out", default="tests/nl/gen/raw.jsonl")
    o = a.parse_args()

    models = o.models.split(",") if o.models else FAST
    only = set(o.only.split(",")) if o.only else None
    os.makedirs(os.path.dirname(o.out), exist_ok=True)
    done = set()
    if os.path.exists(o.out):
        for line in open(o.out, encoding="utf-8"):
            r = json.loads(line)
            done.add((r["kind"], r["group"], r["id"], r["language"], r["model"]))

    todo = {}
    for language in o.languages.split(","):
        for row in load(language):
            if only and row["Id"] not in only or is_reset(row):
                continue
            for model in models:
                if (row["Kind"], row["Group"], row["Id"], language, model) not in done:
                    todo.setdefault((language, model), []).append(row)
    jobs = [(language, model, rows[i:i + o.batch]) for (language, model), rows in todo.items() for i in range(0, len(rows), o.batch)]
    print(f"{len(jobs)} requests", flush=True)

    folder = tempfile.mkdtemp(prefix="nl-gen-")

    def one(job):
        language, model, rows = job
        if stopped.is_set():
            return
        persona = pick(PERSONAS[language], rows[0]["Id"], language, model)
        names = ", ".join(pick([NAMES[i:] + NAMES[:i] for i in range(len(NAMES))], rows[0]["Id"], model)[:4])
        tag = {"turkish": "[oyuncu] ", "english": "[player] "}[language]
        items = "\n".join(f"{i + 1}. {tag if for_player(r) else ''}{what(r, language)}" for i, r in enumerate(rows))
        prompt = BATCH[language].format(persona=persona, n=o.per, names=names, items=items)
        try:
            text, code = ask_raw(model, prompt, folder)
        except SystemExit as e:
            if not stopped.is_set():
                print(e, flush=True)
            stopped.set()
            return
        except subprocess.TimeoutExpired:
            text, code = "", -1
        got = {}
        for line in text.splitlines():
            m = re.match(r"\s*(\d+)\s*[:.)-]\s*(.+)", line)
            if not m or not 1 <= int(m.group(1)) <= len(rows):
                continue
            sentence = m.group(2).strip().strip('"').strip()
            if 0 < len(sentence) <= 160:
                got.setdefault(int(m.group(1)), []).append(sentence)
        with lock:
            failed[0] = 0 if got else failed[0] + 1
            if failed[0] >= 5 and not stopped.is_set():
                print("5 failures in a row (usage limit?): run again later", flush=True)
                stopped.set()
            with open(o.out, "a", encoding="utf-8") as f:
                for i, row in enumerate(rows):
                    for sentence in got.get(i + 1, [])[: o.per + 2]:
                        f.write(json.dumps({"kind": row["Kind"], "group": row["Group"], "id": row["Id"], "language": language,
                                            "model": model, "persona": persona, "text": sentence}, ensure_ascii=False) + "\n")
            print(f"{model:20} {language[:2]} {len(rows)} choices, {sum(len(v) for v in got.values()):3} sentences"
                  + ("" if code == 0 else f"  exit {code}"), flush=True)

    with ThreadPoolExecutor(o.jobs) as pool:
        list(pool.map(one, jobs))


if __name__ == "__main__":
    main()
