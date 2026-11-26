// Scan .text for writes to a byte field [reg+disp8]: C6 /0 disp imm8 (mov byte [reg+d], imm) and 88 /r disp (mov [reg+d], r8).
// Args: out file, disp (hex, e.g. 16), optional comma list of imm values (hex) to keep for C6 forms.
import ghidra.app.script.GhidraScript;
import ghidra.program.model.mem.*;
import java.io.*;
public class ScanFieldWrites extends GhidraScript {
    @Override protected void run() throws Exception {
        String[] a = getScriptArgs();
        PrintWriter out = new PrintWriter(new FileWriter(a[0]));
        int disp = Integer.parseInt(a[1], 16);
        MemoryBlock b = null; for (MemoryBlock m : currentProgram.getMemory().getBlocks()) if (m.isExecute() && b == null) b = m;
        long s = b.getStart().getOffset();
        byte[] buf = new byte[(int)b.getSize()];
        b.getBytes(b.getStart(), buf);
        for (int i = 0; i + 4 < buf.length; i++) {
            int op = buf[i]&0xFF, mr = buf[i+1]&0xFF;
            if ((mr & 0xC0) != 0x40 || (mr & 7) == 4) continue;
            if ((buf[i+2]&0xFF) != disp) continue;
            if (op == 0xC6 && (mr & 0x38) == 0)
                out.println(Long.toHexString(s+i) + " C6 mov [r" + (mr&7) + "+" + Integer.toHexString(disp) + "],0x" + Integer.toHexString(buf[i+3]&0xFF));
            else if (i > 0 && (buf[i-1]&0xFF) == 0x66 && op == 0xC7 && (mr & 0x38) == 0)
                out.println(Long.toHexString(s+i-1) + " 66C7 mov word [r" + (mr&7) + "+" + Integer.toHexString(disp) + "],0x" + Integer.toHexString((buf[i+3]&0xFF)|((buf[i+4]&0xFF)<<8)));
            else if (op == 0x88)
                out.println(Long.toHexString(s+i) + " 88 mov [r" + (mr&7) + "+" + Integer.toHexString(disp) + "],r8#" + ((mr>>3)&7));
        }
        out.close();
    }
}
