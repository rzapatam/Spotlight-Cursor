using System;
using System.Drawing;
using System.Windows.Forms;
using SpotlightCursor.Models;
using SpotlightCursor.Services;

namespace SpotlightCursor.UI;

public interface ITrayIconManager
{
    void UpdateState(AppSettings settings);
}

public sealed class TrayIconManager : ITrayIconManager, IDisposable
{
    private readonly NotifyIcon _notifyIcon;
    private readonly ToolStripMenuItem _toggleEnabledItem;
    private readonly ToolStripMenuItem _toggleSpotlightItem;
    private readonly ToolStripMenuItem _toggleMagnifierItem;
    private readonly ToolStripMenuItem _toggleSingleWindowItem;
    private readonly Font _boldFont;
    private Icon? _currentIcon;
    private string? _lastIconColorHex;
    private bool? _lastIconActive;
    private bool _disposed;

    public event Action? OpenSettingsRequested;
    public event Action? ToggleEnabledRequested;
    public event Action? ToggleSpotlightRequested;
    public event Action? ToggleMagnifierRequested;
    public event Action? ToggleSingleWindowRequested;
    public event Action? TriggerPulseRequested;
    public event Action<string>? PresetRequested;
    public event Action? RestoreCursorRequested;
    public event Action? ExitRequested;

    public TrayIconManager()
    {
        _notifyIcon = new NotifyIcon
        {
            Text = "Spotlight Cursor",
            Visible = true
        };
        _notifyIcon.DoubleClick += (_, _) => OpenSettingsRequested?.Invoke();

        var menu = new ContextMenuStrip();
        _boldFont = new Font(menu.Font, FontStyle.Bold);

        var openItem = new ToolStripMenuItem("Abrir configuración", null, (_, _) => OpenSettingsRequested?.Invoke())
        {
            Font = _boldFont
        };
        menu.Items.Add(openItem);
        menu.Items.Add(new ToolStripSeparator());

        _toggleEnabledItem = new ToolStripMenuItem("Resaltador activo", null, (_, _) => ToggleEnabledRequested?.Invoke());
        _toggleSpotlightItem = new ToolStripMenuItem("Modo Spotlight (Foco)", null, (_, _) => ToggleSpotlightRequested?.Invoke());
        _toggleMagnifierItem = new ToolStripMenuItem("Lupa circular", null, (_, _) => ToggleMagnifierRequested?.Invoke());
        _toggleSingleWindowItem = new ToolStripMenuItem("Modo Ventana Compartida", null, (_, _) => ToggleSingleWindowRequested?.Invoke());

        menu.Items.Add(_toggleEnabledItem);
        menu.Items.Add(_toggleSpotlightItem);
        menu.Items.Add(_toggleMagnifierItem);
        menu.Items.Add(_toggleSingleWindowItem);
        menu.Items.Add(new ToolStripMenuItem("Llamado de atención (Pulso)", null, (_, _) => TriggerPulseRequested?.Invoke()));
        menu.Items.Add(new ToolStripSeparator());

        var presetsMenu = new ToolStripMenuItem("Perfiles rápidos");
        foreach (var preset in PresetFactory.Presets)
        {
            string name = preset.Name;
            presetsMenu.DropDownItems.Add(new ToolStripMenuItem(name, null, (_, _) => PresetRequested?.Invoke(name)));
        }
        menu.Items.Add(presetsMenu);

        menu.Items.Add(new ToolStripMenuItem("Restaurar cursor original", null, (_, _) => RestoreCursorRequested?.Invoke()));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem("Salir", null, (_, _) => ExitRequested?.Invoke()));

        _notifyIcon.ContextMenuStrip = menu;
    }

    public void UpdateState(AppSettings settings)
    {
        if (_disposed) return;

        _toggleEnabledItem.Checked = settings.IsEnabled;
        _toggleSpotlightItem.Checked = settings.IsEnabled && settings.Mode == HighlightMode.Spotlight;
        _toggleMagnifierItem.Checked = settings.MagnifierEnabled;
        _toggleSingleWindowItem.Checked = settings.SingleWindowCursorEnabled;

        bool active = settings.IsEnabled || settings.MagnifierEnabled || settings.SingleWindowCursorEnabled;
        _notifyIcon.Text = active
            ? $"Spotlight Cursor — {settings.ActivePresetName}"
            : "Spotlight Cursor (Pausado)";

        if (!string.Equals(_lastIconColorHex, settings.PrimaryColorHex, StringComparison.OrdinalIgnoreCase) ||
            _lastIconActive != active)
        {
            Icon newIcon = IconGenerator.CreateTrayIcon(settings.PrimaryColorHex, active);
            _notifyIcon.Icon = newIcon;
            _currentIcon?.Dispose();
            _currentIcon = newIcon;
            _lastIconColorHex = settings.PrimaryColorHex;
            _lastIconActive = active;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _notifyIcon.Visible = false;
        _notifyIcon.ContextMenuStrip?.Dispose();
        _notifyIcon.Dispose();
        _boldFont.Dispose();
        _currentIcon?.Dispose();
    }
}
