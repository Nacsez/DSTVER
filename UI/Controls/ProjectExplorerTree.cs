namespace DSTVER.UI.Controls
{
    /// <summary>
    /// AntdUI's tree handles arrow keys after delegating command processing to
    /// its parent. Handling navigation here first keeps Project Explorer focus
    /// and selection deterministic when the containing form previews keys.
    /// </summary>
    public sealed class ProjectExplorerTree : AntdUI.Tree
    {
        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            base.OnMouseDown(e);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            Keys modifiers = keyData & Keys.Modifiers;
            Keys keyCode = keyData & Keys.KeyCode;
            if (modifiers == Keys.None &&
                keyCode is Keys.Up or Keys.Down &&
                TryMoveSelection(keyCode == Keys.Down ? 1 : -1))
            {
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        private bool TryMoveSelection(int direction)
        {
            AntdUI.TreeItem[] selectableItems = Items
                .Cast<AntdUI.TreeItem>()
                .Where(item => item.Visible && item.Enabled)
                .ToArray();
            if (selectableItems.Length == 0)
            {
                return false;
            }

            int selectedIndex = Array.IndexOf(selectableItems, SelectItem);
            int nextIndex = ProjectExplorerNavigation.GetAdjacentIndex(
                selectableItems.Length,
                selectedIndex,
                direction);
            if (nextIndex < 0)
            {
                return false;
            }

            AntdUI.TreeItem nextItem = selectableItems[nextIndex];
            if (!ReferenceEquals(SelectItem, nextItem))
            {
                // Tree.Select scrolls the newly selected row into view.
                Select(nextItem);
            }

            return true;
        }
    }
}
