using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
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

    protected override void OnClosing(CancelEventArgs e)
    {
        if (Keyboard.FocusedElement is System.Windows.Controls.TextBox focusedBox)
        {
            BindingOperations.GetBindingExpression(focusedBox, System.Windows.Controls.TextBox.TextProperty)?.UpdateSource();
        }
        _viewModel.FlushSave();

        if (!_allowClose)
        {
            e.Cancel = true;
            Hide();
            return;
        }
        base.OnClosing(e);
    }

    private void PreviewPulseButton_Click(object sender, RoutedEventArgs e)
    {
        LivePreview.TriggerSamplePulse();
        _viewModel.TriggerSamplePulseCommand.Execute(null);
    }
}
