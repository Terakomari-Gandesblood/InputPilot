using InputEnhancement.Core.Correction;
using InputEnhancement.Platform.Win32;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace InputEnhancement.UI.Correction;

public partial class CorrectionWindow : Window, ICorrectionView
{
    public CorrectionWindow()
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

    public void ShowCorrection(CorrectionResult result, int selectedEditIndex = -1)
    {
        if (result == null) return;

        if (result.HasChanges)
        {
            int count = result.ChangeCount;

            if (selectedEditIndex < 0)
            {
                TitleTextBlock.Text = count <= 1
                    ? "发现 1 处可能问题（全部）"
                    : $"发现 {count} 处可能问题（全部）";
            }
            else
            {
                TitleTextBlock.Text = $"第 {selectedEditIndex + 1} / {count} 处问题";
            }

            RootBorder.BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 107, 107));
            TitleTextBlock.Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 138, 138));

            OriginalLabelTextBlock.Text = "原文";
            CorrectedLabelTextBlock.Text = "建议";

            var originalSegments = CorrectionHighlightBuilder.BuildOriginalSegments(result, selectedEditIndex);
            var correctedSegments = CorrectionHighlightBuilder.BuildCorrectedSegments(result, selectedEditIndex);

            RenderSegments(
                OriginalTextBlock,
                originalSegments,
                normalBrush: System.Windows.Media.Brushes.White,
                highlightBrush: new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 120, 120)),
                highlightWeight: FontWeights.SemiBold);

            RenderSegments(
                CorrectedTextBlock,
                correctedSegments,
                normalBrush: System.Windows.Media.Brushes.White,
                highlightBrush: new SolidColorBrush(System.Windows.Media.Color.FromRgb(120, 220, 140)),
                highlightWeight: FontWeights.SemiBold);

            HintTextBlock.Text = selectedEditIndex < 0
                ? "Tab 接受全部 · 切换当前项 · Esc 关闭"
                : "Tab 接受当前 · 切换当前项 · Esc 关闭";
        }
        else
        {
            TitleTextBlock.Text = "未发现明显问题";

            RootBorder.BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(120, 220, 140));
            TitleTextBlock.Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(120, 220, 140));

            OriginalLabelTextBlock.Text = "原文";
            OriginalTextBlock.Inlines.Clear();
            OriginalTextBlock.Inlines.Add(new Run(result.OriginalText ?? string.Empty)
            {
                Foreground = System.Windows.Media.Brushes.White
            });

            CorrectedLabelTextBlock.Text = "结果";
            CorrectedTextBlock.Inlines.Clear();
            CorrectedTextBlock.Inlines.Add(new Run("当前文本未发现明显问题。")
            {
                Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(120, 220, 140)),
                FontWeight = FontWeights.SemiBold
            });

            HintTextBlock.Text = "Esc 关闭";
        }
        RefreshWindowLayout();
    }

    public void SetCorrectionVisible(bool visible)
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

    public void SetCorrectionPosition(double left, double top)
    {
        Left = left;
        Top = top;
    }

    public void ShowPending(string originalText)
    {
        TitleTextBlock.Text = "检测中…";

        RootBorder.BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 107, 107));
        TitleTextBlock.Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 138, 138));

        OriginalLabelTextBlock.Text = "待检测文本";
        OriginalTextBlock.Inlines.Clear();
        OriginalTextBlock.Inlines.Add(new Run(originalText ?? string.Empty)
        {
            Foreground = System.Windows.Media.Brushes.White
        });

        CorrectedLabelTextBlock.Text = "结果";
        CorrectedTextBlock.Inlines.Clear();
        CorrectedTextBlock.Inlines.Add(new Run("检测中...")
        {
            Foreground = System.Windows.Media.Brushes.White
        });

        HintTextBlock.Text = "Esc 关闭";
        RefreshWindowLayout();
    }

    private static void RenderSegments(
    TextBlock textBlock,
    IReadOnlyList<CorrectionHighlightBuilder.Segment> segments,
    System.Windows.Media.Brush normalBrush,
    System.Windows.Media.Brush highlightBrush,
    FontWeight? highlightWeight = null)
    {
        textBlock.Inlines.Clear();

        foreach (var seg in segments)
        {
            if (string.IsNullOrEmpty(seg.Text))
                continue;

            var run = new Run(seg.Text)
            {
                Foreground = seg.IsHighlighted ? highlightBrush : normalBrush
            };

            if (seg.IsHighlighted && highlightWeight.HasValue)
                run.FontWeight = highlightWeight.Value;

            textBlock.Inlines.Add(run);
        }
    }

    private void RefreshWindowLayout()
    {
        InvalidateMeasure();
        UpdateLayout();
    }
}