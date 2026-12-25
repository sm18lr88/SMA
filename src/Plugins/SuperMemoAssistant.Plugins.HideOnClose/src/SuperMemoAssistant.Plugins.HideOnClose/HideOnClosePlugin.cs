namespace SuperMemoAssistant.Plugins.HideOnClose;

using System;
using Anotar.Serilog;
using PluginManager.Remoting;
using SuperMemoAssistant.Extensions;
using SuperMemoAssistant.Interop.Plugins;
using SuperMemoAssistant.Services;
using SuperMemoAssistant.Services.IO.HotKeys;
using SuperMemoAssistant.Services.UI.Configuration;

/// <summary>
///   Hides SuperMemo to the tray instead of exiting when its close button is clicked, using SuperMemo's built-in
///   "Hide SuperMemo" behaviour. File &gt; Exit and the tray menu's Exit still exit SuperMemo.
/// </summary>
public class HideOnClosePlugin : SMAPluginBase<HideOnClosePlugin>
{
  private bool _hideOnCloseApplied;

  /// <summary>The plugin settings.</summary>
  public HideOnCloseCfg Config { get; private set; } = new();

  /// <inheritdoc />
  public override string Name => "Hide on Close";

  /// <inheritdoc />
  public override bool HasSettings => true;

  /// <inheritdoc />
  protected override void OnPluginInitialized()
  {
    Config = Svc.Configuration.Load<HideOnCloseCfg>() ?? new HideOnCloseCfg();

    base.OnPluginInitialized();
  }

  /// <inheritdoc />
  protected override void OnSMStarted(bool wasSMAlreadyStarted)
  {
    ApplyHideOnClose(Config.Enabled);

    base.OnSMStarted(wasSMAlreadyStarted);
  }

  /// <inheritdoc />
  public override void ShowSettings()
  {
    var window = ConfigurationWindow.ShowAndActivate("Hide on Close Settings", HotKeyManager.Instance, Config);

    if (window == null)
      return;

    window.SaveMethod = _ =>
    {
      Svc.Configuration.SaveAsync(Config).RunAsync(ex => LogTo.Error(ex, "Hide on Close: the settings could not be saved"));
      ApplyHideOnClose(Config.Enabled);
    };
  }

  /// <inheritdoc />
  protected override void Dispose(bool disposing)
  {
    if (disposing && _hideOnCloseApplied)
      ApplyHideOnClose(false);

    base.Dispose(disposing);
  }

  /// <summary>
  ///   Sets ISuperMemo.HideOnClose on the running SuperMemo. The RPC member is new, so an older host answers with a
  ///   <see cref="RemoteException" />, and a closed connection arrives as a <see cref="RemotingException" />, exactly
  ///   like the command palette's optional calls; a failure only warns and leaves the plugin off.
  /// </summary>
  private void ApplyHideOnClose(bool enabled)
  {
    try
    {
      if (Svc.SM is not { } sm)
        return;

      sm.HideOnClose = enabled;
      _hideOnCloseApplied = enabled;
    }
    catch (Exception ex) when (ex is RemotingException or RemoteException)
    {
      _hideOnCloseApplied = false;
      LogTo.Warning(ex, "Hide on Close: the running SuperMemoAssistant does not support hiding on close");
    }
  }
}
