namespace DSTVER.UI.Controls
{
    internal static class ProjectExplorerNavigation
    {
        internal static int GetAdjacentIndex(
            int itemCount,
            int selectedIndex,
            int direction)
        {
            if (itemCount <= 0 || direction == 0)
            {
                return -1;
            }

            int step = Math.Sign(direction);
            if (selectedIndex < 0 || selectedIndex >= itemCount)
            {
                return step > 0 ? 0 : itemCount - 1;
            }

            return Math.Clamp(selectedIndex + step, 0, itemCount - 1);
        }
    }
}
