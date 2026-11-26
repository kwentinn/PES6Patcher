// Scan .text bytes: E8 calls to each target and 4-byte absolute occurrences. Args: out file, hex targets.
import ghidra.app.script.GhidraScript;
import ghidra.program.model.address.*;
import ghidra.program.model.mem.*;
import java.io.*;
public class ScanBytes extends GhidraScript {
    @Override protected void run() throws Exception {
        String[] a = getScriptArgs();
        PrintWriter out = new PrintWriter(new FileWriter(a[0]));
        MemoryBlock b = null; for (MemoryBlock m : currentProgram.getMemory().getBlocks()) { println("BLOCK " + m.getName() + " " + m.getStart() + " " + m.getEnd()); if (m.isExecute() && b == null) b = m; }
        long s = b.getStart().getOffset(), e = b.getEnd().getOffset();
        byte[] buf = new byte[(int)(e - s + 1)];
        b.getBytes(b.getStart(), buf);
        for (int k = 1; k < a.length; k++) {
            long t = Long.parseLong(a[k], 16);
            for (int i = 0; i + 4 < buf.length; i++) {
                int v = (buf[i]&0xFF)|((buf[i+1]&0xFF)<<8)|((buf[i+2]&0xFF)<<16)|((buf[i+3]&0xFF)<<24);
                if (i > 0 && (buf[i-1]&0xFF) == 0xE8 && ((s + i - 1 + 5 + v) & 0xFFFFFFFFL) == t)
                    out.println(Long.toHexString(t) + " CALL at " + Long.toHexString(s + i - 1));
                if ((v & 0xFFFFFFFFL) == t) out.println(Long.toHexString(t) + " ABS at " + Long.toHexString(s + i - 1));
            }
        }
        out.close();
    }
}
