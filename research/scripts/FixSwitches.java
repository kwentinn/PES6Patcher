// Gives Ghidra the destinations of the compiler's switches in functions it fails to decompile: the form
// "cmp r, N / ja default / movzx r2, byte [r + INDEX] / jmp [r2*4 + TABLE]" (or without the byte index) is read by the
// decompiler as one address table, so it runs into data ("Flow exceeded maximum allowable instructions").
// Args: function addresses (hex). Follows each function's flow, adds the references, rebuilds its body and writes a
// jump-table override.
import ghidra.app.script.GhidraScript;
import ghidra.program.model.address.*;
import ghidra.program.model.listing.*;
import ghidra.program.model.pcode.JumpTable;
import ghidra.program.model.symbol.*;
import java.util.*;
import java.util.regex.*;

public class FixSwitches extends GhidraScript {
    private static final Pattern JUMP = Pattern.compile("JMP dword ptr \\[(\\w+)\\*0x4 \\+ 0x([0-9a-f]+)\\]");
    private static final Pattern INDEX = Pattern.compile("MOVZX (\\w+),byte ptr \\[\\w+ \\+ 0x([0-9a-f]+)\\]");
    private static final Pattern BOUND = Pattern.compile("CMP \\w+,0x([0-9a-f]+)");

    @Override
    protected void run() throws Exception {
        for (String arg : getScriptArgs()) {
            Address entry = toAddr(Long.parseLong(arg, 16));
            Function f = getFunctionAt(entry);
            if (f == null) { println("SWITCH no function at " + arg); continue; }
            Map<Address, ArrayList<Address>> found = new LinkedHashMap<>();
            Deque<Address> work = new ArrayDeque<>(List.of(entry));
            Set<Address> seen = new HashSet<>();
            while (!work.isEmpty() && seen.size() < 20000) {
                Address a = work.pop();
                if (!seen.add(a)) continue;
                disassemble(a);
                Instruction in = getInstructionAt(a);
                if (in == null) continue;
                String text = in.toString();
                Matcher jump = JUMP.matcher(text);
                if (jump.matches()) {
                    ArrayList<Address> to = destinations(in, jump.group(1), Long.parseLong(jump.group(2), 16));
                    if (to == null) println("SWITCH unread jump at " + a + " : " + text);
                    if (to != null) {
                        found.put(a, to);
                        for (Address d : to) {
                            currentProgram.getReferenceManager().addMemoryReference(a, d, RefType.COMPUTED_JUMP,
                                    SourceType.USER_DEFINED, 0);
                            work.push(d);
                        }
                    }
                    continue;
                }
                if (in.getFlowType().isJump()) for (Address d : in.getFlows()) {
                    Function other = getFunctionAt(d);
                    if (other == null || other.equals(f)) work.push(d);   // not a tail call
                }
                if (in.getFallThrough() != null) work.push(in.getFallThrough());
            }
            if (found.isEmpty()) { println("SWITCH none in " + arg); continue; }
            // The body is the code the walk reached; a case shared with another function stays with its owner.
            AddressSet body = new AddressSet();
            for (Address a : seen) {
                Instruction in = getInstructionAt(a);
                Function owner = getFunctionContaining(a);
                if (in != null && (owner == null || owner.equals(f))) body.add(in.getMinAddress(), in.getMaxAddress());
            }
            try {
                f.setBody(body);
                for (Map.Entry<Address, ArrayList<Address>> s : found.entrySet())
                    if (f.getBody().contains(s.getKey())) new JumpTable(s.getKey(), s.getValue(), true, 0).writeOverride(f);
                println("SWITCH " + arg + " : " + found.size() + " table(s), body " + f.getBody().getNumAddresses());
            } catch (Exception e) { println("SWITCH " + arg + " failed : " + e.getMessage()); }
        }
    }

    // The case addresses of the jump, or null when the code before it is not the compiler's form.
    private ArrayList<Address> destinations(Instruction jump, String register, long table) throws Exception {
        long index = 0;
        int bound = -1;
        Instruction in = jump;
        for (int i = 0; i < 30 && bound < 0; i++) {
            in = in.getPrevious();
            if (in == null) return null;
            Matcher m = INDEX.matcher(in.toString());
            if (index == 0 && m.matches() && m.group(1).equals(register)) index = Long.parseLong(m.group(2), 16);
            m = BOUND.matcher(in.toString());
            if (m.matches()) bound = Integer.parseInt(m.group(1), 16);
        }
        if (bound < 0 || bound > 4096) return null;
        LinkedHashSet<Address> to = new LinkedHashSet<>();
        for (int i = 0; i <= bound; i++) {
            int n = index == 0 ? i : getByte(toAddr(index + i)) & 0xFF;
            to.add(toAddr(getInt(toAddr(table + 4L * n)) & 0xFFFFFFFFL));
        }
        return new ArrayList<>(to);
    }
}
