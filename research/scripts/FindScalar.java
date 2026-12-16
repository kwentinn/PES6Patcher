// One line per instruction that has one of the given immediate values as an operand
// (push 0x22a, cmp word ptr [eax+0x30],0x22a, ...): value, address, instruction text, containing function.
// Args: output file, then hex values.
import ghidra.app.script.GhidraScript;
import ghidra.program.model.listing.*;
import ghidra.program.model.scalar.Scalar;
import java.io.*;
import java.util.*;

public class FindScalar extends GhidraScript {
    @Override
    protected void run() throws Exception {
        String[] args = getScriptArgs();
        PrintWriter out = new PrintWriter(new FileWriter(args[0]));
        Set<Long> values = new HashSet<>();
        for (int i = 1; i < args.length; i++) values.add(Long.parseLong(args[i], 16));
        InstructionIterator it = currentProgram.getListing().getInstructions(true);
        while (it.hasNext() && !monitor.isCancelled()) {
            Instruction ins = it.next();
            for (int op = 0; op < ins.getNumOperands(); op++) {
                for (Object o : ins.getOpObjects(op)) {
                    if (!(o instanceof Scalar s)) continue;
                    if (!values.contains(s.getUnsignedValue() & 0xFFFF) || s.getUnsignedValue() > 0xFFFF) continue;
                    // skip displacements ([reg+0x22a]): keep only plain immediate operands
                    if ((ins.getOperandType(op) & ghidra.program.model.lang.OperandType.SCALAR) == 0) continue;
                    Function f = getFunctionContaining(ins.getAddress());
                    out.println(String.format("%X", s.getUnsignedValue()) + "\t" + ins.getAddress() + "\t" + ins
                            + "\t" + (f == null ? "?" : f.getName()));
                }
            }
        }
        out.close();
    }
}
