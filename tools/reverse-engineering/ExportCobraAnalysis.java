// Export local evidence for protocol research. Does not execute the analyzed program.
// @category Cobra

import ghidra.app.script.GhidraScript;
import ghidra.app.decompiler.DecompInterface;
import ghidra.app.decompiler.DecompileResults;
import ghidra.program.model.listing.*;
import ghidra.program.model.symbol.*;
import java.io.*;
import java.nio.charset.StandardCharsets;
import java.nio.file.*;

public class ExportCobraAnalysis extends GhidraScript {
    private String clean(Object value) {
        return String.valueOf(value).replace("\t", "\\t").replace("\r", "\\r").replace("\n", "\\n");
    }

    @Override
    public void run() throws Exception {
        String[] args = getScriptArgs();
        if (args.length != 1) throw new IllegalArgumentException("Expected output directory");
        Path output = Paths.get(args[0]).resolve(currentProgram.getName());
        Files.createDirectories(output);
        DecompInterface decompiler = new DecompInterface();
        if (!decompiler.openProgram(currentProgram)) {
            throw new IOException(decompiler.getLastMessage());
        }
        try (BufferedWriter code = Files.newBufferedWriter(output.resolve("decompiled.c"), StandardCharsets.UTF_8);
             BufferedWriter functions = Files.newBufferedWriter(output.resolve("functions.tsv"), StandardCharsets.UTF_8);
             BufferedWriter strings = Files.newBufferedWriter(output.resolve("strings.tsv"), StandardCharsets.UTF_8);
             BufferedWriter symbols = Files.newBufferedWriter(output.resolve("symbols.tsv"), StandardCharsets.UTF_8)) {
            functions.write("address\tname\tcalled_functions\n");
            FunctionIterator iterator = currentProgram.getFunctionManager().getFunctions(true);
            int count = 0;
            while (iterator.hasNext()) {
                monitor.checkCancelled();
                Function function = iterator.next();
                functions.write(function.getEntryPoint() + "\t" + clean(function.getName()) + "\t" +
                    clean(function.getCalledFunctions(monitor)) + "\n");
                if (function.isExternal() || function.isThunk()) continue;
                DecompileResults result = decompiler.decompileFunction(function, 45, monitor);
                code.write("\n/* FUNCTION " + function.getEntryPoint() + " " + function.getName() + " */\n");
                if (result.decompileCompleted()) code.write(result.getDecompiledFunction().getC());
                else code.write("/* DECOMPILE FAILED: " + clean(result.getErrorMessage()) + " */\n");
                count++;
            }
            strings.write("address\tvalue\treferences\n");
            DataIterator data = currentProgram.getListing().getDefinedData(true);
            while (data.hasNext()) {
                Data item = data.next();
                if (!(item.getValue() instanceof String)) continue;
                StringBuilder refs = new StringBuilder();
                ReferenceIterator references = currentProgram.getReferenceManager().getReferencesTo(item.getAddress());
                while (references.hasNext()) {
                    Reference ref = references.next();
                    Function caller = getFunctionContaining(ref.getFromAddress());
                    refs.append(ref.getFromAddress()).append(":").append(caller == null ? "data" : caller.getName()).append(";");
                }
                strings.write(item.getAddress() + "\t" + clean(item.getValue()) + "\t" + refs + "\n");
            }
            symbols.write("address\tname\treferences\n");
            SymbolIterator symbolIterator = currentProgram.getSymbolTable().getAllSymbols(true);
            while (symbolIterator.hasNext()) {
                Symbol symbol = symbolIterator.next();
                StringBuilder refs = new StringBuilder();
                for (Reference ref : symbol.getReferences()) {
                    Function caller = getFunctionContaining(ref.getFromAddress());
                    refs.append(ref.getFromAddress()).append(":").append(caller == null ? "data" : caller.getName()).append(";");
                }
                symbols.write(symbol.getAddress() + "\t" + clean(symbol.getName(true)) + "\t" + refs + "\n");
            }
            println("Exported " + count + " decompiled functions to " + output);
        } finally {
            decompiler.dispose();
        }
    }
}
