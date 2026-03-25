using System.Windows;
using System.Windows.Media;
using InputEnhancement.Core.Config;
using InputEnhancement.Platform.Win32;

namespace InputEnhancement.UI.Completion;

public partial class CompletionWindow : Window, ICompletionView
{
    private bool _initialized;

    public CompletionWindow()
    {
        InitializeComponent();

        Win32WindowStyles.MakeClickThroughAndNoActivate(this);

        Closing += (_, e) =>
        {
            if (InputEnhancement.App.IsExiting) return;
            e.Cancel = true;
            Hide();
        };
    }

    public void SetCompletionText(string text) => Txt.Text = text ?? string.Empty;

    public void SetCompletionVisible(bool visible)
    {
        if (visible)
        {
            if (!IsVisible) Show();
        }
        else
        {
            if (IsVisible) Hide();
        }
    }

    public void SetCompletionPosition(double left, double top)
    {
        Left = left;
        Top = top;
    }

    public void ApplyFloatingPanelSettings(FloatingPanelSettings s)
    {
        // Fixed 的默认位置
        if (string.Equals(s.Mode, "Fixed", StringComparison.OrdinalIgnoreCase))
        {
            Left = s.FixedLeft;
            Top = s.FixedTop;
        }

        MaxWidth = s.MaxWidth;
        MaxHeight = s.MaxHeight;

        if (s.FixedSizeEnabled)
        {
            SizeToContent = SizeToContent.Manual;
            Width = s.FixedWidth;
            Height = s.FixedHeight;
        }
        else
        {
            // 自动随文本变化
            SizeToContent = SizeToContent.WidthAndHeight;
            MinWidth = 60;
            MinHeight = 20;
        }

        Txt.FontSize = s.FontSize;
        RootBorder.CornerRadius = new CornerRadius(s.CornerRadius);
        RootBorder.Padding = new Thickness(s.Padding);

        var a = (byte)Math.Clamp((int)(255 * s.BackgroundOpacity), 0, 255);
        RootBorder.Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(a, 0, 0, 0));
    }
}