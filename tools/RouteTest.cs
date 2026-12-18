using System;
using System.IO;

// Entry point for synthetic fixtures only. Never built into the WinUI EXE.
internal static class RouteTest {
    static int Main(string[] args) {
        if (args.Length != 3 || args[0] != "--test-choices") return Agent.Execute(args);
        string actual = "";
        try {
            var current = new Operations(args[1], delegate {});
            current.CheckUndo();
            foreach (Mode mode in new [] { Mode.Jack, Mode.Full, Mode.Font }) {
                var state = new RouteState(current, mode);
                actual += state.Apply ? "A" : "-";
                actual += state.Undo ? "U" : "-";
            }
        } catch (IOException) { actual = "------"; }
        if (actual == args[2]) return 0;
        Console.Error.WriteLine("Expected "+args[2]+" got "+actual+" for "+args[1]);
        return 1;
    }
}
