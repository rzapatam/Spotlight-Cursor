using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using SpotlightCursor.Native;
using Wpf.Ui.Controls;

namespace SpotlightCursor.UI;

public partial class MainWindow : FluentWindow
{
    private readonly MainViewModel _viewModel;
    private bool _allowClose;

    public MainWindow(MainViewModel viewModel)
    {
        _viewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();

        LivePreview.UpdateSettings(viewModel.CurrentSettings);
        viewModel.SettingsUpdated += settings => LivePreview.UpdateSettings(settings);
    }

    public void ForceClose()
    {
        _allowClose = true;
        Close();
    }

    public void BringToFront()
    {
        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        Topmost = true;
        Topmost = false;
        Focus();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        if (PresentationSource.FromVisual(this) is HwndSource source)
        {
            source.AddHook(WndProc);
        }
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == Win32Constants.WM_QUERYENDSESSION || msg == Win32Constants.WM_ENDSESSION)
        {
            _allowClose = true;
        }
        return IntPtr.Zero;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (Keyboard.FocusedElement is System.Windows.Controls.TextBox focusedBox)
        {
            BindingOperations.GetBindingExpression(focusedBox, System.Windows.Controls.TextBox.TextProperty)?.UpdateSource();
        }

        if (!_allowClose)
        {
            _viewModel.FlushSave();
            e.Cancel = true;
            Hide();
            return;
        }

        _viewModel.FlushSaveSync();
        base.OnClosing(e);
    }

    private void PreviewPulseButton_Click(object sender, RoutedEventArgs e)
    {
        LivePreview.TriggerSamplePulse();
        _viewModel.TriggerSamplePulseCommand.Execute(null);
    }
}
