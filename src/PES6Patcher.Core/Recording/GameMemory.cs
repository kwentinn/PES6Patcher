using System.Diagnostics;
using System.Runtime.InteropServices;

namespace PES6Patcher.Core.Recording;

/// <summary>Memory of the game, 32-bit addresses, read only: the running process, or a buffer in the tests.</summary>
internal interface IMemoryReader
{
    /// <summary>Reads <paramref name="buffer"/>.Length bytes; false when the range is not readable (or the game closed).</summary>
    bool TryRead(uint address, byte[] buffer);
}

/// <summary>The running game as the recorder needs it: its memory, whether it still runs, and its window (for the F9 key).</summary>
internal interface IRunningGame : IMemoryReader
{
    bool HasExited { get; }

    /// <summary>The game's window (0 when it has none).</summary>
    IntPtr MainWindow { get; }
}

internal static class MemoryReaderExtensions
{
    /// <summary>The bytes, or zeros when the range cannot be read (as the scripts read: a null pointer gives zeros).</summary>
    public static byte[] ReadOrZero(this IMemoryReader m, uint address, int length)
    {
        var b = new byte[length];
        if (address == 0 || !m.TryRead(address, b)) Array.Clear(b);
        return b;
    }
}

/// <summary>The running game's memory, read with ReadProcessMemory (no debugger, nothing written).</summary>
internal sealed class GameReader : IRunningGame, IDisposable
{
    const int VmRead = 0x10, QueryInformation = 0x400;

    readonly IntPtr handle;
    readonly Process process;

    GameReader(Process process, IntPtr handle) { this.process = process; this.handle = handle; }

    /// <summary>The first process of that name, opened for reading; null when it does not run or cannot be opened.</summary>
    public static GameReader? TryOpen(string name)
    {
        var p = Process.GetProcessesByName(name).FirstOrDefault();
        if (p == null) return null;
        var h = OpenProcess(VmRead | QueryInformation, false, p.Id);
        if (h != IntPtr.Zero) return new GameReader(p, h);
        p.Dispose();
        return null;
    }

    public bool HasExited { get { try { return process.HasExited; } catch (InvalidOperationException) { return true; } catch (System.ComponentModel.Win32Exception) { return true; } } }

    public IntPtr MainWindow { get { try { process.Refresh(); return process.MainWindowHandle; } catch (InvalidOperationException) { return IntPtr.Zero; } } }

    /// <summary>The game's exe file, or null when Windows does not give it.</summary>
    public string? ExePath { get { try { return process.MainModule?.FileName; } catch (System.ComponentModel.Win32Exception) { return null; } catch (InvalidOperationException) { return null; } } }

    public bool TryRead(uint address, byte[] buffer) =>
        ReadProcessMemory(handle, (IntPtr)address, buffer, buffer.Length, out var n) && n == buffer.Length;

    public void Dispose() { CloseHandle(handle); process.Dispose(); }

    [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(int access, bool inherit, int pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll")] static extern bool ReadProcessMemory(IntPtr h, IntPtr address, byte[] buffer, int size, out int read);
}
