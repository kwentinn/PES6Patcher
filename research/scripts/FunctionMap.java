// Map of the functions of a zone of PES6.exe, for choosing what to read next. Run on an ANALYSED project (gp6t):
// the project imported without analysis does not know most calls.
// Args: labels csv (research/ghidra-labels.csv), output csv, zone start, zone end (hex, end excluded).
// One line per function of the zone: its distance in calls from a known function (0 = known), how many known functions
// it calls or is called by, its callers and callees, the known data and the match data (0x3BC0000-0x3BF0000) it uses,
// and the strings it references. Sorted by distance, then by links to known functions.
import ghidra.app.script.GhidraScript;
import ghidra.program.model.address.*;
import ghidra.program.model.data.StringDataInstance;
import ghidra.program.model.listing.*;
import ghidra.program.model.symbol.*;
import java.io.*;
import java.nio.file.*;
import java.util.*;

public class FunctionMap extends GhidraScript {
    static final long GAME_LO = 0x3BC0000L, GAME_HI = 0x3BF0000L;

    @Override
    protected void run() throws Exception {
        String[] args = getScriptArgs();
        long lo = Long.parseLong(args[2].replace("0x", ""), 16), hi = Long.parseLong(args[3].replace("0x", ""), 16);
        FunctionManager fm = currentProgram.getFunctionManager();
        ReferenceManager rm = currentProgram.getReferenceManager();

        // Known functions (by the function that contains the labelled address) and known data.
        Map<Function, String> known = new HashMap<>();
        Map<Long, String> knownData = new HashMap<>();
        for (String line : Files.readAllLines(Paths.get(args[0]))) {
            line = line.trim();
            if (line.isEmpty() || line.startsWith("#")) continue;
            String[] f = line.split(",", 4);
            if (f.length < 3) continue;
            long a = Long.parseLong(f[1].trim().replace("0x", ""), 16);
            if (f[0].trim().equals("f")) {
                Function fn = fm.getFunctionContaining(toAddr(a));
                if (fn != null) known.put(fn, f[2].trim());
            } else knownData.put(a, f[2].trim());
        }

        // Distance in calls (either way) from the known functions, over the whole program.
        Map<Function, Integer> dist = new HashMap<>();
        Deque<Function> queue = new ArrayDeque<>();
        for (Function k : known.keySet()) { dist.put(k, 0); queue.add(k); }
        while (!queue.isEmpty()) {
            Function f = queue.poll();
            int d = dist.get(f);
            if (d >= 4) continue;
            Set<Function> next = new HashSet<>(f.getCallingFunctions(monitor));
            next.addAll(f.getCalledFunctions(monitor));
            for (Function n : next) if (!dist.containsKey(n)) { dist.put(n, d + 1); queue.add(n); }
        }

        List<String[]> rows = new ArrayList<>();
        FunctionIterator it = fm.getFunctions(toAddr(lo), true);
        while (it.hasNext()) {
            Function f = it.next();
            long entry = f.getEntryPoint().getOffset();
            if (entry >= hi) break;
            Set<Function> callers = f.getCallingFunctions(monitor), callees = f.getCalledFunctions(monitor);
            List<String> knownLinks = new ArrayList<>();
            for (Function c : callers) if (known.containsKey(c)) knownLinks.add("<" + known.get(c));
            for (Function c : callees) if (known.containsKey(c)) knownLinks.add(">" + known.get(c));

            TreeSet<String> gameData = new TreeSet<>(), strings = new TreeSet<>();
            AddressIterator ai = rm.getReferenceSourceIterator(f.getBody(), true);
            while (ai.hasNext()) {
                for (Reference r : rm.getReferencesFrom(ai.next())) {
                    if (!r.getReferenceType().isData()) continue;
                    long t = r.getToAddress().getOffset();
                    if (knownData.containsKey(t)) gameData.add(knownData.get(t));
                    else if (t >= GAME_LO && t < GAME_HI) gameData.add(String.format("%X", t));
                    Data d = getDataAt(r.getToAddress());
                    if (d != null && d.hasStringValue() && strings.size() < 3) {
                        String s = StringDataInstance.getStringDataInstance(d).getStringValue();
                        if (s != null) strings.add(s.replaceAll("[\\r\\n\";,]", " ").trim());
                    }
                }
            }
            Integer d = dist.get(f);
            rows.add(new String[] {
                String.format("%X", entry),
                known.getOrDefault(f, ""),
                d == null ? "" : d.toString(),
                Integer.toString(knownLinks.size()),
                Long.toString(f.getBody().getNumAddresses()),
                Integer.toString(callers.size()),
                Integer.toString(callees.size()),
                Integer.toString(gameData.size()),
                String.join(" ", knownLinks),
                String.join(" ", limit(gameData, 12)),
                String.join(" | ", strings)
            });
        }
        rows.sort(Comparator.<String[]>comparingInt(r -> r[2].isEmpty() ? 99 : Integer.parseInt(r[2]))
                .thenComparingInt(r -> -Integer.parseInt(r[3]))
                .thenComparingInt(r -> -Integer.parseInt(r[7])));

        try (PrintWriter w = new PrintWriter(new FileWriter(args[1]))) {
            w.println("address,known_name,distance,known_links,size,callers,callees,match_data,known_neighbours,data_used,strings");
            for (String[] r : rows) {
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < r.length; i++) {
                    if (i > 0) sb.append(',');
                    sb.append(i >= 8 ? "\"" + r[i] + "\"" : r[i]);
                }
                w.println(sb);
            }
        }
        int[] byDist = new int[6];
        for (String[] r : rows) byDist[r[2].isEmpty() ? 5 : Math.min(Integer.parseInt(r[2]), 4)]++;
        println(String.format("MAP functions=%d known=%d dist1=%d dist2=%d dist3=%d dist4=%d unreached=%d -> %s",
                rows.size(), byDist[0], byDist[1], byDist[2], byDist[3], byDist[4], byDist[5], args[1]));
    }

    static List<String> limit(Collection<String> c, int n) {
        List<String> l = new ArrayList<>(c);
        if (l.size() > n) { l = new ArrayList<>(l.subList(0, n)); l.add("+" + (c.size() - n)); }
        return l;
    }
}
