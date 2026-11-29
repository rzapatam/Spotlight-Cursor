using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using SpotlightCursor.Models;

namespace SpotlightCursor.UI;

public partial class HotkeyBox : UserControl
{
    public static readonly DependencyProperty BindingProperty =
        DependencyProperty.Register(
            nameof(Binding),
            typeof(HotkeyBinding),
            typeof(HotkeyBox),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnBindingChanged));

    public HotkeyBinding? Binding
    {
        get => (HotkeyBinding?)GetValue(BindingProperty);
        set => SetValue(BindingProperty, value);
    }

    public HotkeyBox()
    {
        InitializeComponent();
        UpdateText(Binding);
    }

    private static void OnBindingChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is HotkeyBox box)
        {
            box.UpdateText(e.NewValue as HotkeyBinding);
        }
    }

    private void UpdateText(HotkeyBinding? binding)
    {
        KeyInputBox.Text = binding?.ToDisplayString() ?? "Sin asignar";
    }

    private void KeyInputBox_GotFocus(object sender, RoutedEventArgs e)
    {
        KeyInputBox.Text = "Presiona combinación...";
    }

    private void KeyInputBox_LostFocus(object sender, RoutedEventArgs e)
    {
        UpdateText(Binding);
    }

    private void KeyInputBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        e.Handled = true;
        Key key = e.Key == Key.System ? e.SystemKey : e.Key;

        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
            or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
        {
            return;
        }

        ModifierKeys mods = Keyboard.Modifiers;
        if (mods == ModifierKeys.None)
        {
            return;
        }

        Binding = new HotkeyBinding(mods, key);
        UpdateText(Binding);
        Keyboard.ClearFocus();
    }

    private void ClearButton_Click(object sender, RoutedEventArgs e)
    {
        Binding = new HotkeyBinding(ModifierKeys.None, Key.None);
        UpdateText(Binding);
    }
}
