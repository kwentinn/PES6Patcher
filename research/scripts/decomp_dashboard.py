"""Builds the vault note 'Tableau de bord décompilation' from a FunctionCensus.java output.
Usage: python decomp_dashboard.py census.txt out.md [labels.csv]"""
import sys, datetime
cen, out = sys.argv[1], sys.argv[2]
labels = sys.argv[3] if len(sys.argv) > 3 else None
F, T = {}, {}
for l in open(cen, encoding='utf8'):
    p = l.split()
    if p[0] == 'F': F[int(p[1], 16)] = p[3]
    elif p[0] == 'T': T[int(p[1], 16)] = int(p[2])
named = sum(1 for n in F.values() if not (n.startswith('FUN_') or n.startswith('thunk_FUN_')))
read_targets = sum(1 for a in T if a in F)
csv_f = csv_d = 0
if labels:
    for l in open(labels, encoding='utf8'):
        k = l.split(',')[0]
        csv_f += k == 'f'; csv_d += k == 'd'
def pct(a, b): return f"{100*a/b:.1f} %" if b else "-"
rows = []
for base in range(0x400000, 0xC00000, 0x80000):
    t = [a for a in T if base <= a < base + 0x80000]
    f = [a for a in F if base <= a < base + 0x80000]
    n = sum(1 for a in f if not (F[a].startswith('FUN_') or F[a].startswith('thunk_FUN_')))
    if t or f: rows.append(f"| `0x{base:X}` | {len(t)} | {len(f)} | {n} | {pct(len(f), len(t))} |")
top = sorted(((c, a) for a, c in T.items() if a not in F), reverse=True)[:15]
note = f"""# Tableau de bord décompilation

Généré le {datetime.date.today()} par `research/scripts/decomp_dashboard.py` (branche `night-decomp-1221`) à partir de `FunctionCensus.java` ([[Fonctions connues]], [[Ghidra et protection]]). Recensement relancé après chaque lot de lecture ; les chiffres d'avant le 2026-12-21 (825 lues sur 19 263) viennent d'un autre filtre et ne se comparent pas.

## Chiffres

| | |
|---|---|
| **Fonctions totales** (cibles distinctes d'un `CALL` direct `E8` dans `.text`) | **{len(T)}** |
| **Fonctions décompilées** (créées dans le projet Ghidra, donc lues) | **{len(F)}** ({pct(len(F), len(T))} du total) |
| dont cibles d'un `CALL` direct | {read_targets} |
| dont nommées (autre nom que `FUN_` / `thunk_FUN_`) | {named} |
| lignes de `ghidra-labels.csv` (fonctions / données) | {csv_f} / {csv_d} |

Limites : le total ne compte que les fonctions appelées par `E8` (pas les appels indirects ni les tables de saut) ; les fonctions de la protection (relais `jmp [0x44xxxxxx]`) en font partie.

## Évolution

| Recensement | Fonctions décompilées |
|---|---|
| 2026-12-19 18:28 | 765 |
| 2026-12-19 19:40 | 994 |
| 2026-12-19 20:04 | 1045 |
| {datetime.date.today()} (après la nuit du 12-21) | {len(F)} |

## Par tranche de 512 ko

| Tranche | Cibles d'appel | Décompilées | Nommées | Part lue |
|---|---|---|---|---|
""" + "\n".join(rows) + """

## Les 15 plus appelées encore non lues

| Adresse | Appelants |
|---|---|
""" + "\n".join(f"| `0x{a:X}` | {c} |" for c, a in top) + "\n"
open(out, 'w', encoding='utf8', newline='\n').write(note)
