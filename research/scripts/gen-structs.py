"""Builds the input of ApplyStructs.java from a DumpAll output: the layout of the Player, Ball, Anim and PlayerStats
structures, and which parameter or register of which function holds a player pointer.
Usage: python gen-structs.py outdir dumpdir [dumpdir...]   -> outdir/fields.tsv (struct, offset, type, name)
and outdir/params.tsv (function address, param number or register, struct).
Field names are the ones of the vault note "Reference/Carte memoire"; a field nobody named is f_<offset>, with the type
the code most often uses there. A player pointer is recognised by the offsets the function reads through it."""
import collections, glob, os, re, sys

STATS = ('attack defence balance stamina top_speed acceleration response agility dribble_accuracy dribble_speed '
         'short_pass_accuracy short_pass_speed long_pass_accuracy long_pass_speed shot_accuracy shot_power '
         'shot_technique free_kick_accuracy swerve heading jump hidden technique aggression').split()

# struct: {offset: (type, name)}
KNOWN = {
    'Player': {0x0: ('byte', 'id'), 0x4: ('Anim *', 'anim'), 0x10: ('byte', 'role'), 0x11: ('byte', 'slot'),
               0x12: ('byte', 'team'), 0x13: ('byte', 'camp'), 0x16: ('byte', 'state'), 0x18: ('short', 'state_timer'),
               0x1a: ('char', 'requested_state'), 0x1c: ('int', 'speed'), 0x26: ('ushort', 'facing'),
               0x28: ('ushort', 'run_direction'), 0x2c: ('ushort', 'heading'), 0x2e: ('ushort', 'wanted_direction'),
               0x30: ('ushort', 'touch_direction'), 0x48: ('byte', 'pass_receiver'), 0x4a: ('char', 'move_variant'),
               0x4c: ('byte', 'pass_kind'), 0x4d: ('byte', 'pass_gauge'), 0x54: ('int', 'run_speed'),
               0x58: ('int', 'max_speed'), 0x9c: ('int', 'skill_bits_or_aim_x'), 0xb0: ('uint', 'keys_held'),
               0xb4: ('uint', 'keys_pressed'), 0xe0: ('float', 'x'), 0xe4: ('float', 'height'), 0xe8: ('float', 'z'),
               0xfc: ('ushort', 'right_stick_angle'), 0xfe: ('ushort', 'left_stick_angle'),
               0x100: ('byte', 'right_stick_on'), 0x101: ('byte', 'left_stick_force'), 0x1dc: ('byte', 'formation_arrow'),
               0x1dd: ('byte', 'mode'), 0x1de: ('byte', 'submode'), 0x221: ('byte', 'pass_press_frames'),
               0x228: ('ushort', 'manual_pass_direction')},
    'Ball': {0x10: ('float', 'x'), 0x14: ('float', 'height'), 0x18: ('float', 'z'), 0x20: ('float', 'prev_x'),
             0x24: ('float', 'prev_height'), 0x28: ('float', 'prev_z'), 0x30: ('float', 'vertical_speed'),
             0x50: ('int', 'speed'), 0x58: ('ushort', 'direction'), 0x84: ('byte', 'kind'), 0xfc: ('int', 'prev_speed')},
    'Anim': {0x4: ('void *', 'descriptor'), 0x28: ('float', 'play_rate'), 0x2d: ('byte', 'foot'),
             0x30: ('ushort', 'anim_id'), 0x34: ('ushort', 'frame'), 0x38: ('float', 'time'), 0x3c: ('ushort', 'prev_anim_id')},
    'PlayerStats': {0x0: ('byte', 'foot_and_flags'), 0x1: ('byte', 'main_position'),
                    **{2 + i: ('byte', n) for i, n in enumerate(STATS)}},
}
SIZES = {'Player': 0x240, 'Ball': 0x1460, 'Anim': 0x40, 'PlayerStats': 0x348}
WIDTH = {'byte': 1, 'char': 1, 'undefined1': 1, 'bool': 1, 'short': 2, 'ushort': 2, 'undefined2': 2, 'int': 4,
         'uint': 4, 'float': 4, 'undefined4': 4, 'undefined': 1, 'Anim *': 4, 'void *': 4, 'code': 4, 'longlong': 8}
STRONG = {0x9c, 0xb0, 0xb4, 0xe0, 0xe8, 0x1dd, 0x1de}
WEAK = {0x10, 0x11, 0x12, 0x13, 0x16, 0x18, 0x1c, 0x26, 0x28, 0x2c}
REGS = {'unaff_ESI': 'ESI', 'unaff_EDI': 'EDI', 'unaff_EBX': 'EBX', 'unaff_EBP': 'EBP', 'in_EAX': 'EAX',
        'in_ECX': 'ECX', 'in_EDX': 'EDX'}


def num(s):
    return int(s, 16) if s.startswith('0x') else int(s)


def functions(dirs):
    for d in dirs:
        for path in glob.glob(os.path.join(d, 'c', '*.c')):
            for block in open(path, encoding='utf8', errors='replace').read().split('\n//=== '):
                head, _, body = block.lstrip('/= ').partition('\n')
                yield int(head.split()[0], 16), body


def accesses(body, var, unit):
    """(offset, type) of every access through var; unit = size of what var points to (1 for an int or a byte pointer)."""
    v = re.escape(var)
    for t, o in re.findall(r'\*\((\w+) \*\)\((?:\(int\))?%s \+ (0x[0-9a-f]+|\d+)\)' % v, body):
        yield num(o), t
    for t, o in re.findall(r'\*\((\w+) \*\)\(%s \+ (0x[0-9a-f]+|\d+)\)' % v, body) if unit != 1 else []:
        yield num(o) * unit, t
    for o in re.findall(r'(?<![\w.])%s\[(0x[0-9a-f]+|\d+)\]' % v, body):
        yield num(o) * unit, None


def main():
    out, dirs = sys.argv[1], sys.argv[2:]
    types = collections.defaultdict(collections.Counter)
    params = {}
    for addr, body in functions(dirs):
        # Outside the match code (and the protected bodies) other objects pass the test below.
        if 0x690000 <= addr < 0x3D5D000:
            continue
        signature = body.partition('\n{')[0]
        candidates = [(var, reg, 1) for var, reg in REGS.items() if var in body]
        for i, (t, star) in enumerate(re.findall(r'(\w+) (\**)param_(?:\d)', signature)):
            unit = WIDTH.get(t, 4) if star else 1
            candidates.append((f'param_{i + 1}', str(i + 1), unit))
        for var, where, unit in candidates:
            found = list(accesses(body, var, unit))
            offsets = {o for o, _ in found}
            if len(offsets) < 3 or max(offsets) >= SIZES['Player'] or not offsets & STRONG or not offsets & WEAK:
                continue
            params[(addr, where)] = 'Player'
            for o, t in found:
                if t in WIDTH:
                    types[o][t] += 1

    with open(os.path.join(out, 'fields.tsv'), 'w', encoding='utf8', newline='\n') as f:
        for struct, known in KNOWN.items():
            fields = dict(known)
            if struct == 'Player':
                taken = {b for o, (t, _) in fields.items() for b in range(o, o + WIDTH[t])}
                for o in sorted(types):
                    t = types[o].most_common(1)[0][0]
                    if o < SIZES[struct] and not taken & set(range(o, o + WIDTH[t])):
                        fields[o] = (t.replace('undefined4', 'int').replace('undefined2', 'short').replace('undefined1', 'byte'),
                                     f'f_{o:x}')
                        taken |= set(range(o, o + WIDTH[t]))
            f.write(f'{struct}\tsize\t{SIZES[struct]:x}\t\n')
            for o, (t, n) in sorted(fields.items()):
                f.write(f'{struct}\t{o:x}\t{t}\t{n}\n')
    with open(os.path.join(out, 'params.tsv'), 'w', encoding='utf8', newline='\n') as f:
        for (addr, where), struct in sorted(params.items()):
            f.write(f'{addr:X}\t{where}\t{struct}\n')
    print(len(params), 'player pointers in', len({a for a, _ in params}), 'functions')


if __name__ == '__main__':
    main()
