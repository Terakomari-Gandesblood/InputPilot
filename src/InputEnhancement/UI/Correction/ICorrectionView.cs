using InputEnhancement.Core.Correction;

namespace InputEnhancement.UI.Correction;

public interface ICorrectionView
{
    void ShowPending(string originalText);

    void ShowCorrection(CorrectionResult result, int selectedEditIndex = -1);

    void SetCorrectionVisible(bool visible);

    void SetCorrectionPosition(double left, double top);
}