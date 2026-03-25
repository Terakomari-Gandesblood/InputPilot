using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using InputEnhancement.Core.Config;
using InputEnhancement.Core.Translation;
using InputEnhancement.Platform.Win32;

namespace InputEnhancement.UI.Translation;

public partial class TranslationWindow : Window, ITranslationView
{
    private bool _initialized;

    public TranslationWindow()
    {
        InitializeComponent();

        SourceInitialized += (_, _) =>
        {
            if (_initialized) return;
            _initialized = true;
            Win32WindowStyles.MakeClickThroughAndNoActivate(this);
        };

        Closing += (_, e) =>
        {
            if (InputEnhancement.App.IsExiting) return;
            e.Cancel = true;
            Hide();
        };
    }

    public void ShowPending(string originalText)
    {
        TitleTextBlock.Text = "翻译中…";

        OriginalLabelTextBlock.Text = "原文";
        OriginalTextBlock.Inlines.Clear();
        OriginalTextBlock.Inlines.Add(new Run(originalText ?? string.Empty)
        {
            Foreground = System.Windows.Media.Brushes.White
        });

        TranslatedLabelTextBlock.Text = "翻译结果";
        TranslatedTextBlock.Inlines.Clear();
        TranslatedTextBlock.Inlines.Add(new Run("翻译中...")
        {
            Foreground = System.Windows.Media.Brushes.White
        });

        HintTextBlock.Text = "Esc 关闭";
        RefreshWindowLayout();
    }

    public void ShowTranslation(TranslationResult result)
    {
        if (result == null) return;

        TitleTextBlock.Text = string.IsNullOrWhiteSpace(result.TargetLanguage)
            ? "翻译完成"
            : $"翻译完成 · {result.TargetLanguage}";

        OriginalLabelTextBlock.Text = "原文";
        OriginalTextBlock.Inlines.Clear();
        OriginalTextBlock.Inlines.Add(new Run(result.OriginalText ?? string.Empty)
        {
            Foreground = System.Windows.Media.Brushes.White
        });

        TranslatedLabelTextBlock.Text = "翻译结果";
        TranslatedTextBlock.Inlines.Clear();
        TranslatedTextBlock.Inlines.Add(new Run(result.TranslatedText ?? string.Empty)
        {
            Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(126, 200, 255)),
            FontWeight = FontWeights.SemiBold
        });

        HintTextBlock.Text = "Tab 接受翻译 · Esc 关闭";
        RefreshWindowLayout();
    }

    public void SetTranslationVisible(bool visible)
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

    public void SetTranslationPosition(double left, double top)
    {
        Left = left;
        Top = top;
    }

    public void ApplyFloatingPanelSettings(FloatingPanelSettings s)
    {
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
            SizeToContent = SizeToContent.Height;
            Width = Math.Max(420, s.FixedWidth);
        }
    }

    private void RefreshWindowLayout()
    {
        InvalidateMeasure();
        UpdateLayout();
    }
}