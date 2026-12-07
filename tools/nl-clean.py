#!/usr/bin/env python3
"""Compares models on the held (or final) sentences the shipped mpnet-l-q never saw in training.

Its training (816245d) took 70% of that day's sentences by a hash of the text, some of them held or
final today. Clean: not among what it saw and not near any of it (trigram cosine < 0.65).

  tools/nl-clean.py held DIR...   # the first model is the one the others are paired against
"""
import json,sys,subprocess,hashlib,importlib.util,os
sys.path.insert(0,'tools'); import nl_family as nf
sp=importlib.util.spec_from_file_location('sc','tools/nl-score.py'); sc=importlib.util.module_from_spec(sp); sp.loader.exec_module(sc)
split=sys.argv[1]; rev='816245d'
def oldheld(t): return int(hashlib.sha1(t.encode()).hexdigest(),16)%10<3
seen=set()
for f in subprocess.run(['git','ls-tree','-r','--name-only',rev,'tests/nl'],capture_output=True,text=True).stdout.split():
    tr='/train/' in f
    if f.endswith('.jsonl') and (tr or f.count('/')==2):
        for l in subprocess.run(['git','show',f'{rev}:{f}'],capture_output=True,text=True).stdout.splitlines():
            if l.strip():
                c=json.loads(l); t=c.get('tr') or c.get('en')
                if tr or not oldheld(t): seen.add(t)
sg=[nf.grams(t) for t in seen]
def isclean(t):
    if t in seen: return False
    g=nf.grams(t); return max(nf.cosine(g,o) for o in sg)<nf.SAME
import functools; isclean=functools.lru_cache(None)(isclean)
sets=sc.load('all')
base=[c for c in sets['base'] if c['split']==split]
for c in base: c['clean']=isclean(c['text'])
src={}
for f in sorted(sc.CASES.glob('*.jsonl')):
    for n,l in enumerate(f.read_text().splitlines(),1):
        if l.strip(): x=json.loads(l); src[f'{f.name}:{n}']=x.get('tr') or x.get('en')
raw=[json.loads(l) for l in sc.EXPANDED.read_text().splitlines()]
noisy=[]
for c,r in zip(sets['expanded'],raw):
    if c['split']==split:
        c['clean']=isclean(src[r['from']]); noisy.append(c)
store={}
for m in sys.argv[2:]:
    for name,cs in (('base',base),('noisy',noisy)):
        outs,took=sc.run_router(f"cli/fm/bin/Debug/net10.0/fmcli __route --model {m}",[c['text'] for c in cs])
        rows=[(c,*sc.judge(c,o)[:2],sc.recall(c,o,3) if c.get('call') is not None else None) for c,o in zip(cs,outs)]
        store[(m,name)]=rows
        for lab,rs in (('all',rows),('clean',[r for r in rows if r[0]['clean']])):
            n=len(rs); r3=[r[3] for r in rs if r[3] is not None]
            print(f"{os.path.basename(m):14} {name:6} {lab:6} n={n:5} top1={100*sum(r[1] for r in rs)/n:5.1f} r3={100*sum(map(bool,r3))/len(r3):5.1f} args={100*sum(r[2] for r in rs)/n:5.1f}",flush=True)
ms=sys.argv[2:]
for m in ms[1:]:
    for name in('base','noisy'):
        a=[r for r in store[(ms[0],name)] if r[0]['clean']];b=[r for r in store[(m,name)] if r[0]['clean']]
        print('paired clean',name,os.path.basename(m),'vs',os.path.basename(ms[0]),'won',sum(y[1] and not x[1] for x,y in zip(a,b)),'lost',sum(x[1] and not y[1] for x,y in zip(a,b)))
