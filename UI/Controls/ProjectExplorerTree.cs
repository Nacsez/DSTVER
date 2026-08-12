namespace DSTVER.UI.Controls
{
    /// <summary>
    /// Keeps keyboard navigation and an action-oriented group selection inside
    /// Workspace Parts. The AntdUI tree has one native active item, which remains
    /// the viewport/inspector document. Ctrl/Shift selections are tracked separately
    /// so a batch selection can never make the display jump between parts.
    /// </summary>
    public sealed class ProjectExplorerTree : AntdUI.Tree
    {
        private readonly HashSet<AntdUI.TreeItem> actionSelection = [];
        private readonly Dictionary<AntdUI.TreeItem, Color?> originalBackgrounds = [];
        private AntdUI.TreeItem? selectionAnchor;
        private AntdUI.TreeItem? pointerDownItem;
        private AntdUI.TreeItem? pointerMoveItem;
        private AntdUI.TreeItem? lastCtrlDragItem;
        private bool ctrlDragActive;
        private bool transientDisplaySelectionSuppression;
        private bool protectedPointerGestureActive;
        private MouseButtons protectedPointerButton;
        private AntdUI.TreeItem? protectedPointerDisplayItem;
        private Color groupSelectionBackColor = Color.FromArgb(48, 128, 176);

        public ProjectExplorerTree()
        {
            // DSTVER owns group selection so the single native SelectItem can remain
            // the authoritative viewport/inspector item.
            Multiple = false;
            NodeMouseDown += (_, e) => pointerDownItem = e.Item;
            NodeMouseMove += (_, e) => pointerMoveItem = e.Item;
        }

        internal event EventHandler? ActionSelectionChanged;

        internal event EventHandler<ProjectExplorerDisplayItemEventArgs>? DisplayItemRequested;

        internal event EventHandler? KeyboardContextMenuRequested;

        /// <summary>
        /// True while a modifier/right-click lets AntdUI perform native hit testing
        /// through mouse-up, or while DSTVER restores the protected display item.
        /// MainForm ignores those transient native selections so it never loads the
        /// wrong document or collapses the independent action group.
        /// </summary>
        internal bool SuppressDisplaySelectionChange =>
            transientDisplaySelectionSuppression || protectedPointerGestureActive;

        internal Color GroupSelectionBackColor
        {
            get => groupSelectionBackColor;
            set
            {
                if (groupSelectionBackColor == value)
                {
                    return;
                }

                groupSelectionBackColor = value;
                RefreshActionSelectionBackgrounds();
            }
        }

        internal IReadOnlyList<AntdUI.TreeItem> ActionSelection => Items
            .Cast<AntdUI.TreeItem>()
            .Where(item => actionSelection.Contains(item))
            .ToArray();

        internal bool IsDisplaySelectionOnly =>
            SelectItem is AntdUI.TreeItem displayed &&
            (actionSelection.Count == 0 ||
             (actionSelection.Count == 1 && actionSelection.Contains(displayed)));

        internal bool ContainsActionItem(AntdUI.TreeItem item) =>
            actionSelection.Contains(item);

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            pointerDownItem = null;
            Keys modifiers = ModifierKeys & (Keys.Control | Keys.Shift);
            bool modifierSelection = e.Button == MouseButtons.Left && modifiers != Keys.None;
            bool contextSelection = e.Button == MouseButtons.Right;

            // AntdUI completes its native selection on mouse-up. Keep the display
            // document protected for the entire modifier/right-click gesture, not
            // just while OnMouseDown runs; otherwise SelectChanged collapses the
            // action group just before the user can invoke a ribbon/context action.
            CompleteProtectedPointerGesture(restoreDisplay: true);
            AntdUI.TreeItem? displayedBefore = SelectItem;

            if (modifierSelection || contextSelection)
            {
                protectedPointerGestureActive = true;
                protectedPointerButton = e.Button;
                protectedPointerDisplayItem = displayedBefore;
            }

            bool previousTransientSuppression = transientDisplaySelectionSuppression;
            transientDisplaySelectionSuppression = modifierSelection || contextSelection;
            try
            {
                base.OnMouseDown(e);
            }
            finally
            {
                transientDisplaySelectionSuppression = previousTransientSuppression;
            }

            AntdUI.TreeItem? hit = pointerDownItem;
            if (hit is null || !hit.Visible || !hit.Enabled)
            {
                ctrlDragActive = false;
                return;
            }

            if (contextSelection)
            {
                RestoreDisplayedItem(displayedBefore);
                SetContextTarget(hit);
                return;
            }

            if (modifierSelection)
            {
                RestoreDisplayedItem(displayedBefore);
                ApplyModifierSelection(hit, modifiers, fromDrag: false);
                ctrlDragActive = modifiers == Keys.Control;
                lastCtrlDragItem = hit;
                return;
            }

            if (e.Button == MouseButtons.Left)
            {
                SynchronizeSingleSelectionFromDisplayChange();
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            pointerMoveItem = null;
            base.OnMouseMove(e);
            if (!ctrlDragActive ||
                e.Button != MouseButtons.Left ||
                (ModifierKeys & Keys.Control) == Keys.None ||
                pointerMoveItem is not AntdUI.TreeItem hit ||
                ReferenceEquals(hit, lastCtrlDragItem) ||
                !hit.Visible ||
                !hit.Enabled)
            {
                return;
            }

            lastCtrlDragItem = hit;
            ApplyModifierSelection(hit, Keys.Control, fromDrag: true);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            bool completesProtectedGesture =
                protectedPointerGestureActive && e.Button == protectedPointerButton;
            try
            {
                base.OnMouseUp(e);
            }
            finally
            {
                if (completesProtectedGesture)
                {
                    CompleteProtectedPointerGesture(restoreDisplay: true);
                }
                ctrlDragActive = false;
                lastCtrlDragItem = null;
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (IsKeyboardContextMenuGesture(keyData))
            {
                KeyboardContextMenuRequested?.Invoke(this, EventArgs.Empty);
                return true;
            }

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

        internal static bool IsKeyboardContextMenuGesture(Keys keyData)
        {
            Keys modifiers = keyData & Keys.Modifiers;
            Keys keyCode = keyData & Keys.KeyCode;
            return (keyCode == Keys.Apps && modifiers == Keys.None) ||
                   (keyCode == Keys.F10 && modifiers == Keys.Shift);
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

        /// <summary>
        /// Synchronizes normal mouse/keyboard/programmatic selection with the batch
        /// action set. Callers should not invoke this while
        /// <see cref="SuppressDisplaySelectionChange"/> is true.
        /// </summary>
        internal void SynchronizeSingleSelectionFromDisplayChange()
        {
            if (SuppressDisplaySelectionChange)
            {
                return;
            }

            if (SelectItem is AntdUI.TreeItem selected && selected.Visible && selected.Enabled)
            {
                selectionAnchor = selected;
                ReplaceActionSelection([selected]);
            }
            else
            {
                selectionAnchor = null;
                ReplaceActionSelection([]);
            }
        }

        internal void ApplyModifierSelection(
            AntdUI.TreeItem hit,
            Keys modifiers,
            bool fromDrag)
        {
            ArgumentNullException.ThrowIfNull(hit);
            Keys selectionModifiers = modifiers & (Keys.Control | Keys.Shift);
            bool control = (selectionModifiers & Keys.Control) != 0;
            bool shift = (selectionModifiers & Keys.Shift) != 0;

            if (shift)
            {
                AntdUI.TreeItem anchor = selectionAnchor ?? SelectItem ?? hit;
                IReadOnlyList<AntdUI.TreeItem> range = GetContiguousRange(anchor, hit);
                if (control)
                {
                    AddActionSelection(range);
                }
                else
                {
                    ReplaceActionSelection(range);
                }
                return;
            }

            if (!control)
            {
                selectionAnchor = hit;
                ReplaceActionSelection([hit]);
                return;
            }

            if (fromDrag)
            {
                AddActionSelection([hit]);
                return;
            }

            if (actionSelection.Contains(hit))
            {
                RemoveActionSelection([hit]);
            }
            else
            {
                AddActionSelection([hit]);
            }
        }

        /// <summary>
        /// A right-click inside the current action group keeps that group. A click
        /// outside it predictably collapses to the clicked row and activates that
        /// single document for display.
        /// </summary>
        internal bool SetContextTarget(AntdUI.TreeItem item)
        {
            ArgumentNullException.ThrowIfNull(item);
            if (actionSelection.Contains(item))
            {
                return false;
            }

            selectionAnchor = item;
            ReplaceActionSelection([item]);
            if (protectedPointerGestureActive &&
                protectedPointerButton == MouseButtons.Right)
            {
                // The context handler runs inside AntdUI's OnMouseUp. An outside
                // right-click intentionally changes the displayed document, so make
                // that item the one restored when the protected gesture completes.
                protectedPointerDisplayItem = item;
            }
            RestoreDisplayedItem(item);
            DisplayItemRequested?.Invoke(
                this,
                new ProjectExplorerDisplayItemEventArgs(item));
            return true;
        }

        internal void ResetActionSelectionToDisplayedItem()
        {
            PruneActionSelection();
            SynchronizeSingleSelectionFromDisplayChange();
        }

        internal void PruneActionSelection()
        {
            HashSet<AntdUI.TreeItem> currentItems = Items
                .Cast<AntdUI.TreeItem>()
                .ToHashSet();
            AntdUI.TreeItem[] removed = actionSelection
                .Where(item => !currentItems.Contains(item))
                .ToArray();
            if (removed.Length == 0)
            {
                return;
            }

            foreach (AntdUI.TreeItem item in removed)
            {
                RestoreOriginalBackground(item);
                actionSelection.Remove(item);
            }

            if (selectionAnchor is not null && !currentItems.Contains(selectionAnchor))
            {
                selectionAnchor = SelectItem;
            }
            ActionSelectionChanged?.Invoke(this, EventArgs.Empty);
            Invalidate();
        }

        internal void ClearItemsAndInvalidate()
        {
            ClearActionSelectionCore();
            selectionAnchor = null;
            USelect();
            Items.Clear();

            // AntdUI 2.4.3 skips its collection-change invalidation after the
            // final item is removed because its layout path requires a nonempty
            // collection. Request a normal asynchronous repaint explicitly.
            Invalidate();
        }

        private IReadOnlyList<AntdUI.TreeItem> GetContiguousRange(
            AntdUI.TreeItem first,
            AntdUI.TreeItem last)
        {
            AntdUI.TreeItem[] selectable = Items
                .Cast<AntdUI.TreeItem>()
                .Where(item => item.Visible && item.Enabled)
                .ToArray();
            int firstIndex = Array.IndexOf(selectable, first);
            int lastIndex = Array.IndexOf(selectable, last);
            if (firstIndex < 0 || lastIndex < 0)
            {
                return [last];
            }

            int start = Math.Min(firstIndex, lastIndex);
            int count = Math.Abs(firstIndex - lastIndex) + 1;
            return selectable.Skip(start).Take(count).ToArray();
        }

        private void RestoreDisplayedItem(AntdUI.TreeItem? displayedItem)
        {
            if (ReferenceEquals(SelectItem, displayedItem))
            {
                return;
            }

            bool previousTransientSuppression = transientDisplaySelectionSuppression;
            transientDisplaySelectionSuppression = true;
            try
            {
                if (displayedItem is null)
                {
                    USelect();
                }
                else
                {
                    Select(displayedItem);
                }
            }
            finally
            {
                transientDisplaySelectionSuppression = previousTransientSuppression;
            }
        }

        private void CompleteProtectedPointerGesture(bool restoreDisplay)
        {
            if (!protectedPointerGestureActive)
            {
                return;
            }

            AntdUI.TreeItem? displayItem = protectedPointerDisplayItem;
            if (restoreDisplay)
            {
                if (!ReferenceEquals(SelectItem, displayItem))
                {
                    System.Diagnostics.Debug.WriteLine(
                        "[DSTV-PART-SELECTION-NATIVE-RESTORE] " +
                        $"Button={protectedPointerButton}; " +
                        $"Native={SelectItem?.Text ?? "none"}; " +
                        $"Display={displayItem?.Text ?? "none"}; " +
                        $"ActionCount={actionSelection.Count}");
                }
                RestoreDisplayedItem(displayItem);
            }

            protectedPointerGestureActive = false;
            protectedPointerButton = MouseButtons.None;
            protectedPointerDisplayItem = null;
        }

        private void ReplaceActionSelection(IEnumerable<AntdUI.TreeItem> items)
        {
            AntdUI.TreeItem[] replacement = items
                .Where(item => item.Visible && item.Enabled)
                .Distinct()
                .ToArray();
            if (actionSelection.SetEquals(replacement))
            {
                RefreshActionSelectionBackgrounds();
                return;
            }

            ClearActionSelectionCore();
            AddActionSelectionCore(replacement);
            OnActionSelectionChanged();
        }

        private void AddActionSelection(IEnumerable<AntdUI.TreeItem> items)
        {
            bool changed = AddActionSelectionCore(items);
            if (changed)
            {
                OnActionSelectionChanged();
            }
        }

        private bool AddActionSelectionCore(IEnumerable<AntdUI.TreeItem> items)
        {
            bool changed = false;
            foreach (AntdUI.TreeItem item in items.Where(item => item.Visible && item.Enabled))
            {
                if (!actionSelection.Add(item))
                {
                    continue;
                }

                originalBackgrounds.TryAdd(item, item.Back);
                changed = true;
            }
            return changed;
        }

        private void RemoveActionSelection(IEnumerable<AntdUI.TreeItem> items)
        {
            bool changed = false;
            foreach (AntdUI.TreeItem item in items)
            {
                if (!actionSelection.Remove(item))
                {
                    continue;
                }

                RestoreOriginalBackground(item);
                changed = true;
            }
            if (changed)
            {
                OnActionSelectionChanged();
            }
        }

        private void ClearActionSelectionCore()
        {
            foreach (AntdUI.TreeItem item in actionSelection.ToArray())
            {
                RestoreOriginalBackground(item);
            }
            actionSelection.Clear();
        }

        private void OnActionSelectionChanged()
        {
            RefreshActionSelectionBackgrounds();
            ActionSelectionChanged?.Invoke(this, EventArgs.Empty);
            Invalidate();
        }

        private void RefreshActionSelectionBackgrounds()
        {
            foreach (AntdUI.TreeItem item in actionSelection)
            {
                item.Back = ReferenceEquals(item, SelectItem)
                    ? originalBackgrounds.GetValueOrDefault(item)
                    : groupSelectionBackColor;
            }
            Invalidate();
        }

        private void RestoreOriginalBackground(AntdUI.TreeItem item)
        {
            if (originalBackgrounds.Remove(item, out Color? background))
            {
                item.Back = background;
            }
        }
    }

    internal sealed class ProjectExplorerDisplayItemEventArgs(
        AntdUI.TreeItem item) : EventArgs
    {
        internal AntdUI.TreeItem Item { get; } =
            item ?? throw new ArgumentNullException(nameof(item));
    }
}
