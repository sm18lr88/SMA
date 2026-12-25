// Turns SuperMemo's close button into its built-in "Hide SuperMemo" (tray) action while HideOnClose is enabled.
namespace SuperMemoAssistant.Hooks.Agent;

/// <summary>
///   Catches closes on SuperMemo's visible main window (TElWind) from both paths: queued messages seen by the
///   PeekMessageW hook, and messages sent straight to the window procedure (the real title-bar close button) through a
///   window subclass. Swallows the close and calls TSMMain.MIHideSuperMemoClick (the tray "Hide" handler) instead.
///   Windows shutdown messages disable interception permanently so SM can always close during a session end.
/// </summary>
internal sealed unsafe class CloseInterceptor
{
  private static CloseInterceptor? _current;

  private readonly NativeCaller _caller;
  private readonly AgentLink    _link;
  private readonly nint         _smMainPtr;
  private readonly nint         _elWindPtr;
  private readonly int          _handleOffset;
  private readonly Lock         _subclassLock = new();
  private readonly Thread       _watcher;

  private volatile bool _enabled;
  private volatile bool _disposed;
  private bool          _sessionEnding;
  private nint          _subclassedHwnd;
  private nint          _originalWndProc;

  public CloseInterceptor(NativeCaller caller, AgentLink link, nint moduleBase,
                          long smMainInstanceRva, long elWindInstanceRva, int controlHandleOffset)
  {
    _caller       = caller;
    _link         = link;
    _smMainPtr    = moduleBase + (nint)smMainInstanceRva; // address of the TSMMain instance global
    _elWindPtr    = moduleBase + (nint)elWindInstanceRva; // address of the TElWind instance global
    _handleOffset = controlHandleOffset;
    _current      = this;
    _watcher      = new Thread(WatchWindow) { IsBackground = true, Name = "SMA close interceptor" };
    _watcher.Start();
  }

  public void SetEnabled(bool enabled)
  {
    _enabled = enabled;
    lock (_subclassLock)
    {
      if (enabled)
        TryAttachCore();
      else
        RemoveSubclassCore();
    }
  }

  public void Dispose()
  {
    _disposed = true;
    lock (_subclassLock)
      RemoveSubclassCore();

    if (_current == this)
      _current = null;
  }

  /// <summary>
  ///   Returns true when the message must be swallowed (the close click was redirected to Hide). Must only be
  ///   called with a message retrieved with PM_REMOVE; exceptions are handled by the caller.
  /// </summary>
  public bool Peeked(Win32.MSG* msg) => TryHandleClose(msg->Message, msg->WParam, msg->Hwnd, "queue");

  private bool TryHandleClose(uint message, nint wParam, nint hwnd, string path)
  {
    if (message == Win32.WM_QUERYENDSESSION || message == Win32.WM_ENDSESSION)
    {
      _sessionEnding = true; // Windows is ending the session: never swallow another close.
      return false;
    }

    if (!_enabled || _sessionEnding ||
        message != Win32.WM_CLOSE && message != Win32.WM_SYSCOMMAND)
      return false;

    if (message == Win32.WM_SYSCOMMAND && (wParam & 0xFFF0) != Win32.SC_CLOSE)
      return false;

    // SuperMemo's visible main window is TElWind (TSMMain is a hidden controller form); resolve it lazily.
    var elWind = *(nint*)_elWindPtr;
    var smMain = *(nint*)_smMainPtr;
    if (elWind == 0 || smMain == 0 || *(nint*)(elWind + _handleOffset) != hwnd)
      return false;

    if (Win32.GetSystemMetrics(Win32.SM_SHUTTINGDOWN) != 0)
    {
      _sessionEnding = true;
      return false;
    }

    // MIHideSuperMemoClick ignores its Sender parameter and works on Self (whose TrayIcon1 it uses);
    // it runs here because the hook executes inside SuperMemo's own message loop, on its main thread.
    _caller.HideSuperMemo(smMain);
    _link.Log(AgentLogLevel.Debug, $"HideOnClose: swallowed the close click via {path}; SuperMemo is now hidden in the tray.");
    return true;
  }

  private void WatchWindow()
  {
    while (!_disposed)
    {
      try
      {
        lock (_subclassLock)
        {
          if (_enabled)
            TryAttachCore();
          else
            RemoveSubclassCore();
        }
      }
      catch (Exception ex)
      {
        _link.Log(AgentLogLevel.Error, ex.ToString());
      }

      Thread.Sleep(100);
    }
  }

  private void TryAttachCore()
  {
    if (_disposed)
      return;

    var hwnd = ReadWindowHandle();
    if (hwnd != 0 && hwnd == _subclassedHwnd)
      return;

    RemoveSubclassCore();
    if (hwnd == 0)
      return;

    var windowProc = (nint)(delegate* unmanaged<nint, uint, nint, nint, nint>)&WindowProc;
    var original = Win32.SetWindowLongPtr(hwnd, Win32.GWLP_WNDPROC, windowProc);
    if (original != 0)
    {
      _originalWndProc = original;
      _subclassedHwnd = hwnd;
      _link.Log(AgentLogLevel.Debug, $"HideOnClose: subclassed TElWind window 0x{hwnd:X}.");
    }
  }

  private void RemoveSubclassCore()
  {
    if (_subclassedHwnd == 0)
      return;

    var windowProc = (nint)(delegate* unmanaged<nint, uint, nint, nint, nint>)&WindowProc;
    if (_originalWndProc != 0 && Win32.GetWindowLongPtr(_subclassedHwnd, Win32.GWLP_WNDPROC) == windowProc)
      Win32.SetWindowLongPtr(_subclassedHwnd, Win32.GWLP_WNDPROC, _originalWndProc);

    _subclassedHwnd   = 0;
    _originalWndProc  = 0;
  }

  private nint ReadWindowHandle()
  {
    var elWind = *(nint*)_elWindPtr;
    return elWind == 0 ? 0 : *(nint*)(elWind + _handleOffset);
  }

  [System.Runtime.InteropServices.UnmanagedCallersOnly]
  private static nint WindowProc(nint hwnd, uint message, nint wParam, nint lParam)
  {
    var self = _current;
    if (self != null)
    {
      try
      {
        if (self.TryHandleClose(message, wParam, hwnd, "subclass"))
          return 0;
      }
      catch (Exception ex)
      {
        self._link.Log(AgentLogLevel.Error, ex.ToString());
      }

      var original = self._originalWndProc;
      if (original != 0)
        return Win32.CallWindowProc(original, hwnd, message, wParam, lParam);
    }

    return Win32.DefWindowProc(hwnd, message, wParam, lParam);
  }
}
