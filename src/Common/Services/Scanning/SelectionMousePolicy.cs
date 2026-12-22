namespace ZwcadBatchPlot;

internal static class SelectionMousePolicy
{
    // nanoCAD needs both halves of a native click to finish GetSelection.
    internal static bool InterceptRightClick(bool picked)
    {
#if NANOCAD
        return !picked;
#else
        return true;
#endif
    }
}
