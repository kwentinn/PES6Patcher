// Scan .text for instructions with a [reg+disp32] operand (mod=10, no SIB) of the given disp; prints address and 12 raw bytes.
// Args: out file, disp (hex)...
import ghidra.app.script.GhidraScript;
import ghidra.program.model.mem.*;
import java.io.*;
public class ScanDisp32 extends GhidraScript {
    @Override protected void run() throws Exception {
        String[] a = getScriptArgs();
        PrintWriter out = new PrintWriter(new FileWriter(a[0]));
        MemoryBlock b = null; for (MemoryBlock m : currentProgram.getMemory().getBlocks()) if (m.isExecute() && b == null) b = m;
        long s = b.getStart().getOffset();
        byte[] buf = new byte[(int)b.getSize()];
        b.getBytes(b.getStart(), buf);
        for (int k = 1; k < a.length; k++) {
            long d = Long.parseLong(a[k], 16);
            for (int i = 1; i + 12 < buf.length; i++) {
                int mr = buf[i]&0xFF;
                if ((mr & 0xC0) != 0x80 || (mr & 7) == 4) continue;
                long v = (buf[i+1]&0xFF)|((buf[i+2]&0xFF)<<8)|((buf[i+3]&0xFF)<<16)|((long)(buf[i+4]&0xFF)<<24);
                if (v != d) continue;
                StringBuilder sb = new StringBuilder();
                for (int j = -1; j < 11; j++) sb.append(String.format("%02X ", buf[i+j]&0xFF));
                out.println(Long.toHexString(s+i-1) + " d=" + a[k] + " " + sb);
            }
        }
        out.close();
    }
}
