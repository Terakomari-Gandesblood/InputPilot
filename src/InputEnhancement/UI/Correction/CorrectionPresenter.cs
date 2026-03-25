using System.Windows;
using InputEnhancement.Core.Config;
using InputEnhancement.Core.Correction;
using InputEnhancement.Platform.Win32;

namespace InputEnhancement.UI.Correction;

public sealed class CorrectionPresenter
{
    private readonly ICorrectionView _view;
    private readonly CaretLocator _caretLocator = new();

    private FloatingPanelSettings _overlaySettings = new();
    private bool _enabled = true;
    private CorrectionResult? _currentResult;

    public bool HasActiveCorrection => _currentResult != null;

    public CorrectionResult? CurrentResult => _currentResult;

    public CorrectionPresenter(ICorrectionView view)
    {
        _view = view ?? throw new ArgumentNullException(nameof(view));
    }

    public void SetEnabled(bool enabled)
    {
        _enabled = enabled;
        if (!_enabled)
            Hide();
    }

    public void ApplyFloatingPanelSettings(FloatingPanelSettings s)
    {
        _overlaySettings = s ?? throw new ArgumentNullException(nameof(s));
    }

    public void Show(CorrectionResult result, int selectedEditIndex = -1)
    {
        if (!_enabled || result == null)
            return;

        _currentResult = result;
        _view.ShowCorrection(result, selectedEditIndex);
        _view.SetCorrectionVisible(true);

        PlaceNearCaretOrFallback();
    }

    public void ShowPending(string originalText)
    {
        if (!_enabled)
            return;

        _view.ShowPending(originalText);
        _view.SetCorrectionVisible(true);
        PlaceNearCaretOrFallback();
    }

    public void Hide()
    {
        _currentResult = null;
        _view.SetCorrectionVisible(false);
    }

    private void PlaceNearCaretOrFallback()
    {
        if (_caretLocator.TryGetCaretRect(out var caretPx))
        {
            double anchorPxX = caretPx.X;
            double anchorPxY = caretPx.Y + caretPx.Height;

            PlaceByAnchorPx(anchorPxX, anchorPxY);
            return;
        }

        _view.SetCorrectionPosition(_overlaySettings.FixedLeft, _overlaySettings.FixedTop);
    }

    private void PlaceByAnchorPx(double anchorPxX, double anchorPxY)
    {
        if (_view is not System.Windows.Media.Visual v)
        {
            _view.SetCorrectionPosition(anchorPxX + _overlaySettings.OffsetX, anchorPxY + _overlaySettings.OffsetY);
            return;
        }

        var anchorDip = ScreenUtil.ScreenPxToDip(v, anchorPxX, anchorPxY);

        double leftDip = anchorDip.X + _overlaySettings.OffsetX;
        double topDip = anchorDip.Y + _overlaySettings.OffsetY;

        double wDip = 360;
        double hDip = 150;

        if (_view is Window win)
        {
            wDip = win.ActualWidth > 1 ? win.ActualWidth : Math.Max(240, win.Width);
            hDip = win.ActualHeight > 1 ? win.ActualHeight : Math.Max(100, win.Height);
        }

        if (_overlaySettings.ClampToWorkArea)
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

        _view.SetCorrectionPosition(leftDip, topDip);
    }
}