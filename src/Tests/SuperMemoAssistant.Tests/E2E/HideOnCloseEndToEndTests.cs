// Runtime proof: a close click on SuperMemo's main window is redirected to its built-in Hide SuperMemo action.
namespace SuperMemoAssistant.Tests.E2E;

using System.Runtime.InteropServices;
using Process.NET;
using Process.NET.Memory;
using SuperMemoAssistant.Hooks.Agent;
using SuperMemoAssistant.Hooks.Symbols;
using SuperMemoAssistant.SuperMemo;
using SuperMemoAssistant.SuperMemo.Hooks;
using Xunit;

[Collection("SuperMemo E2E")]
public sealed class HideOnCloseEndToEndTests
{
  private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(100);
  private static readonly string   LogPath  = Path.Combine(Path.GetTempPath(), "sma-e2e-hide-on-close.log");

  /// <summary>Opt-in (SMA_E2E=1): starts a sandboxed SuperMemo 20, enables HideOnClose and posts SC_CLOSE to its main window.</summary>
  [Fact(Timeout = 150_000)]
  public Task Agent_PostedCloseCommand_HidesSuperMemoInsteadOfClosing() => RunCloseTest(sendSynchronously: false, TestContext.Current.CancellationToken);

  /// <summary>Opt-in (SMA_E2E=1): the real title-bar close path delivers SC_CLOSE straight to the window procedure.</summary>
  [Fact(Timeout = 150_000)]
  public Task Agent_SentCloseCommand_HidesSuperMemoInsteadOfClosing() => RunCloseTest(sendSynchronously: true, TestContext.Current.CancellationToken);

  private static async Task RunCloseTest(bool sendSynchronously, CancellationToken cancellationToken)
  {
    var smRoot = SuperMemoLocation.Root ?? "";
    var agent  = Path.Combine(SmaAppHarness.AppDir, "SuperMemoAssistant.Hooks.Agent.dll");
    Assert.SkipUnless(Environment.GetEnvironmentVariable("SMA_E2E") == "1", "Set SMA_E2E=1 to run the SuperMemo end-to-end test.");
    Assert.SkipUnless(File.Exists(Path.Combine(smRoot, "sm20.exe")) && File.Exists(agent), "sm20.exe or the published agent is missing.");

    using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
    deadline.CancelAfter(Deadline);
    File.WriteAllText(LogPath, "");

    using var registry = new RegistryGuard();
    using var box      = SuperMemoSandbox.Create(smRoot);
    using var desktop  = new HiddenDesktop();

    var symbols = SymbolResolver.ResolveVerified(box.ExePath);
    var events  = new List<string>();
    using var connection = new AgentConnection([new NullSink()]);

    var process = NativeProcess.StartSuspended(box.ExePath, $"\"{box.KnoPath}\"", box.Root, desktop.StartupDesktop);
    try
    {
      desktop.Track(process.ProcessHandle);

      var handshake = connection.HandshakeAsync(
        _ => new ConfigureAgent(process.MainThreadId, symbols.ToAgentFunctions(),
                                symbols.Offset(NativePointer.ElWdw_ComponentsDataPtr), symbols.Offset(NativePointer.Queue_SizeOffset),
                                symbols.Pointers[NativePointer.SMMain_InstancePtr], symbols.Pointers[NativePointer.ElWdw_InstancePtr],
                                symbols.Offset(NativePointer.Control_HandleOffset), symbols.HideSuperMemoClickRva,
                                [Path.Combine(box.CollectionDir, "info", "elementinfo.dat").ToLowerInvariant()]),
        Deadline);
      var started = AgentInjector.InjectAsync(process, agent, connection.PipeName);
      Step("injecting the agent");
      var ready = await handshake;
      Assert.Equal(0u, await started);
      Assert.Equal(process.ProcessId, ready.ProcessId);
      Assert.True(symbols.HideSuperMemoClickRva > 0, "TSMMain.MIHideSuperMemoClick was not resolved.");

      using var answerer = new CancellationTokenSource();
      var promptThread = StartupPromptAnswerer.Start(desktop.Handle, process.ProcessId, answerer.Token, events);
      NativeProcess.Resume(process.ThreadHandle);

      using var sm      = new ProcessSharp(process.ProcessId, MemoryType.Remote);
      var elWindVar     = symbols.GlobalAddress(NativePointer.ElWdw_InstancePtr, (IntPtr)ready.ModuleBase);
      var loadedElement = symbols.Offset(NativePointer.ElWdw_ElementIdPtr);
      var elWind        = await PollAsync(() => sm.Memory.Read<IntPtr>(elWindVar), p => p != IntPtr.Zero, deadline.Token);
      Step($"ElWind = 0x{(long)elWind:X}; waiting for a loaded element");
      await PollAsync(() => sm.Memory.Read<int>(elWind + loadedElement), id => id > 0, deadline.Token);

      var mainWindow = await PollAsync(
        () => StartupPromptAnswerer.Windows(desktop.Handle, process.ProcessId)
                                     .FirstOrDefault(h => StartupPromptAnswerer.ClassName(h) == "TElWind"),
        h => h != IntPtr.Zero && IsWindowVisible(h), deadline.Token);
      Step($"TElWind main window 0x{(long)mainWindow:X}; enabling HideOnClose");
      connection.SetHideOnClose(true);
      await Task.Delay(500, deadline.Token);
      CloseOnDesktop(desktop.Handle, mainWindow, sendSynchronously);

      await PollAsync(() => IsWindowVisible(mainWindow), visible => !visible, TimeoutAfter(10));
      string[] mainWindows = ["TElWind", "TAncestors", "TElDataWind", "TStats"];
      await PollAsync(() => StartupPromptAnswerer.Windows(desktop.Handle, process.ProcessId)
                                                       .Any(h => mainWindows.Contains(StartupPromptAnswerer.ClassName(h))),
                      any => !any, TimeoutAfter(10));
      Assert.False(System.Diagnostics.Process.GetProcessById(process.ProcessId).HasExited);
      Step("SC_CLOSE hid the SuperMemo windows and the process is still running");

      answerer.Cancel();
      promptThread.Join();
    }
    finally
    {
      lock (events)
        foreach (var e in events)
          Step("harness: " + e);

      desktop.Dispose();
      NativeProcess.Close(process.ThreadHandle);
      NativeProcess.Close(process.ProcessHandle);
    }
  }

  private static CancellationToken TimeoutAfter(int seconds) => new CancellationTokenSource(TimeSpan.FromSeconds(seconds)).Token;

  private static void Step(string message) =>
    File.AppendAllText(LogPath, $"{DateTime.Now:HH:mm:ss.fff} {message}{Environment.NewLine}");

  private static async Task<T> PollAsync<T>(Func<T> read, Func<T, bool> done, CancellationToken token)
  {
    while (true)
    {
      var value = read();
      if (done(value))
        return value;

      await Task.Delay(250, token);
    }
  }

  private static void CloseOnDesktop(nint desktop, nint hwnd, bool sendSynchronously)
  {
    Exception? error = null;
    var thread = new Thread(() =>
    {
      try
      {
        if (!SetThreadDesktop(desktop))
          throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());

        const int WM_SYSCOMMAND = 0x0112;
        const int SC_CLOSE      = 0xF060;
        if (sendSynchronously)
          SendMessageW(hwnd, WM_SYSCOMMAND, SC_CLOSE, 0);
        else
          PostMessageW(hwnd, WM_SYSCOMMAND, SC_CLOSE, 0);
      }
      catch (Exception ex)
      {
        error = ex;
      }
    });
    thread.Start();
    thread.Join();
    if (error != null)
      throw error;
  }

  [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool IsWindowVisible(nint hwnd);
  [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool PostMessageW(nint hwnd, int msg, nint wParam, nint lParam);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern nint SendMessageW(nint hwnd, uint msg, nint wParam, nint lParam);
  [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool SetThreadDesktop(nint desktop);

  private sealed class NullSink : ISMAHookIO
  {
    public IEnumerable<string> GetTargetFilePaths() => [];
    public void OnFileCreate(string filePath, IntPtr fileHandle) { }
    public void OnFileSeek(IntPtr fileHandle, uint position) { }
    public void OnFileWrite(IntPtr fileHandle, byte[] buffer, uint count) { }
    public void OnFileClose(IntPtr fileHandle) { }
  }
}
