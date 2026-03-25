public interface IKeyboardActivity
{
    bool HasAnyActivity();
    bool WasKeyPressed(int virtualKey);

    bool IsKeyDown(int virtualKey);
}