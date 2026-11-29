using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using SpotlightCursor.Services;
using Forms = System.Windows.Forms;

namespace SpotlightCursor.UI;

public partial class ColorHexBox : UserControl
{
    public static readonly DependencyProperty ColorHexProperty =
        DependencyProperty.Register(
            nameof(ColorHex),
            typeof(string),
            typeof(ColorHexBox),
            new FrameworkPropertyMetadata("#FFD500", FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnColorHexChanged));

    private bool _updatingText;

    public string ColorHex
    {
        get => (string)GetValue(ColorHexProperty);
        set => SetValue(ColorHexProperty, value);
    }

    public ColorHexBox()
    {
        InitializeComponent();
        SyncTextFromProperty(ColorHex);
    }

    private static void OnColorHexChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ColorHexBox box && e.NewValue is string hex)
        {
            box.SyncTextFromProperty(hex);
        }
    }

    private void SyncTextFromProperty(string? hex)
    {
        string normalized = ColorHelper.NormalizeHex(hex, "#FFD500");
        if (HexInput.Text == normalized) return;
        _updatingText = true;
        HexInput.Text = normalized;
        _updatingText = false;
    }

    private void HexInput_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_updatingText) return;
        string raw = HexInput.Text.Trim();
        if (ColorHelper.TryParseRgb(raw, out byte r, out byte g, out byte b))
        {
            string normalized = $"#{r:X2}{g:X2}{b:X2}";
            if (!string.Equals(ColorHex, normalized, System.StringComparison.OrdinalIgnoreCase))
            {
                ColorHex = normalized;
            }
        }
    }

    private void HexInput_LostFocus(object sender, RoutedEventArgs e)
    {
        SyncTextFromProperty(ColorHex);
    }

    private void HexInput_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            SyncTextFromProperty(ColorHex);
            Keyboard.ClearFocus();
        }
    }

    private void SwatchButton_Click(object sender, RoutedEventArgs e)
    {
        using var dialog = new Forms.ColorDialog
        {
            FullOpen = true,
            AnyColor = true,
            Color = ColorHelper.ToDrawingColor(ColorHex, 1.0)
        };

        if (dialog.ShowDialog() == Forms.DialogResult.OK)
        {
            ColorHex = $"#{dialog.Color.R:X2}{dialog.Color.G:X2}{dialog.Color.B:X2}";
            SyncTextFromProperty(ColorHex);
        }
    }
}
