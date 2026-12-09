using PES6Patcher.Core.Patching;

namespace Pes6Research;

/// <summary>
/// Reaction delay when the ball changes side (prototype, 2026-12-09): the off-ball players took 0.3 to 0.7 s to turn when the other team won
/// the ball, 1.5 s in real matches. The function setting a player's place (set_target 0x4C9DC0: player, x, z; cdecl, returns nothing, acts
/// on state 7 only) gets a cave first: for a player placing himself (state 7), in play, when the byte "the other side has the ball" of his
/// team changed less than N frames ago, the call returns at once: he keeps going to the place he had, then turns. N = base + (99 - reaction)
/// x per / 2, in match-timer frames (the timer counts frames, so at x2 speed a frame is 2/60 s of play: halve the values). The cave keeps, per
/// team, the last byte seen and the frame it changed (set_target is called about 100 times a second per team, so the change is seen within a
/// frame or two). Chained in front of what the function's start went to (the Spread or Box rush caves of the installed exe, or its own start).
/// </summary>
static class ReactCommand
{
    public static readonly string[] Switches = ["Revert"];
    public const string Usage = "react [-Base 30] [-Per 2] [-Revert]\n" +
                                "                                                 off-ball reaction delay after a change of side, written into the running game";

    const int Entry = 0x4C9DC0, Players = 0x3BDC980, OtherSideHasBall = 0x3BE09E7, RestartState = 0x3BE0AA4, MatchTimer = 0x3A87258,
        Reaction = 0x3BCF5B0;
    static readonly byte[] StartBytes = [0x56, 0x8B, 0x74, 0x24, 0x08];   // push esi ; mov esi,[esp+8]
    static readonly byte[] Signature = "RCT1"u8.ToArray();
    const int StateSize = 0x20;   // +0 last byte seen per team, +4 / +8 frame of the change per team, +0xC signature, +0x10 the entry's previous 5 bytes

    public static int Run(Options o, string processName)
    {
        var baseFrames = o.Int("Base", 30);
        var per = o.Int("Per", 2);
        var revert = o.Flag("Revert");
        o.CheckAllUsed();
        if (baseFrames is < 0 or > 600 || per is < 0 or > 20) throw new ToolException("-Base 0 to 600, -Per 0 to 20 (half frames per reaction point under 99)");

        if (!GameProcess.IsRunning(processName)) throw new ToolException($"{processName} is not running.");
        using var game = GameProcess.Open(processName, write: true);

        var live = game.Read(Entry, 5);
        int ours = 0, ourCode = 0;   // the state and the code of our cave, when the entry jumps to it
        if (live[0] == 0xE9)
        {
            var target = Entry + 5 + BitConverter.ToInt32(live, 1);
            var near = game.ReadOrZero((uint)target, 0x200);
            for (var i = 0; i + 0x10 <= near.Length; i += 16)
                if (near.AsSpan(i + 0xC, 4).SequenceEqual(Signature)) { ours = target + i; ourCode = target; break; }
        }
        if (revert)
        {
            if (ours == 0) { Console.WriteLine("the reaction delay is not in the game: nothing to put back"); return 0; }
            game.Write(Entry, game.Read((uint)(ours + 0x10), 5));
            Console.WriteLine("reaction delay put back as it was (its cave is left in place, unused)");
            return 0;
        }

        // what the start went to before us: our own previous cave's saved bytes, another cave, or the function's own start
        var before = ours != 0 ? game.Read((uint)(ours + 0x10), 5) : live;
        int? next = before[0] == 0xE9 ? Entry + 5 + BitConverter.ToInt32(before, 1) : null;
        if (next == null && !before.AsSpan().SequenceEqual(StartBytes))
            throw new ToolException($"0x{Entry:X} holds neither the game's start nor a jump: {Convert.ToHexString(before)}");

        var codeSize = Build(0, baseFrames, per, next, 0).Length;
        // our cave already there (same code size: only the numbers change) is rewritten in place, its state kept; else a new one
        var reuse = ours != 0 && ours - ourCode == codeSize;
        var cave = reuse ? ourCode : FindFreeSpace(game, codeSize + StateSize);
        var code = Build(cave, baseFrames, per, next, cave + codeSize);
        if (reuse) game.Write((uint)cave, code);
        else
        {
            var state = new byte[StateSize];
            Signature.CopyTo(state, 0xC);
            before.CopyTo(state, 0x10);
            game.Write((uint)cave, [.. code, .. state]);
            game.MakeWritable((uint)cave, code.Length + StateSize);   // the cave keeps its state next to its code
        }
        game.Write(Entry, CodeBuilder.JumpPatch(Entry, cave, 5));
        var ok = game.Read(Entry, 5)[0] == 0xE9 && game.Read((uint)cave, code.Length).AsSpan().SequenceEqual(code);
        Console.WriteLine(ok
            ? $"reaction delay at 0x{cave:X} (then {(next is int n ? $"0x{n:X}" : "the function's start")}): base {baseFrames} + (99 - reaction) x {per} / 2 frames " +
              $"(reaction 95: {baseFrames + 4 * per / 2}, 75: {baseFrames + 24 * per / 2}, 50: {baseFrames + 49 * per / 2})"
            : "NOT in place afterwards");
        return ok ? 0 : 1;
    }

    static byte[] Build(int at, int baseFrames, int per, int? next, int state)
    {
        var code = new CodeBuilder(at);
        code.Bytes(0x60);                                                   // pushad   (the player is now at [esp+0x24])
        code.Bytes(0x8B, 0x74, 0x24, 0x24);                                 // mov esi,[esp+0x24]
        code.Bytes(0x0F, 0xB6, 0x46, 0x12);                                 // movzx eax,byte [esi+0x12]   (his team)
        code.Bytes(0x83, 0xF8, 0x01);                                       // cmp eax,1
        code.JumpNear(0x87, "done");                                        // ja done
        // the change of side is followed for every call (stops included), so a change during a stop is not taken for one after it
        code.Bytes([0x8A, 0x90], OtherSideHasBall);                         // mov dl,[eax+other side has the ball]
        code.Bytes([0x3A, 0x90], state);                                    // cmp dl,[eax+state]   (the last byte seen)
        code.Jump(0x74, "same");                                            // je same
        code.Bytes([0x88, 0x90], state);                                    // mov [eax+state],dl
        code.Bytes([0x8B, 0x0D], MatchTimer);                               // mov ecx,[timer]
        code.Bytes([0x89, 0x0C, 0x85], state + 4);                          // mov [eax*4+state+4],ecx   (the frame of the change)
        code.Bytes([0x80, 0x3D], RestartState).Bytes(0x00);                 // cmp byte [restart],0
        code.Jump(0x74, "same");                                            // je same
        code.Bytes([0xC7, 0x04, 0x85], state + 4).Bytes(0x00, 0x00, 0x00, 0x80);  // mov dword [eax*4+state+4],0x80000000   (changed in a stop: no delay)
        code.Mark("same");
        code.Bytes(0x80, 0x7E, 0x16, 0x07);                                 // cmp byte [esi+0x16],7   (placing himself)
        code.JumpNear(0x85, "done");                                        // jne done
        code.Bytes([0x80, 0x3D], RestartState).Bytes(0x00);                 // cmp byte [restart],0
        code.JumpNear(0x85, "done");                                        // jne done   (a stop)
        code.Bytes(0x0F, 0xB6, 0xC8);                                       // movzx ecx,al
        code.Bytes(0xC1, 0xE1, 0x05);                                       // shl ecx,5
        code.Bytes(0x0F, 0xB6, 0x56, 0x11);                                 // movzx edx,byte [esi+0x11]
        code.Bytes(0x01, 0xD1);                                             // add ecx,edx
        code.Bytes(0x69, 0xC9, 0x48, 0x03, 0x00, 0x00);                     // imul ecx,ecx,0x348   (his stats)
        code.Bytes([0x8B, 0x89], Reaction);                                 // mov ecx,[ecx+reaction]
        code.Bytes(0x83, 0xE1, 0x7F);                                       // and ecx,0x7F
        code.Bytes(0xBA, 0x63, 0x00, 0x00, 0x00);                           // mov edx,99
        code.Bytes(0x29, 0xCA);                                             // sub edx,ecx
        code.Jump(0x79, "positive");                                        // jns positive
        code.Bytes(0x31, 0xD2);                                             // xor edx,edx
        code.Mark("positive");
        code.Bytes([0x69, 0xD2], per);                                      // imul edx,edx,per
        code.Bytes(0xD1, 0xFA);                                             // sar edx,1   (per is in half frames)
        code.Bytes([0x81, 0xC2], baseFrames);                               // add edx,base   (N, his delay)
        code.Bytes([0x8B, 0x0D], MatchTimer);                               // mov ecx,[timer]
        code.Bytes([0x2B, 0x0C, 0x85], state + 4);                          // sub ecx,[eax*4+state+4]   (frames since the change)
        code.Bytes(0x39, 0xD1);                                             // cmp ecx,edx
        code.Jump(0x73, "done");                                            // jae done   (unsigned: the timer going back counts as long ago)
        code.Bytes(0x61);                                                   // popad
        code.Bytes(0xC3);                                                   // ret   (keeps the place he had)
        code.Mark("done");
        code.Bytes(0x61);                                                   // popad
        if (next is int n) code.JumpTo(n);                                  // jmp what the start went to
        else
        {
            code.Bytes(StartBytes);                                         // the start, replayed
            code.JumpTo(Entry + 5);
        }
        var bytes = code.Build();
        return [.. bytes, .. new byte[(16 - bytes.Length % 16) % 16]];      // the state starts 16-aligned after the code
    }

    /// <summary>A 16-aligned place in the last run of 0xCC padding of the game's code that holds it, 16 bytes into the run.</summary>
    static int FindFreeSpace(GameProcess game, int size)
    {
        const uint start = 0x401000, end = 0x800000;
        var memory = new byte[end - start];
        for (uint done = 0; done < memory.Length; done += 0x10000)
        {
            var chunk = new byte[Math.Min(0x10000, memory.Length - (int)done)];
            if (game.TryRead(start + done, chunk)) chunk.CopyTo(memory, done);
        }
        var best = 0;
        for (var i = 0; i < memory.Length;)
        {
            if (memory[i] != 0xCC) { i++; continue; }
            var from = i;
            while (i < memory.Length && memory[i] == 0xCC) i++;
            var a = ((int)start + from + 16 + 15) / 16 * 16;
            if (a + size + 16 <= (int)start + i) best = a;
        }
        return best != 0 ? best : throw new ToolException("no run of 0xCC padding is big enough in the game's code");
    }
}
