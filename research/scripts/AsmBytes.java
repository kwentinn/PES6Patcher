// Assemble x86 text to bytes with Ghidra's assembler, nothing written to the project (run with -readOnly).
// Args: output file, input file. Input: "org 0xADDR" starts a block at that address; "name:" marks a label;
// "db 0x.. 0x.." raw bytes; "dd 0x..." a little-endian dword (label names allowed); other lines are Ghidra syntax
// (e.g. "MOV EAX,dword ptr [ESI + 0xb0]"), where {name} is replaced by the label's address.
// Passes repeat until every label's address is stable. Output: per block "address: bytes" and a listing.
//@category PES6
import ghidra.app.script.GhidraScript;
import ghidra.app.plugin.assembler.*;
import ghidra.program.model.address.Address;
import java.io.*;
import java.nio.file.*;
import java.util.*;

public class AsmBytes extends GhidraScript {
	private static final Map<String, Integer> Jcc = new HashMap<>();
	static {
		String[][] names = { { "JO" }, { "JNO" }, { "JC", "JB", "JNAE" }, { "JNC", "JAE", "JNB" }, { "JZ", "JE" }, { "JNZ", "JNE" },
			{ "JBE", "JNA" }, { "JA", "JNBE" }, { "JS" }, { "JNS" }, { "JP", "JPE" }, { "JNP", "JPO" }, { "JL", "JNGE" },
			{ "JGE", "JNL" }, { "JLE", "JNG" }, { "JG", "JNLE" } };
		for (int i = 0; i < names.length; i++) for (String n : names[i]) Jcc.put(n, i);
	}

	@Override
	public void run() throws Exception {
		String[] args = getScriptArgs();
		List<String> lines = Files.readAllLines(Paths.get(args[1]));
		Assembler asm = Assemblers.getAssembler(currentProgram);
		Map<String, Long> labels = new HashMap<>();
		Map<String, Long> prev = null;
		List<String> listing = new ArrayList<>();
		Map<Long, StringBuilder> blocks = new LinkedHashMap<>();
		for (int pass = 0; pass < 8; pass++) {
			listing.clear(); blocks.clear();
			long at = 0; StringBuilder block = null;
			for (String raw : lines) {
				String line = raw.replaceAll(";.*$", "").trim();
				if (line.isEmpty()) continue;
				if (line.startsWith("org ")) { at = Long.decode(line.substring(4).trim()); block = new StringBuilder(); blocks.put(at, block); continue; }
				if (line.endsWith(":")) { labels.put(line.substring(0, line.length() - 1), at); continue; }
				byte[] b;
				if (line.startsWith("db ")) {
					String[] p = line.substring(3).trim().split("\\s+"); b = new byte[p.length];
					for (int i = 0; i < p.length; i++) b[i] = (byte) (int) Integer.decode(p[i]);
				} else if (line.startsWith("dd ")) {
					String v = line.substring(3).trim(); long x = labels.containsKey(v) ? labels.get(v) : Long.decode(v);
					b = new byte[] { (byte) x, (byte) (x >> 8), (byte) (x >> 16), (byte) (x >> 24) };
				} else {
					String s = line;
					for (Map.Entry<String, Long> e : labels.entrySet()) s = s.replace("{" + e.getKey() + "}", "0x" + Long.toHexString(e.getValue()));
					s = s.replaceAll("\\{[A-Za-z0-9_]+\\}", "0x" + Long.toHexString(at));   // unknown yet: assume here
					java.util.regex.Matcher m = java.util.regex.Pattern.compile("^(J[A-Z]+|CALL) (0x[0-9a-fA-F]+)$").matcher(s);
					if (m.matches()) {
						// direct jumps and calls: always the 32-bit relative form (Ghidra may pick a 0x66 16-bit one)
						long target = Long.decode(m.group(2));
						String op = m.group(1);
						byte[] head;
						if (op.equals("JMP")) head = new byte[] { (byte) 0xE9 };
						else if (op.equals("CALL")) head = new byte[] { (byte) 0xE8 };
						else head = new byte[] { 0x0F, (byte) (0x80 + Jcc.get(op)) };
						long rel = target - (at + head.length + 4);
						b = Arrays.copyOf(head, head.length + 4);
						for (int i = 0; i < 4; i++) b[head.length + i] = (byte) (rel >> (8 * i));
					} else {
						Address a = currentProgram.getAddressFactory().getDefaultAddressSpace().getAddress(at);
						b = asm.assembleLine(a, s);
					}
				}
				StringBuilder hx = new StringBuilder();
				for (byte x : b) hx.append(String.format("%02X ", x & 0xFF));
				listing.add(String.format("%08X  %-30s %s", at, hx.toString().trim(), line));
				block.append(hx);
				at += b.length;
			}
			if (labels.equals(prev)) break;
			prev = new HashMap<>(labels);
		}
		try (PrintWriter w = new PrintWriter(new FileWriter(args[0]))) {
			for (Map.Entry<Long, StringBuilder> e : blocks.entrySet())
				w.println(String.format("0x%X: %s", e.getKey(), e.getValue().toString().trim()));
			w.println();
			for (String l : listing) w.println(l);
			for (Map.Entry<String, Long> e : labels.entrySet()) w.println(String.format("label %s = 0x%X", e.getKey(), e.getValue()));
		}
	}
}
