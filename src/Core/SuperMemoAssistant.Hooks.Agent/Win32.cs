// Win32 entry points the agent calls directly (its own imports, never routed through sm20.exe's hooked IAT).
namespace SuperMemoAssistant.Hooks.Agent;

using System.Runtime.InteropServices;

internal static partial class Win32
{
  public const uint PM_REMOVE              = 0x0001;
  public const int  SW_SHOWNORMAL          = 1;
  public const uint PAGE_READWRITE         = 0x04;
  public const int  IMAGE_DIRECTORY_IMPORT = 1;

  public const uint WM_CLOSE           = 0x0010;
  public const uint WM_QUERYENDSESSION = 0x0011;
  public const uint WM_ENDSESSION      = 0x0016;
  public const uint WM_SYSCOMMAND      = 0x0112;
  public const uint SC_CLOSE           = 0xF060;
  public const int  SM_SHUTTINGDOWN    = 0x2000;

  /// <summary>The first four fields of Win32's MSG, enough to identify a retrieved message.</summary>
  [StructLayout(LayoutKind.Sequential)]
  public struct MSG
  {
    public nint Hwnd;
    public uint Message;
    public nint WParam;
    public nint LParam;
  }

  [LibraryImport("kernel32.dll", EntryPoint = "GetModuleHandleW", StringMarshalling = StringMarshalling.Utf16)]
  public static partial nint GetModuleHandle(string? moduleName);

  [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf8)]
  public static partial nint GetProcAddress(nint module, string procName);

  [LibraryImport("kernel32.dll", SetLastError = true)]
  [return: MarshalAs(UnmanagedType.Bool)]
  public static partial bool VirtualProtect(nint address, nuint size, uint newProtect, out uint oldProtect);

  [LibraryImport("kernel32.dll")]
  public static partial uint GetCurrentThreadId();

  [LibraryImport("user32.dll", EntryPoint = "PostThreadMessageW", SetLastError = true)]
  [return: MarshalAs(UnmanagedType.Bool)]
  public static partial bool PostThreadMessage(uint threadId, uint msg, nint wParam, nint lParam);

  [LibraryImport("user32.dll", EntryPoint = "RegisterWindowMessageW", StringMarshalling = StringMarshalling.Utf16)]
  public static partial uint RegisterWindowMessage(string name);

  [LibraryImport("user32.dll")]
  public static partial int GetSystemMetrics(int index);

  public const int GWLP_WNDPROC = -4;

  [LibraryImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
  public static partial nint SetWindowLongPtr(nint hWnd, int nIndex, nint dwNewLong);

  [LibraryImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
  public static partial nint GetWindowLongPtr(nint hWnd, int nIndex);

  [LibraryImport("user32.dll", EntryPoint = "CallWindowProcW")]
  public static partial nint CallWindowProc(nint previousWndProc, nint hWnd, uint msg, nint wParam, nint lParam);

  [LibraryImport("user32.dll", EntryPoint = "DefWindowProcW")]
  public static partial nint DefWindowProc(nint hWnd, uint msg, nint wParam, nint lParam);
}
