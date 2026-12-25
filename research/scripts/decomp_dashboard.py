"""Builds the vault note 'Tableau de bord décompilation' from a FunctionCensus.java output and the two label files.
Usage: python decomp_dashboard.py census.txt out.md ghidra-labels.csv ghidra-labels-guess.csv"""
import csv, datetime, os, re, sys
census, out, labels, guesses = sys.argv[1:5]
F, T = set(), {}
for l in open(census, encoding='utf8'):
    p = l.split()
    if p[0] == 'F': F.add(int(p[1], 16))
    elif p[0] == 'T': T[int(p[1], 16)] = int(p[2])
def read_labels(path):
    rows = [r for r in csv.reader(open(path, encoding='utf-8-sig')) if r and r[0] == 'f']
    return {int(r[1], 16): r[3] if len(r) > 3 else '' for r in rows}
named, guessed = read_labels(labels), read_labels(guesses)
N, G = F & named.keys(), F & guessed.keys() - named.keys()
high = sum(1 for a in N if named[a].startswith('[haute]'))
medium = sum(1 for a in N if named[a].startswith('[moyenne]'))
outside = len((named.keys() | guessed.keys()) - F)
def pct(a, b): return f"{100*a/b:.1f} %".replace('.', ',') if b else "-"
rows = []
slices = [(b, b + 0x80000, f"`0x{b:X}`") for b in range(0x400000, 0xC00000, 0x80000)]
slices.append((0xC00000, 1 << 32, "`0xC00000` et au-delà (hors `.text`, dont la protection)"))
for lo, hi, title in slices:
    f, n, g = (sum(1 for a in s if lo <= a < hi) for s in (F, N, G))
    if f: rows.append(f"| {title} | {f} | {n} | {g} | {pct(n, f)} |")
top = sorted(((c, a) for a, c in T.items() if a in F and a not in N and a not in G), reverse=True)[:15]
today = datetime.date.today()
# The earlier rows of the history are kept from the note being replaced.
old = open(out, encoding='utf8').read() if os.path.exists(out) else ''
history = [h for h in re.findall(r'^\| \d{4}-\d\d-\d\d \| \d+ \| \d+ \| \d+ \|$', old, re.M) if not h.startswith(f"| {today} ")]
history = "\n".join(history + [f"| {today} | {len(N)} | {len(G)} | {len(F)} |"])
note = f"""# Tableau de bord décompilation

Généré le {today} par `research/scripts/decomp_dashboard.py` à partir de `FunctionCensus.java` et des étiquettes `ghidra-labels.csv` / `ghidra-labels-guess.csv` ([[Fonctions connues]], [[Ghidra et protection]]).

## Chiffres

| | | |
|---|---|---|
| **Fonctions totales** (projet Ghidra, analyse automatique complète) | **{len(F)}** | |
| **Fonctions nommées** (`ghidra-labels.csv`) | **{len(N)}** | **{pct(len(N), len(F))}** |
| dont confiance haute | {high} | {pct(high, len(F))} |
| dont confiance moyenne | {medium} | {pct(medium, len(F))} |
| dont confiance non notée | {len(N) - high - medium} | {pct(len(N) - high - medium, len(F))} |
| Fonctions devinées (`ghidra-labels-guess.csv`, confiance basse), en plus | {len(G)} | {pct(len(G), len(F))} |
| Ni nommées ni devinées | {len(F) - len(N) - len(G)} | {pct(len(F) - len(N) - len(G), len(F))} |

Limites : « nommée » veut dire lue, pas vérifiée en jeu. {outside} fonctions étiquetées ne sont pas dans le projet Ghidra à cette adresse et ne sont pas comptées.

Décompilation brute : `DumpAll.java` a sorti 35 174 fonctions de l'exe (33 échecs) et 7 120 du code protégé lu dans le jeu en cours (27 échecs) la nuit du 2026-12-22. Ce n'est pas une mesure de ce qui est compris.

## Évolution

| Date | Nommées | Devinées | Total |
|---|---|---|---|
{history}

Ancien comptage, non comparable (fonctions créées à la main dans un projet Ghidra non analysé, sur 26 778 cibles de `CALL`) : 765 (2026-12-19 18:28), 994 (19:40), 1 045 (20:04), 1 125 (2026-12-21, dont 454 nommées).

## Par tranche de 512 ko

| Tranche | Fonctions | Nommées | Devinées | Part nommée |
|---|---|---|---|---|
""" + "\n".join(rows) + """

## Les 15 plus appelées encore sans nom

| Adresse | Appels directs |
|---|---|
""" + "\n".join(f"| `0x{a:X}` | {c} |" for c, a in top) + "\n"
open(out, 'w', encoding='utf8', newline='\n').write(note)
