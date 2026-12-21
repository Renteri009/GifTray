using System;
using System.Collections.Specialized;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

public static class Paste
{
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint tid, ref Gui info);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd, StringBuilder name, int length);
    [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern uint SendInput(uint count, Input[] inputs, int size);

    [StructLayout(LayoutKind.Sequential)]
    struct Gui
    {
        public int size, flags;
        public IntPtr active, focus, capture, menu, move, caret;
        public int left, top, right, bottom;
    }

    // INPUT contains a union sized to MOUSEINPUT, including pointer alignment.
    [StructLayout(LayoutKind.Sequential)]
    struct Mouse { public int x, y, data, flags, time; public UIntPtr extra; }
    [StructLayout(LayoutKind.Sequential)]
    struct Keyboard { public ushort key, scan; public uint flags, time; public UIntPtr extra; }
    [StructLayout(LayoutKind.Explicit)]
    struct Payload
    {
        [FieldOffset(0)] public Mouse mouse;
        [FieldOffset(0)] public Keyboard keyboard;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Input
    {
        public uint type;
        public Payload payload;
        public Input(ushort key, bool up)
        {
            type = 1;
            payload = new Payload();
            payload.keyboard.key = key;
            payload.keyboard.flags = up ? 2u : 0u;
        }
    }

    static IntPtr captured, focused;
    static uint process, thread;

    static IntPtr Focus(uint tid, IntPtr window)
    {
        Gui gui = new Gui();
        gui.size = Marshal.SizeOf(typeof(Gui));
        if (tid == 0 || !GetGUIThreadInfo(tid, ref gui) || gui.active != window ||
            (gui.flags & 0x1e) != 0) return IntPtr.Zero;
        return gui.focus;
    }

    // Capture immediately before showing the picker, on the same STA as Insert.
    public static IntPtr Capture()
    {
        captured = GetForegroundWindow();
        thread = GetWindowThreadProcessId(captured, out process);
        focused = Focus(thread, captured);
        StringBuilder name = new StringBuilder(128);
        GetClassName(captured, name, name.Capacity);
        switch (name.ToString())
        {
            case "": case "Progman": case "WorkerW": case "CabinetWClass":
            case "ExploreWClass": case "Shell_TrayWnd": case "Shell_SecondaryTrayWnd":
                captured = IntPtr.Zero;
                break;
        }
        return captured;
    }

    static bool Ready(IntPtr target)
    {
        uint pid;
        return target != IntPtr.Zero && target == captured && focused != IntPtr.Zero &&
            GetWindowThreadProcessId(target, out pid) == thread && pid == process &&
            IsWindowVisible(target) && !IsIconic(target);
    }

    static bool KeysDown()
    {
        foreach (int key in new int[] { 0x10, 0x11, 0x12, 0x5b, 0x5c, 0x56 })
            if (GetAsyncKeyState(key) < 0) return true;
        return false;
    }

    // False means no automatic paste. Clipboard failures propagate to the UI.
    // True reports input injection only. The receiver controls file upload.
    public static bool Insert(IntPtr target, string path)
    {
        path = Path.GetFullPath(path);
        if (!File.Exists(path)) throw new FileNotFoundException("GIF file missing", path);
        Clipboard.SetFileDropList(new StringCollection { path });
        uint sequence = GetClipboardSequenceNumber();
        StringCollection files = Clipboard.GetFileDropList();
        if (files.Count != 1 || files[0] != path || sequence == 0 || !Ready(target)) return false;
        if (GetForegroundWindow() != target) SetForegroundWindow(target);
        for (int i = 0; i < 25; ++i)
        {
            Thread.Sleep(15);
            if (GetForegroundWindow() == target && Focus(thread, target) == focused && !KeysDown()) break;
        }
        Input[] keys = { new Input(17, false), new Input(86, false), new Input(86, true), new Input(17, true) };
        int size = Marshal.SizeOf(typeof(Input));
        if (!Ready(target) || Focus(thread, target) != focused || KeysDown() ||
            GetClipboardSequenceNumber() != sequence || GetForegroundWindow() != target) return false;
        uint sent = SendInput(4, keys, size);
        if (sent > 0 && sent < 4)
            SendInput(2, new Input[] { keys[2], keys[3] }, size);
        return sent == 4;
    }
}
