using InputEnhancement.Core.Config;
using InputEnhancement.Core.Translation;
using InputEnhancement.Platform.Win32;

namespace InputEnhancement.UI.Translation;

public sealed class TranslationPresenter
{
    private readonly ITranslationView _view;
    private readonly CaretLocator _caretLocator = new();

    private bool _enabled = true;
    private FloatingPanelSettings _floatingPanelSettings = new();

    public TranslationPresenter(ITranslationView view)
    {
        _view = view ?? throw new ArgumentNullException(nameof(view));
    }

    public void SetEnabled(bool enabled)
    {
        _enabled = enabled;
        if (!enabled)
            Hide();
    }

    public void ApplyFloatingPanelSettings(FloatingPanelSettings s)
    {
        _floatingPanelSettings = s ?? throw new ArgumentNullException(nameof(s));
    }

    public void ShowPending(string originalText)
    {
        if (!_enabled) return;
        _view.ShowPending(originalText);
        _view.SetTranslationVisible(true);
        PlaceNearCaretOrFallback();
    }

    public void Show(TranslationResult result)
    {
        if (!_enabled || result == null) return;
        _view.ShowTranslation(result);
        _view.SetTranslationVisible(true);
        PlaceNearCaretOrFallback();
    }

    public void Hide()
    {
        _view.SetTranslationVisible(false);
    }

    private void PlaceNearCaretOrFallback()
    {
        if (_caretLocator.TryGetCaretRect(out var caretPx))
        {
            double anchorPxX = caretPx.X;
            double anchorPxY = caretPx.Y + caretPx.Height;

            if (_view is not System.Windows.Media.Visual v)
            {
                _view.SetTranslationPosition(
                    anchorPxX + _floatingPanelSettings.OffsetX,
                    anchorPxY + _floatingPanelSettings.OffsetY);
                return;
            }

            var anchorDip = ScreenUtil.ScreenPxToDip(v, anchorPxX, anchorPxY);

            double leftDip = anchorDip.X + _floatingPanelSettings.OffsetX;
            double topDip = anchorDip.Y + _floatingPanelSettings.OffsetY;

            _view.SetTranslationPosition(leftDip, topDip);
            return;
        }

        if (_floatingPanelSettings.FallbackToFixed)
        {
            _view.SetTranslationPosition(_floatingPanelSettings.FixedLeft, _floatingPanelSettings.FixedTop);
        }
    }
}