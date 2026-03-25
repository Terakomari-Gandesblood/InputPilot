using System.Windows;
using System.Windows.Threading;
using InputEnhancement.Core.Config;
using InputEnhancement.Platform.Win32;

namespace InputEnhancement.UI.Completion;

public sealed class CompletionPresenter : IDisposable
{
    private readonly ICompletionView _view;
    private readonly CaretLocator _caretLocator = new();
    private readonly DispatcherTimer _positionTimer;

    private FloatingPanelSettings _floatingPanelSettings = new();
    private string _overlayMode = "Fixed";
    private bool _enabled = true;
    private string _currentText = string.Empty;

    public bool HasCompletion => !string.IsNullOrWhiteSpace(_currentText);

    public CompletionPresenter(ICompletionView view)
    {
        _view = view ?? throw new ArgumentNullException(nameof(view));

        _positionTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(80) };
        _positionTimer.Tick += (_, _) =>
        {
            if (_enabled && HasCompletion && !string.Equals(_overlayMode, "Fixed", StringComparison.OrdinalIgnoreCase))
                UpdateCompletionPositionForFollowCaret();
        };
    }

    public void Dispose()
    {
        _positionTimer.Stop();
    }

    public void SetEnabled(bool enabled)
    {
        _enabled = enabled;
        RefreshVisibility();
    }

    public void ApplySettings(FloatingPanelSettings s)
    {
        _floatingPanelSettings = s ?? throw new ArgumentNullException(nameof(s));
        _overlayMode = s.Mode ?? "Fixed";

        if (string.Equals(_overlayMode, "Fixed", StringComparison.OrdinalIgnoreCase))
            _view.SetCompletionPosition(s.FixedLeft, s.FixedTop);

        RefreshVisibility();
        UpdateCompletionPositionForFollowCaret();
    }

    public void ShowCompletion(string text)
    {
        _currentText = text ?? string.Empty;
        _view.SetCompletionText(_currentText);
        RefreshVisibility();
        UpdateCompletionPositionForFollowCaret();
    }

    public void ClearCompletion()
    {
        _currentText = string.Empty;
        _view.SetCompletionText(string.Empty);
        RefreshVisibility();
    }

    private void RefreshVisibility()
    {
        if (!_enabled)
        {
            _view.SetCompletionVisible(false);
            _positionTimer.Stop();
            return;
        }

        if (string.Equals(_overlayMode, "Fixed", StringComparison.OrdinalIgnoreCase))
        {
            _view.SetCompletionVisible(true);
            _positionTimer.Stop();
            return;
        }

        _view.SetCompletionVisible(HasCompletion);

        if (HasCompletion) _positionTimer.Start();
        else _positionTimer.Stop();
    }

    private void UpdateCompletionPositionForFollowCaret()
    {
        if (!string.Equals(_overlayMode, "FollowCaret", StringComparison.OrdinalIgnoreCase))
            return;

        if (!HasCompletion)
            return;

        if (_caretLocator.TryGetCaretRect(out var caretPx))
        {
            double anchorPxX = caretPx.X;
            double anchorPxY = caretPx.Y + caretPx.Height;
            PlaceCompletionByAnchorPx(anchorPxX, anchorPxY);
            return;
        }

        if (_floatingPanelSettings.FallbackToFixed)
            _view.SetCompletionPosition(_floatingPanelSettings.FixedLeft, _floatingPanelSettings.FixedTop);
    }

    private void PlaceCompletionByAnchorPx(double anchorPxX, double anchorPxY)
    {
        if (_view is not System.Windows.Media.Visual v)
        {
            _view.SetCompletionPosition(anchorPxX + _floatingPanelSettings.OffsetX, anchorPxY + _floatingPanelSettings.OffsetY);
            return;
        }

        var anchorDip = ScreenUtil.ScreenPxToDip(v, anchorPxX, anchorPxY);

        double leftDip = anchorDip.X + _floatingPanelSettings.OffsetX;
        double topDip = anchorDip.Y + _floatingPanelSettings.OffsetY;

        double wDip = 200;
        double hDip = 60;

        if (_view is Window win)
        {
            wDip = win.ActualWidth > 1 ? win.ActualWidth : Math.Max(120, win.Width);
            hDip = win.ActualHeight > 1 ? win.ActualHeight : Math.Max(40, win.Height);
        }

        if (_floatingPanelSettings.ClampToWorkArea)
        {
            var clamped = ScreenUtil.ClampWindowToWorkAreaByPointPx(
                desiredLeftDip: leftDip,
                desiredTopDip: topDip,
                windowWidthDip: wDip,
                windowHeightDip: hDip,
                anchorPxX: anchorPxX,
                anchorPxY: anchorPxY,
                visualForDpi: v);

            leftDip = clamped.X;
            topDip = clamped.Y;
        }

        _view.SetCompletionPosition(leftDip, topDip);
    }
}