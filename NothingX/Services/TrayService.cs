using System;
using System.IO;
using NothingX.Models;
using NothingX.ViewModels;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace NothingX.Services;

/// <summary>
/// Native Windows System Tray integration for quick ANC / Spatial / Ultra Bass / Personal Sound
/// switching and live battery readouts without keeping the main window open.
/// </summary>
public sealed class TrayService : IDisposable
{
    private readonly Forms.NotifyIcon _notifyIcon;
    private readonly MainViewModel _vm;
    private readonly Action _restoreWindow;
    private readonly Action _exitApp;

    private readonly Forms.ToolStripMenuItem _headerItem;
    private readonly Forms.ToolStripMenuItem _ancNcItem;
    private readonly Forms.ToolStripMenuItem _ancTransItem;
    private readonly Forms.ToolStripMenuItem _ancOffItem;
    private readonly Forms.ToolStripMenuItem _ultraBassItem;
    private readonly Forms.ToolStripMenuItem _lowLagItem;
    private readonly Forms.ToolStripMenuItem _personalSoundItem;
    private readonly Forms.ToolStripMenuItem _minimizeToTrayItem;

    public TrayService(MainViewModel vm, Action restoreWindow, Action exitApp)
    {
        _vm = vm;
        _restoreWindow = restoreWindow;
        _exitApp = exitApp;

        var menu = new Forms.ContextMenuStrip();

        _headerItem = new Forms.ToolStripMenuItem("Nothing X · Disconnected") { Enabled = false };
        menu.Items.Add(_headerItem);
        menu.Items.Add(new Forms.ToolStripSeparator());

        _ancNcItem = new Forms.ToolStripMenuItem("Noise Cancellation", null, (_, _) => RunOnUi(() => _vm.SetAncModeCommand.Execute("NoiseCancellation")));
        _ancTransItem = new Forms.ToolStripMenuItem("Transparency", null, (_, _) => RunOnUi(() => _vm.SetAncModeCommand.Execute("Transparency")));
        _ancOffItem = new Forms.ToolStripMenuItem("Noise Control Off", null, (_, _) => RunOnUi(() => _vm.SetAncModeCommand.Execute("Off")));
        menu.Items.Add(_ancNcItem);
        menu.Items.Add(_ancTransItem);
        menu.Items.Add(_ancOffItem);
        menu.Items.Add(new Forms.ToolStripSeparator());

        _ultraBassItem = new Forms.ToolStripMenuItem("Ultra Bass", null, (_, _) => RunOnUi(() =>
        {
            _vm.Device.UltraBassEnabled = !_vm.Device.UltraBassEnabled;
            _vm.ToggleUltraBassCommand.Execute(null);
        }));
        _lowLagItem = new Forms.ToolStripMenuItem("Low Lag Mode", null, (_, _) => RunOnUi(() =>
        {
            _vm.Device.LowLatencyMode = !_vm.Device.LowLatencyMode;
            _vm.ToggleLowLatencyCommand.Execute(null);
        }));
        _personalSoundItem = new Forms.ToolStripMenuItem("Personal Sound Profile", null, (_, _) => RunOnUi(() =>
        {
            _vm.Device.PersonalSoundEnabled = !_vm.Device.PersonalSoundEnabled;
            _vm.TogglePersonalSoundCommand.Execute(null);
        }));
        menu.Items.Add(_ultraBassItem);
        menu.Items.Add(_lowLagItem);
        menu.Items.Add(_personalSoundItem);
        menu.Items.Add(new Forms.ToolStripSeparator());

        _minimizeToTrayItem = new Forms.ToolStripMenuItem("Minimize to Tray on Close", null, (_, _) => RunOnUi(() =>
        {
            _vm.MinimizeToTray = !_vm.MinimizeToTray;
        }));
        menu.Items.Add(_minimizeToTrayItem);
        menu.Items.Add(new Forms.ToolStripMenuItem("Open Nothing X", null, (_, _) => RunOnUi(_restoreWindow)));
        menu.Items.Add(new Forms.ToolStripMenuItem("Exit", null, (_, _) => RunOnUi(_exitApp)));

        menu.Opening += (_, _) => RefreshMenuState();

        _notifyIcon = new Forms.NotifyIcon
        {
            Icon = LoadAppIcon(),
            Text = "Nothing X",
            Visible = true,
            ContextMenuStrip = menu
        };
        _notifyIcon.DoubleClick += (_, _) => RunOnUi(_restoreWindow);

        _vm.PropertyChanged += OnStateChanged;
        _vm.Device.PropertyChanged += OnStateChanged;
        _vm.Device.Battery.PropertyChanged += OnStateChanged;
        RefreshTooltip();
    }

    private static Drawing.Icon LoadAppIcon()
    {
        try
        {
            string? exePath = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
            {
                var extracted = Drawing.Icon.ExtractAssociatedIcon(exePath);
                if (extracted != null) return extracted;
            }
        }
        catch { }

        return Drawing.SystemIcons.Application;
    }

    private void OnStateChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        RefreshTooltip();
    }

    private void RefreshTooltip()
    {
        try
        {
            string text;
            if (!_vm.Device.IsConnected)
            {
                text = "Nothing X · Not connected";
            }
            else if (_vm.IsSingleBattery)
            {
                text = $"{_vm.Device.Name} · {_vm.Device.Battery.Case}%";
            }
            else
            {
                text = $"{_vm.Device.Name} · L {_vm.Device.Battery.Left}% R {_vm.Device.Battery.Right}%";
            }

            // NotifyIcon.Text limit is 63 characters on Windows
            _notifyIcon.Text = text.Length > 63 ? text[..63] : text;
        }
        catch { }
    }

    private void RefreshMenuState()
    {
        bool connected = _vm.Device.IsConnected;
        var caps = _vm.Caps;

        if (!connected)
        {
            _headerItem.Text = "Nothing X · Disconnected";
        }
        else if (_vm.IsSingleBattery)
        {
            _headerItem.Text = $"{_vm.Device.Name} · {_vm.Device.Battery.Case}%";
        }
        else
        {
            string caseStr = _vm.Device.Battery.HasCase ? $" · C {_vm.Device.Battery.Case}%" : "";
            _headerItem.Text = $"{_vm.Device.Name} · L {_vm.Device.Battery.Left}% · R {_vm.Device.Battery.Right}%{caseStr}";
        }

        bool canAnc = connected && caps.SupportsAnc;
        _ancNcItem.Visible = canAnc;
        _ancTransItem.Visible = canAnc;
        _ancOffItem.Visible = canAnc;
        _ancNcItem.Checked = _vm.Device.AncMode == AncMode.NoiseCancellation;
        _ancTransItem.Checked = _vm.Device.AncMode == AncMode.Transparency;
        _ancOffItem.Checked = _vm.Device.AncMode == AncMode.Off;

        _ultraBassItem.Visible = connected && caps.SupportsUltraBass;
        _ultraBassItem.Checked = _vm.Device.UltraBassEnabled;

        _lowLagItem.Visible = connected;
        _lowLagItem.Checked = _vm.Device.LowLatencyMode;

        _personalSoundItem.Visible = connected && caps.SupportsAudiodo;
        _personalSoundItem.Checked = _vm.Device.PersonalSoundEnabled;

        _minimizeToTrayItem.Checked = _vm.MinimizeToTray;
    }

    private static void RunOnUi(Action action)
    {
        var disp = System.Windows.Application.Current?.Dispatcher;
        if (disp != null)
            disp.BeginInvoke(action);
        else
            action();
    }

    public void Dispose()
    {
        _vm.PropertyChanged -= OnStateChanged;
        _vm.Device.PropertyChanged -= OnStateChanged;
        _vm.Device.Battery.PropertyChanged -= OnStateChanged;
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
    }
}
