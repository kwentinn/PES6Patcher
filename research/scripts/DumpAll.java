// Decompiles EVERY function of an analysed project (gp6t) in parallel, and writes an index of what each one touches.
// Run with -readOnly: names of research/ghidra-labels.csv and the functions missing at CALL targets are made in memory.
// Args: labels csv, output folder, threads [, image.bin of the running game (dump-image.py), relays.txt "from slot target"].
// With PES6_STRUCTS = the folder of gen-structs.py, ApplyStructs.java runs first.
// With the image: the protection sections take their run-time bytes, a function is made at every relay target
// (named prot_<from>), and only the functions of those sections and of those targets are written.
// Output: c/<zone>.c (one file per 64 KB of code, a header "//=== <address> <name> <size>" before each function; a zone
// whose file exists is skipped, so an interrupted run resumes) and index.tsv, one line per function:
// address, name, size, callers, callees, data addresses read or written (w: prefix = written), float/int constants from
// .rdata, strings.
import ghidra.app.cmd.function.CreateFunctionCmd;
import ghidra.app.decompiler.*;
import ghidra.app.script.GhidraScript;
import ghidra.program.model.address.*;
import ghidra.program.model.data.*;
import ghidra.program.model.listing.*;
import ghidra.program.model.mem.*;
import ghidra.program.model.symbol.*;
import java.io.*;
import java.nio.charset.StandardCharsets;
import java.nio.file.*;
import java.util.*;
import java.util.concurrent.*;

public class DumpAll extends GhidraScript {
    @Override
    protected void run() throws Exception {
        String[] args = getScriptArgs();
        Path out = Paths.get(args[1]);
        Files.createDirectories(out.resolve("c"));
        int threads = Integer.parseInt(args[2]);
        FunctionManager fm = currentProgram.getFunctionManager();

        MemoryBlock text = null;
        for (MemoryBlock m : currentProgram.getMemory().getBlocks()) if (m.isExecute() && text == null) text = m;
        long s = text.getStart().getOffset(), e = text.getEnd().getOffset();
        for (MemoryBlock m : currentProgram.getMemory().getBlocks())
            println("BLOCK " + m.getName() + " " + m.getStart() + " " + m.getEnd() + (m.isExecute() ? " X" : ""));

        // Functions at the E8 targets the analysis missed.
        byte[] buf = new byte[(int) (e - s + 1)];
        text.getBytes(text.getStart(), buf);
        TreeSet<Long> targets = new TreeSet<>();
        for (int i = 0; i + 5 <= buf.length; i++) {
            if ((buf[i] & 0xFF) != 0xE8) continue;
            int v = (buf[i + 1] & 0xFF) | ((buf[i + 2] & 0xFF) << 8) | ((buf[i + 3] & 0xFF) << 16) | ((buf[i + 4] & 0xFF) << 24);
            long t = (s + i + 5 + v) & 0xFFFFFFFFL;
            if (t >= s && t <= e && (t & 0xF) == 0) targets.add(t);
        }
        int made = 0;
        for (long t : targets) {
            if (monitor.isCancelled()) break;
            Address a = toAddr(t);
            if (fm.getFunctionContaining(a) != null) continue;
            int prev = t > s ? buf[(int) (t - s - 1)] & 0xFF : 0xCC;
            if (prev != 0xCC && prev != 0x90 && prev != 0xC3) continue;   // only clean starts
            disassemble(a);
            if (new CreateFunctionCmd(a).applyTo(currentProgram, monitor)) made++;
        }
        println("DUMP created " + made + " functions");

        Set<Function> relayed = new HashSet<>();
        if (args.length > 3) {
            byte[] image = Files.readAllBytes(Paths.get(args[3]));
            int ranges = 0;
            for (MemoryBlock m : currentProgram.getMemory().getBlocks()) {
                long bs = m.getStart().getOffset();
                if (bs < 0x3D5D000L || !m.isInitialized()) continue;
                byte[] old = new byte[(int) m.getSize()];
                m.getBytes(m.getStart(), old);
                for (int i = 0; i < old.length; ) {
                    int j = i, last = -1;
                    while (j < old.length && (old[j] != image[(int) (bs - 0x400000) + j] || (last >= 0 && j - last < 8))) {
                        if (old[j] != image[(int) (bs - 0x400000) + j]) last = j;
                        j++;
                    }
                    if (last < 0) { i++; continue; }
                    Address a = toAddr(bs + i), b = toAddr(bs + last);
                    currentProgram.getListing().clearCodeUnits(a, b, false);
                    currentProgram.getMemory().setBytes(a, Arrays.copyOfRange(image, (int) (bs - 0x400000) + i, (int) (bs - 0x400000) + last + 1));
                    ranges++;
                    i = last + 1;
                }
            }
            println("DUMP run-time ranges " + ranges);
            int relays = 0;
            for (String line : Files.readAllLines(Paths.get(args[4]))) {
                String[] f = line.split(" ");
                Address from = toAddr(Long.parseLong(f[0], 16)), t = toAddr(Long.parseLong(f[2], 16));
                Function fn = fm.getFunctionContaining(t);
                if (fn == null || !fn.getEntryPoint().equals(t)) {
                    if (fn != null && t.getOffset() < 0x3D5D000L) continue;      // back into the middle of game code
                    disassemble(t);
                    new CreateFunctionCmd(t).applyTo(currentProgram, monitor);
                    fn = fm.getFunctionAt(t);
                }
                if (fn == null) continue;
                Function src = fm.getFunctionContaining(from);
                if (fn.getName().startsWith("FUN_"))
                    fn.setName("prot_" + (src != null && src.getEntryPoint().getOffset() < 0x3D5D000L
                            ? src.getEntryPoint().toString() + "_" : "") + from, SourceType.USER_DEFINED);
                if (src != null) currentProgram.getReferenceManager().addMemoryReference(from, t,
                        RefType.UNCONDITIONAL_CALL, SourceType.USER_DEFINED, 1);
                relayed.add(fn);
                relays++;
            }
            println("DUMP relays " + relays);
        }

        for (String line : Files.readAllLines(Paths.get(args[0]))) {
            line = line.trim();
            if (line.isEmpty() || line.startsWith("#")) continue;
            String[] f = line.split(",", 4);
            if (f.length < 3) continue;
            try {
                Address a = toAddr(Long.parseLong(f[1].trim().replace("0x", ""), 16));
                if (f[0].trim().equals("f")) {
                    Function fn = fm.getFunctionAt(a);
                    if (fn == null && fm.getFunctionContaining(a) == null) {
                        disassemble(a);
                        new CreateFunctionCmd(a).applyTo(currentProgram, monitor);
                        fn = fm.getFunctionAt(a);
                    }
                    if (fn != null) fn.setName(f[2].trim(), SourceType.USER_DEFINED);
                } else createLabel(a, f[2].trim(), true);
            } catch (Exception x) { println("label skipped: " + line + " : " + x.getMessage()); }
        }

        // Structures and player-pointer parameters (gen-structs.py), when the folder is given.
        String structs = System.getenv("PES6_STRUCTS");
        if (structs != null) runScript("ApplyStructs.java", new String[] { structs });

        // The CRT's float-to-int (0x41ACF0) takes its value in ST0: without this, the decompiler shows "FUN_0041acf0()"
        // and drops the whole expression computed before the call.
        Function ftol = fm.getFunctionAt(toAddr(0x41ACF0L));
        if (ftol != null) {
            ftol.setName("ftol", SourceType.USER_DEFINED);
            ftol.updateFunction(null,
                    new ReturnParameterImpl(IntegerDataType.dataType,
                            new VariableStorage(currentProgram, currentProgram.getRegister("EAX")), currentProgram),
                    Arrays.asList(new ParameterImpl("value", Float10DataType.dataType,
                            currentProgram.getRegister("ST0"), currentProgram)),
                    Function.FunctionUpdateType.CUSTOM_STORAGE, true, SourceType.USER_DEFINED);
        }

        // PES6_SWITCHES = hex addresses of functions whose two-table switches Ghidra reads wrongly (FixSwitches.java).
        String switches = System.getenv("PES6_SWITCHES");
        if (switches != null) runScript("FixSwitches.java", switches.trim().split(" +"));

        // PES6_ONLY = hex addresses (space separated): dump only those functions, to try something without a full run.
        String only = System.getenv("PES6_ONLY");
        List<Function> all = new ArrayList<>();
        for (Function f : fm.getFunctions(true))
            if (args.length <= 3 || relayed.contains(f) || f.getEntryPoint().getOffset() >= 0x3D5D000L) all.add(f);
        if (only != null) {
            all.clear();
            for (String a : only.trim().split(" +")) {
                Function f = fm.getFunctionAt(toAddr(Long.parseLong(a, 16)));
                if (f != null) all.add(f);
                else println("DUMP no function at " + a);
            }
        }
        println("DUMP functions " + all.size());

        index(all, out.resolve("index.tsv"));
        println("DUMP index written");

        TreeMap<Long, List<Function>> zones = new TreeMap<>();
        for (Function f : all) zones.computeIfAbsent(f.getEntryPoint().getOffset() >> 16, k -> new ArrayList<>()).add(f);

        ConcurrentLinkedQueue<DecompInterface> made2 = new ConcurrentLinkedQueue<>();
        ThreadLocal<DecompInterface> di = ThreadLocal.withInitial(() -> {
            DecompInterface d = new DecompInterface();
            d.openProgram(currentProgram);
            made2.add(d);
            return d;
        });
        ExecutorService pool = Executors.newFixedThreadPool(threads);
        int done = 0, failed = 0;
        for (Map.Entry<Long, List<Function>> z : zones.entrySet()) {
            if (monitor.isCancelled()) break;
            Path file = out.resolve("c").resolve(String.format("%06X.c", z.getKey() << 16));
            if (Files.exists(file)) continue;
            List<Future<String>> results = new ArrayList<>();
            for (Function f : z.getValue()) results.add(pool.submit(() -> {
                String head = "//=== " + f.getEntryPoint() + " " + f.getName() + " " + f.getBody().getNumAddresses() + "\n";
                DecompileResults r = di.get().decompileFunction(f, 60, monitor);
                if (r.getDecompiledFunction() == null) return head + "// FAILED: " + r.getErrorMessage() + "\n";
                return head + r.getDecompiledFunction().getC().replace("\r", "");
            }));
            StringBuilder sb = new StringBuilder();
            for (Future<String> r : results) {
                String c = r.get();
                if (c.contains("\n// FAILED: ")) failed++; else done++;
                sb.append(c);
            }
            Path tmp = out.resolve("c").resolve("tmp");
            Files.writeString(tmp, sb, StandardCharsets.UTF_8);
            Files.move(tmp, file, StandardCopyOption.REPLACE_EXISTING);
            println("DUMP zone " + file.getFileName() + " done=" + done + " failed=" + failed);
        }
        pool.shutdown();
        for (DecompInterface d : made2) d.dispose();
        println("DUMP END done=" + done + " failed=" + failed);
    }

    void index(List<Function> all, Path path) throws Exception {
        FunctionManager fm = currentProgram.getFunctionManager();
        ReferenceManager rm = currentProgram.getReferenceManager();
        Memory mem = currentProgram.getMemory();
        try (PrintWriter w = new PrintWriter(Files.newBufferedWriter(path, StandardCharsets.UTF_8))) {
            for (Function f : all) {
                if (monitor.isCancelled()) break;
                TreeSet<String> callers = new TreeSet<>(), callees = new TreeSet<>(), data = new TreeSet<>(),
                        consts = new TreeSet<>(), strings = new TreeSet<>();
                for (Reference r : getReferencesTo(f.getEntryPoint())) {
                    Function c = fm.getFunctionContaining(r.getFromAddress());
                    callers.add(c != null ? c.getEntryPoint().toString() : "d:" + r.getFromAddress());
                }
                for (Instruction in : currentProgram.getListing().getInstructions(f.getBody(), true)) {
                    for (Reference r : rm.getReferencesFrom(in.getAddress())) {
                        Address t = r.getToAddress();
                        if (!t.isMemoryAddress()) continue;
                        if (r.getReferenceType().isCall()) { callees.add(t.toString()); continue; }
                        if (!r.getReferenceType().isData()) continue;
                        MemoryBlock b = mem.getBlock(t);
                        if (b == null || b.isExecute()) { if (b != null) data.add("code:" + t); continue; }
                        Data d = getDataAt(t);
                        if (d != null && d.hasStringValue()) {
                            String str = String.valueOf(d.getValue()).replaceAll("[\\r\\n\\t]", " ");
                            if (strings.size() < 8) strings.add(str.length() > 60 ? str.substring(0, 60) : str);
                            continue;
                        }
                        data.add((r.getReferenceType().isWrite() ? "w:" : "") + t);
                        if (b.getName().equals(".rdata") && b.isInitialized() && consts.size() < 12) {
                            try {
                                int v = mem.getInt(t);
                                float x = Float.intBitsToFloat(v);
                                String mn = in.getMnemonicString();
                                consts.add(t + "=" + (mn.startsWith("F") && !mn.startsWith("FI") ? String.valueOf(x) : String.valueOf(v)));
                            } catch (Exception ignored) { }
                        }
                    }
                }
                w.println(f.getEntryPoint() + "\t" + f.getName() + "\t" + f.getBody().getNumAddresses() + "\t"
                        + String.join(" ", callers) + "\t" + String.join(" ", callees) + "\t" + String.join(" ", data) + "\t"
                        + String.join(" ", consts) + "\t" + String.join(" | ", strings));
            }
        }
    }
}
