// Census of the code: functions already created in the project (= read in Ghidra), and every E8 call target of .text
// with its caller count. Args: out file. Output lines: "F addr size name" (project function), "T addr callers firstbytes" (call target).
import ghidra.app.script.GhidraScript;
import ghidra.program.model.address.*;
import ghidra.program.model.listing.*;
import ghidra.program.model.mem.*;
import java.io.*;
import java.util.*;
public class FunctionCensus extends GhidraScript {
    @Override protected void run() throws Exception {
        String[] a = getScriptArgs();
        PrintWriter out = new PrintWriter(new FileWriter(a[0]));
        MemoryBlock b = null;
        for (MemoryBlock m : currentProgram.getMemory().getBlocks()) if (m.isExecute() && b == null) b = m;
        long s = b.getStart().getOffset(), e = b.getEnd().getOffset();
        out.println("TEXT " + Long.toHexString(s) + " " + Long.toHexString(e));
        FunctionIterator it = currentProgram.getFunctionManager().getFunctions(true);
        while (it.hasNext()) {
            Function f = it.next();
            out.println("F " + Long.toHexString(f.getEntryPoint().getOffset()) + " " + f.getBody().getNumAddresses() + " " + f.getName());
        }
        byte[] buf = new byte[(int)(e - s + 1)];
        b.getBytes(b.getStart(), buf);
        Map<Long,Integer> calls = new TreeMap<>();
        for (int i = 0; i + 5 <= buf.length; i++) {
            if ((buf[i]&0xFF) != 0xE8) continue;
            int v = (buf[i+1]&0xFF)|((buf[i+2]&0xFF)<<8)|((buf[i+3]&0xFF)<<16)|((buf[i+4]&0xFF)<<24);
            long t = (s + i + 5 + v) & 0xFFFFFFFFL;
            if (t >= s && t <= e) calls.merge(t, 1, Integer::sum);
        }
        for (Map.Entry<Long,Integer> c : calls.entrySet()) {
            int o = (int)(c.getKey() - s);
            StringBuilder sb = new StringBuilder();
            for (int k = 0; k < 6 && o + k < buf.length; k++) sb.append(String.format("%02X", buf[o+k]&0xFF));
            out.println("T " + Long.toHexString(c.getKey()) + " " + c.getValue() + " " + sb);
        }
        out.close();
    }
}
