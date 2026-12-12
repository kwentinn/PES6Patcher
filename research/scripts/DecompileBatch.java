// Decompiles a list of functions into one file each, with the names of research/ghidra-labels.csv applied first (in
// memory: run it with -readOnly, nothing is saved). For an ANALYSED project (gp6t).
// Args: labels csv, list file (one hex address per line, anything after a comma is ignored), output folder.
// Each file <address>.c starts with a comment: size, callers and callees (known ones by name).
import ghidra.app.decompiler.*;
import ghidra.app.script.GhidraScript;
import ghidra.program.model.listing.*;
import ghidra.program.model.symbol.*;
import java.io.*;
import java.nio.file.*;
import java.util.*;

public class DecompileBatch extends GhidraScript {
    @Override
    protected void run() throws Exception {
        String[] args = getScriptArgs();
        FunctionManager fm = currentProgram.getFunctionManager();
        int named = 0;
        for (String line : Files.readAllLines(Paths.get(args[0]))) {
            line = line.trim();
            if (line.isEmpty() || line.startsWith("#")) continue;
            String[] f = line.split(",", 4);
            if (f.length < 3) continue;
            try {
                long a = Long.parseLong(f[1].trim().replace("0x", ""), 16);
                if (f[0].trim().equals("f")) {
                    Function fn = fm.getFunctionContaining(toAddr(a));
                    if (fn != null && fn.getEntryPoint().getOffset() == a) { fn.setName(f[2].trim(), SourceType.USER_DEFINED); named++; }
                } else createLabel(toAddr(a), f[2].trim(), true);
            } catch (Exception e) { println("label skipped: " + line + " : " + e.getMessage()); }
        }

        DecompInterface di = new DecompInterface();
        di.openProgram(currentProgram);
        Path out = Paths.get(args[2]);
        Files.createDirectories(out);
        int done = 0, failed = 0;
        long chars = 0;
        for (String line : Files.readAllLines(Paths.get(args[1]))) {
            String hex = line.split(",")[0].trim().replace("0x", "");
            if (hex.isEmpty()) continue;
            Function f = fm.getFunctionAt(toAddr(Long.parseLong(hex, 16)));
            if (f == null) { println("no function at " + hex); failed++; continue; }
            DecompileResults r = di.decompileFunction(f, 120, monitor);
            if (!r.decompileCompleted()) { println("FAILED " + hex + " : " + r.getErrorMessage()); failed++; continue; }
            StringBuilder h = new StringBuilder();
            h.append("// ").append(hex).append("  size ").append(f.getBody().getNumAddresses()).append(" bytes\n");
            h.append("// callers: ").append(names(f.getCallingFunctions(monitor))).append('\n');
            h.append("// callees: ").append(names(f.getCalledFunctions(monitor))).append('\n');
            String c = h + r.getDecompiledFunction().getC();
            Files.writeString(out.resolve(hex + ".c"), c);
            chars += c.length();
            done++;
        }
        di.dispose();
        println("BATCH named=" + named + " decompiled=" + done + " failed=" + failed + " chars=" + chars);
    }

    static String names(Set<Function> fs) {
        List<String> l = new ArrayList<>();
        for (Function f : fs) l.add(f.getName().startsWith("FUN_") ? f.getEntryPoint().toString() : f.getName());
        Collections.sort(l);
        return String.join(" ", l);
    }
}
