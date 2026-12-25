# SuperMemoAssistant.Plugins.HideOnClose

The Hide on Close plugin makes clicking SuperMemo's close button hide SuperMemo to the tray instead of exiting it. Your collection stays loaded, and SuperMemo's own "Hide SuperMemo" behaviour does the hiding.

This plugin is part of [SuperMemoAssistant 20 Community](../../../README.md). It is **optional and is not in the installer**. Install it from **Browse plugins** in the SMA settings. After you install it, restart SMA.

## How it works

- The plugin is **enabled by default**. As soon as SuperMemo starts through SMA, clicking the close button (X) of SuperMemo's main window hides SuperMemo to the tray.
- To bring SuperMemo back, click its tray icon.
- **File > Exit** in SuperMemo, and **Exit** in the SMA tray menu, still exit SuperMemo as usual. The plugin only changes what the close button does.
- The setting takes effect the next time SuperMemo starts through SMA, and immediately when you save the plugin settings while SuperMemo is running.

## Turn it off

Open the settings of the Hide on Close plugin and clear **Hide SuperMemo when its close button is clicked**, then **Save**. You can also stop or uninstall the plugin in the SMA settings; the close button then behaves like it always did.

## Requirements

Hiding on close needs a SuperMemoAssistant that supports it. If you run an older SMA, the plugin writes a warning to the SMA log ("Open logs folder" in the SMA tray menu) and leaves the close button unchanged.
