namespace DSTVER.UI.Controls
{
    /// <summary>
    /// Keeps unmodified Up/Down navigation inside Project Explorer even when
    /// the containing form previews command keys.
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

        internal bool TryMoveSelection(int direction)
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
                // Tree.Select also scrolls the newly selected row into view.
                Select(nextItem);
            }

            return true;
        }

        internal void ClearItemsAndInvalidate()
        {
            USelect();
            Items.Clear();

            // AntdUI 2.4.3 skips its collection-change invalidation after the
            // final item is removed because its layout path requires a nonempty
            // collection. Request a normal asynchronous repaint explicitly.
            Invalidate();
        }
    }
}
