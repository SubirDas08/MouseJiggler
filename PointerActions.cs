namespace MouseJiggler;

internal enum PointerAction { None, ScrollDown, ScrollUp, RightClick }

internal sealed class PointerActions(bool scroll, bool rightClick)
{
    private bool rightClickNext;
    private bool scrollUp;

    public PointerAction Next => (scroll, rightClick) switch
    {
        (_, true) when !scroll || rightClickNext => PointerAction.RightClick,
        (true, _) => scrollUp ? PointerAction.ScrollUp : PointerAction.ScrollDown,
        _ => PointerAction.None
    };

    public void Advance()
    {
        if (Next is PointerAction.ScrollDown or PointerAction.ScrollUp)
            scrollUp = !scrollUp;
        rightClickNext = !rightClickNext;
    }
}
