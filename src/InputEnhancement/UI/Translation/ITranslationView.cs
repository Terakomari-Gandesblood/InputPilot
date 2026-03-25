using InputEnhancement.Core.Translation;

namespace InputEnhancement.UI.Translation;

public interface ITranslationView
{
    void ShowPending(string originalText);
    void ShowTranslation(TranslationResult result);
    void SetTranslationVisible(bool visible);
    void SetTranslationPosition(double left, double top);
}