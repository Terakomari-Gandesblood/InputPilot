namespace InputEnhancement.UI.Completion;

public interface ICompletionView
{
    void SetCompletionText(string text);

    void SetCompletionVisible(bool visible);

    void SetCompletionPosition(double left, double top);
}