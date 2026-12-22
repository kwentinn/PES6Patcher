// Declares the Player, Ball, Anim and PlayerStats structures in the Ghidra project, types the game's globals with them,
// and types the parameters (stack or register) that hold a player pointer. Input made by gen-structs.py.
// Args: the folder holding fields.tsv and params.tsv. Run after the functions exist (ApplyLabels, or from DumpAll).
import ghidra.app.cmd.function.CreateFunctionCmd;
import ghidra.app.decompiler.*;
import ghidra.app.script.GhidraScript;
import ghidra.program.model.address.*;
import ghidra.program.model.data.*;
import ghidra.program.model.listing.*;
import ghidra.program.model.listing.Function.FunctionUpdateType;
import ghidra.program.model.pcode.HighFunctionDBUtil;
import ghidra.program.model.pcode.HighFunctionDBUtil.ReturnCommitOption;
import ghidra.program.model.symbol.SourceType;
import java.nio.file.*;
import java.util.*;

public class ApplyStructs extends GhidraScript {
    private final Map<String, Structure> structs = new HashMap<>();

    private DataType type(String name) {
        if (name.endsWith(" *")) {
            String to = name.substring(0, name.length() - 2);
            return new PointerDataType(structs.containsKey(to) ? structs.get(to) : VoidDataType.dataType);
        }
        switch (name) {
            case "byte": return ByteDataType.dataType;
            case "char": return CharDataType.dataType;
            case "bool": return BooleanDataType.dataType;
            case "short": return ShortDataType.dataType;
            case "ushort": return UnsignedShortDataType.dataType;
            case "int": return IntegerDataType.dataType;
            case "uint": return UnsignedIntegerDataType.dataType;
            case "float": return FloatDataType.dataType;
            case "longlong": return LongLongDataType.dataType;
            case "code": return new PointerDataType(VoidDataType.dataType);
            default: return Undefined1DataType.dataType;
        }
    }

    private void global(long address, DataType t, String name) {
        try {
            Address a = toAddr(address);
            clearListing(a, a.add(t.getLength() - 1));
            createData(a, t);
            createLabel(a, name, true);
        } catch (Exception e) { println("STRUCT global " + name + " : " + e.getMessage()); }
    }

    @Override
    protected void run() throws Exception {
        String dir = getScriptArgs()[0];
        DataTypeManager dtm = currentProgram.getDataTypeManager();
        List<String[]> fields = new ArrayList<>();
        for (String line : Files.readAllLines(Paths.get(dir, "fields.tsv"))) fields.add(line.split("\t", -1));
        for (String[] f : fields)
            if (f[1].equals("size"))
                structs.put(f[0], (Structure) dtm.addDataType(
                        new StructureDataType(new CategoryPath("/pes6"), f[0], Integer.parseInt(f[2], 16)),
                        DataTypeConflictHandler.REPLACE_HANDLER));
        for (String[] f : fields) {
            if (f[1].equals("size")) continue;
            DataType t = type(f[2]);
            structs.get(f[0]).replaceAtOffset(Integer.parseInt(f[1], 16), t, t.getLength(), f[3], null);
        }

        Structure player = structs.get("Player");
        global(0x3BDC980L, new ArrayDataType(player, 23, player.getLength()), "players");
        global(0xBCCE94L, new PointerDataType(structs.get("Ball")), "ball_pointer");
        global(0x3BCF5A8L, new ArrayDataType(structs.get("PlayerStats"), 64, structs.get("PlayerStats").getLength()), "player_stats");

        DataType playerPointer = new PointerDataType(player);
        FunctionManager fm = currentProgram.getFunctionManager();
        DecompInterface di = new DecompInterface();
        di.openProgram(currentProgram);
        Map<Long, List<String>> targets = new TreeMap<>();
        for (String line : Files.readAllLines(Paths.get(dir, "params.tsv"))) {
            String[] f = line.split("\t");
            targets.computeIfAbsent(Long.parseLong(f[0], 16), k -> new ArrayList<>()).add(f[1]);
        }
        int typed = 0, missing = 0, failed = 0;
        for (Map.Entry<Long, List<String>> target : targets.entrySet()) {
            if (monitor.isCancelled()) break;
            Function fn = fm.getFunctionAt(toAddr(target.getKey()));
            if (fn == null) { missing++; continue; }
            try {
                DecompileResults r = di.decompileFunction(fn, 60, monitor);
                if (r.getHighFunction() == null) { failed++; continue; }
                HighFunctionDBUtil.commitParamsToDatabase(r.getHighFunction(), true, ReturnCommitOption.NO_COMMIT,
                        SourceType.USER_DEFINED);
                List<Variable> params = new ArrayList<>(Arrays.asList(fn.getParameters()));
                List<String> registers = new ArrayList<>();
                for (String where : target.getValue()) {
                    if (!Character.isDigit(where.charAt(0))) { registers.add(where); continue; }
                    int i = Integer.parseInt(where) - 1;
                    if (i >= params.size()) continue;
                    Parameter p = (Parameter) params.get(i);
                    p.setDataType(playerPointer, SourceType.USER_DEFINED);
                    p.setName("player" + (i == 0 ? "" : where), SourceType.USER_DEFINED);
                    typed++;
                }
                if (registers.isEmpty()) continue;
                params = new ArrayList<>(Arrays.asList(fn.getParameters()));
                for (String register : registers) {
                    String name = "player_" + register.toLowerCase();
                    if (params.stream().anyMatch(v -> v.getName().equals(name))) continue;   // saved by an earlier run
                    params.add(new ParameterImpl(name, playerPointer,
                            currentProgram.getRegister(register), currentProgram));
                    typed++;
                }
                fn.updateFunction(null, null, params, FunctionUpdateType.CUSTOM_STORAGE, true, SourceType.USER_DEFINED);
            } catch (Exception e) {
                println("STRUCT " + fn.getEntryPoint() + " : " + e.getMessage());
                failed++;
            }
        }
        di.dispose();
        println("STRUCT pointers typed " + typed + ", functions missing " + missing + ", failed " + failed);
    }
}
