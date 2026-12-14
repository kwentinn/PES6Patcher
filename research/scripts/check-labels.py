"""Checks research/ghidra-labels.csv: every row parses, no address or function name is used twice.
Usage: python research/scripts/check-labels.py [path]   (exit code 1 on a problem)"""
import csv, sys, collections
path = sys.argv[1] if len(sys.argv) > 1 else "research/ghidra-labels.csv"
rows = list(csv.reader(open(path, encoding="utf-8", newline="")))
funcs = [r for r in rows if r and r[0] == "f"]
bad = [r for r in funcs if len(r) < 3]
addr = collections.Counter(r[1].upper().lstrip("0") for r in funcs if len(r) > 2)
name = collections.Counter(r[2] for r in funcs if len(r) > 2)
problems = ([("short row", r) for r in bad]
            + [("address twice", a) for a, n in addr.items() if n > 1]
            + [("name twice", a) for a, n in name.items() if n > 1])
for p in problems:
    print(*p)
print(f"{len(funcs)} function rows, {len(problems)} problem(s)")
sys.exit(1 if problems else 0)
