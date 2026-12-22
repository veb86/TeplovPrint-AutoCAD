"""Replay a native mouse sequence against a revision's actual WinForms filter.
Run from the repository root with Python 3 and the .NET 10 SDK.
"""
from pathlib import Path
import subprocess
import sys
import tempfile

revision = sys.argv[1] if len(sys.argv) > 1 else "HEAD"
base = revision + ":src/Common/Services/Scanning/"
source = subprocess.check_output(["git", "show", base+"ObjectSelectionPrompt.cs"], text=True)
start = source.index("private sealed class RightClickMenuInterceptor")
end = source.index("private sealed class ScopeContextMenu", start)
policy = ""
if "SelectionMousePolicy" in source:
    policy = subprocess.check_output(["git", "show", base+"SelectionMousePolicy.cs"], text=True)

with tempfile.TemporaryDirectory() as work:
    path = Path(work) / "Replay.cs"
    path.write_text("""#define NANOCAD
using System;
""" + policy + """
class Replay
{
    interface IMessageFilter {}
    struct Message { public int Msg; }
    class ScopeContextMenu
    {
        public bool IsMenuVisible;
        public void ShowAtCursor() => IsMenuVisible = true;
    }
    static class KeyInjection
    {
        public static int Count;
        public static void PressEnter() => Count++;
    }
""" + source[start:end] + """
    static int Main()
    {
        var menu = new ScopeContextMenu();
        using var filter = new RightClickMenuInterceptor(menu);
        bool Consumed(int id)
        {
            var message = new Message { Msg = id };
            return filter.PreFilterMessage(ref message);
        }
        if (!Consumed(0x204) || !Consumed(0x205) || !menu.IsMenuVisible)
            return 2;
        menu.IsMenuVisible = false;
        if (Consumed(0x201)) return 3;
        bool down = Consumed(0x204), up = Consumed(0x205);
        Console.WriteLine($"Consumed down={down}, up={up}, Enter={KeyInjection.Count}");
        return down || up || menu.IsMenuVisible || filter.ConfirmRequested || KeyInjection.Count != 0 ? 1 : 0;
    }
}
""")
    sys.exit(subprocess.run(["dotnet", "run", "--file", str(path)], cwd=work).returncode)
