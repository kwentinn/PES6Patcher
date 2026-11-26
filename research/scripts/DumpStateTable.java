// Dump a two-level switch: byte index table then dword jump table. Args: out file, byte table hex, count hex, dword table hex.
import ghidra.app.script.GhidraScript;
import java.io.*;
public class DumpStateTable extends GhidraScript {
    @Override protected void run() throws Exception {
        String[] a = getScriptArgs();
        PrintWriter out = new PrintWriter(new FileWriter(a[0]));
        long bt = Long.parseLong(a[1], 16), n = Long.parseLong(a[2], 16), dt = Long.parseLong(a[3], 16);
        for (long i = 0; i < n; i++) {
            int idx = getByte(toAddr(bt + i)) & 0xFF;
            long tgt = getInt(toAddr(dt + idx * 4L)) & 0xFFFFFFFFL;
            out.println("state " + i + " idx " + idx + " -> " + Long.toHexString(tgt));
        }
        out.close();
    }
}
