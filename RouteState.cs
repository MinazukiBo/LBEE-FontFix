using System;
using System.IO;
using System.Security;

// Button availability is computed from the same validated snapshot that is
// shown in the window. Operations.Execute checks it again before any writes.
internal sealed class RouteState {
    internal readonly bool Apply, Undo;
    internal readonly string Reason;

    internal RouteState(Operations current, Mode mode) {
        Undo = current.History.CanUndo(mode);
        try {
            current.Allow(mode, false);
            Apply = true;
        } catch (IOException ex) { Reason = ex.Message; }
          catch (UnauthorizedAccessException ex) { Reason = ex.Message; }
          catch (SecurityException ex) { Reason = ex.Message; }
    }
}
