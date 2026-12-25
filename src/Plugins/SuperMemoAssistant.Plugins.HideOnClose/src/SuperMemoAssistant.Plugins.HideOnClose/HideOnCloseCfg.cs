namespace SuperMemoAssistant.Plugins.HideOnClose;

using System.ComponentModel;
using Forge.Forms.Annotations;
using Newtonsoft.Json;
using SuperMemoAssistant.Services.UI.Configuration;
using SuperMemoAssistant.Sys.ComponentModel;

/// <summary>The settings of the Hide on Close plugin.</summary>
[Form(Mode = DefaultFields.None)]
[Title("Hide on Close Settings", IsVisible = "{Env DialogHostContext}")]
[DialogAction("cancel", "Cancel", IsCancel = true)]
[DialogAction("save", "Save", IsDefault = true, Validates = true)]
public class HideOnCloseCfg : CfgBase<HideOnCloseCfg>, INotifyPropertyChangedEx
{
  /// <summary>Hide SuperMemo to the tray instead of exiting when its close button is clicked. On by default.</summary>
  [Field(Name = "Hide SuperMemo when its close button is clicked")]
  public bool Enabled { get; set; } = true;

  /// <inheritdoc />
  [JsonIgnore]
  public bool IsChanged { get; set; }

  /// <inheritdoc />
  public override string ToString() => "Hide on Close";

  /// <inheritdoc />
  public event PropertyChangedEventHandler? PropertyChanged;
}
