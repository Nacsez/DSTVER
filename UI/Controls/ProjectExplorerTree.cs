using System.ComponentModel;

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

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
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

        internal IReadOnlyList<AntdUI.TreeItem> ActionSelection => EnumeratePartItems(Items)
            .Where(item => actionSelection.Contains(item))
            .ToArray();

        /// <summary>
        /// Every loaded part row, independent of whether the current presentation is
        /// flat or nested below collapsed group headers.
        /// </summary>
        internal IReadOnlyList<AntdUI.TreeItem> PartItems =>
            EnumeratePartItems(Items).ToArray();

        internal IReadOnlyList<AntdUI.TreeItem> VisiblePartItems =>
            EnumerateVisiblePartItems(Items).ToArray();

        internal int PartCount => PartItems.Count;

        internal bool IsDisplaySelectionOnly =>
            SelectItem is AntdUI.TreeItem displayed &&
            (actionSelection.Count == 0 ||
             (actionSelection.Count == 1 && actionSelection.Contains(displayed)));

        internal bool ContainsActionItem(AntdUI.TreeItem item) =>
            actionSelection.Contains(item);

        internal bool ContainsPartItem(AntdUI.TreeItem item) =>
            PartItems.Contains(item);

        internal int IndexOfPartItem(AntdUI.TreeItem item) =>
            PartItems.ToList().IndexOf(item);

        internal void AddPartItem(AntdUI.TreeItem item)
        {
            ArgumentNullException.ThrowIfNull(item);
            if (IsGroupItem(item))
            {
                throw new ArgumentException("A group header cannot be added as a part row.", nameof(item));
            }

            Items.Add(item);
        }

        internal void SelectPartItem(
            AntdUI.TreeItem item,
            bool preserveGroupExpansion = true)
        {
            ArgumentNullException.ThrowIfNull(item);
            if (!ContainsPartItem(item) || IsGroupItem(item))
            {
                throw new ArgumentException("Only a loaded Workspace Parts row can be selected.", nameof(item));
            }

            Dictionary<string, bool>? expansion = preserveGroupExpansion
                ? CaptureGroupExpansion()
                : null;
            Select(item);
            if (expansion is not null)
            {
                RestoreGroupExpansion(expansion);
            }
        }

        internal void RemovePartItems(IEnumerable<AntdUI.TreeItem> items)
        {
            ArgumentNullException.ThrowIfNull(items);
            foreach (AntdUI.TreeItem item in items.Distinct().ToArray())
            {
                if (!ContainsPartItem(item))
                {
                    continue;
                }

                RemoveItemFromCollection(Items, item);
            }

            PruneActionSelection();
            Invalidate();
        }

        /// <summary>
        /// Rebuilds only the visual hierarchy. Existing part item instances remain
        /// authoritative so status icons, action targets, and display identity survive
        /// sorting and grouping without triggering document work.
        /// </summary>
        internal void RebuildPartView(
            IReadOnlyList<AntdUI.TreeItem> orderedParts,
            IReadOnlyList<ProjectExplorerPartGroup> groups,
            bool resetGroupExpansion)
        {
            ArgumentNullException.ThrowIfNull(orderedParts);
            ArgumentNullException.ThrowIfNull(groups);

            AntdUI.TreeItem[] currentParts = PartItems.ToArray();
            if (currentParts.Length != orderedParts.Count ||
                !currentParts.ToHashSet().SetEquals(orderedParts))
            {
                throw new ArgumentException(
                    "The rebuilt Workspace Parts view must contain every loaded part exactly once.",
                    nameof(orderedParts));
            }

            var expandedGroups = resetGroupExpansion
                ? new Dictionary<string, bool>(StringComparer.Ordinal)
                : CaptureGroupExpansion();

            AntdUI.TreeItem? displayedItem =
                SelectItem is AntdUI.TreeItem selected && currentParts.Contains(selected)
                    ? selected
                    : null;
            bool previousSuppression = transientDisplaySelectionSuppression;
            bool previousPauseLayout = PauseLayout;
            transientDisplaySelectionSuppression = true;
            PauseLayout = true;
            try
            {
                USelect();
                Items.Clear();
                var requestedExpansion = new Dictionary<string, bool>(StringComparer.Ordinal);
                if (groups.Count == 0)
                {
                    foreach (AntdUI.TreeItem item in orderedParts)
                    {
                        Items.Add(item);
                    }
                }
                else
                {
                    var presentedParts = new HashSet<AntdUI.TreeItem>();
                    foreach (ProjectExplorerPartGroup group in groups)
                    {
                        if (string.IsNullOrWhiteSpace(group.Key))
                        {
                            throw new ArgumentException("A Workspace Parts group key is required.", nameof(groups));
                        }

                        if (group.Items.Count == 0)
                        {
                            continue;
                        }

                        foreach (AntdUI.TreeItem item in group.Items)
                        {
                            if (!presentedParts.Add(item))
                            {
                                throw new ArgumentException(
                                    "A Workspace Parts row cannot appear in more than one group.",
                                    nameof(groups));
                            }
                        }

                        var groupItem = new AntdUI.TreeItem(group.Text)
                        {
                            Name = $"{group.Text}; collapsible group",
                            Tag = new ProjectExplorerGroupTag(group.Key),
                            Expand = expandedGroups.GetValueOrDefault(group.Key, false)
                        };
                        requestedExpansion[group.Key] = groupItem.Expand;
                        groupItem.SetSub(group.Items.ToArray());
                        Items.Add(groupItem);
                    }

                    if (!presentedParts.SetEquals(orderedParts))
                    {
                        throw new ArgumentException(
                            "Grouped Workspace Parts must contain every loaded part exactly once.",
                            nameof(groups));
                    }
                }

                if (displayedItem is not null)
                {
                    Select(displayedItem);
                }

                // Selecting a retained child makes AntdUI expand its ancestors. A view
                // rebuild must not override the user's collapsed-group state merely to
                // retain the independently displayed document.
                foreach (AntdUI.TreeItem groupItem in Items.Cast<AntdUI.TreeItem>().Where(IsGroupItem))
                {
                    string key = ((ProjectExplorerGroupTag)groupItem.Tag!).Key;
                    groupItem.Expand = requestedExpansion.GetValueOrDefault(key, false);
                }
            }
            finally
            {
                PauseLayout = previousPauseLayout;
                transientDisplaySelectionSuppression = previousSuppression;
            }

            PruneActionSelection();
            RefreshActionSelectionBackgrounds();
            Invalidate();
        }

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

            if (IsGroupItem(hit))
            {
                // AntdUI completes both selection and expansion on mouse-up. Protect
                // the displayed part while allowing the native group caret/header to
                // toggle its expansion state.
                protectedPointerGestureActive = true;
                protectedPointerButton = e.Button;
                protectedPointerDisplayItem = displayedBefore;
                RestoreDisplayedItem(displayedBefore);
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
            AntdUI.TreeItem? groupRow =
                e.Button == MouseButtons.Left &&
                pointerDownItem is AntdUI.TreeItem pressed &&
                IsGroupItem(pressed)
                    ? pressed
                    : null;
            AntdUI.TreeItem? released = HitTest(e.X, e.Y, out AntdUI.TreeCType hitType);
            bool toggleGroupRow = groupRow is not null &&
                                  ReferenceEquals(groupRow, released) &&
                                  hitType == AntdUI.TreeCType.Item &&
                                  e.Clicks <= 1;
            try
            {
                base.OnMouseUp(e);
            }
            finally
            {
                if (toggleGroupRow)
                {
                    groupRow!.Expand = !groupRow.Expand;
                }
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
            if (modifiers == Keys.None && keyCode is Keys.Up or Keys.Down)
            {
                if (TryMoveSelection(keyCode == Keys.Down ? 1 : -1))
                {
                    return true;
                }

                // With every group collapsed there is no visible part row to move
                // to. AntdUI's default navigation would select a group container,
                // which must never replace the independently displayed part.
                if (Items.Cast<AntdUI.TreeItem>().Any(IsGroupItem))
                {
                    return true;
                }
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
            AntdUI.TreeItem[] selectableItems = VisiblePartItems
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
                if (IsGroupItem(selected))
                {
                    return;
                }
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
            if (IsGroupItem(hit))
            {
                return;
            }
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
            if (IsGroupItem(item))
            {
                return false;
            }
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
            HashSet<AntdUI.TreeItem> currentItems = PartItems.ToHashSet();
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
            AntdUI.TreeItem[] selectable = VisiblePartItems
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

            Dictionary<string, bool> expansion = CaptureGroupExpansion();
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
            RestoreGroupExpansion(expansion);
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

        private static bool IsGroupItem(AntdUI.TreeItem item) =>
            item.Tag is ProjectExplorerGroupTag;

        private Dictionary<string, bool> CaptureGroupExpansion() => Items
            .Cast<AntdUI.TreeItem>()
            .Where(IsGroupItem)
            .Select(item => (Tag: (ProjectExplorerGroupTag)item.Tag!, item.Expand))
            .GroupBy(entry => entry.Tag.Key, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First().Expand, StringComparer.Ordinal);

        private void RestoreGroupExpansion(IReadOnlyDictionary<string, bool> expansion)
        {
            foreach (AntdUI.TreeItem groupItem in Items.Cast<AntdUI.TreeItem>().Where(IsGroupItem))
            {
                string key = ((ProjectExplorerGroupTag)groupItem.Tag!).Key;
                groupItem.Expand = expansion.GetValueOrDefault(key, false);
            }
            Invalidate();
        }

        private static IEnumerable<AntdUI.TreeItem> EnumeratePartItems(
            IEnumerable<AntdUI.TreeItem> items)
        {
            foreach (AntdUI.TreeItem item in items)
            {
                if (!IsGroupItem(item))
                {
                    yield return item;
                    continue;
                }

                foreach (AntdUI.TreeItem child in EnumeratePartItems(item.Sub))
                {
                    yield return child;
                }
            }
        }

        private static IEnumerable<AntdUI.TreeItem> EnumerateVisiblePartItems(
            IEnumerable<AntdUI.TreeItem> items)
        {
            foreach (AntdUI.TreeItem item in items)
            {
                if (!item.Visible)
                {
                    continue;
                }

                if (!IsGroupItem(item))
                {
                    yield return item;
                    continue;
                }

                if (!item.Expand)
                {
                    continue;
                }

                foreach (AntdUI.TreeItem child in EnumerateVisiblePartItems(item.Sub))
                {
                    yield return child;
                }
            }
        }

        private static bool RemoveItemFromCollection(
            AntdUI.TreeItemCollection collection,
            AntdUI.TreeItem target)
        {
            if (collection.Contains(target))
            {
                collection.Remove(target);
                return true;
            }

            foreach (AntdUI.TreeItem item in collection.Cast<AntdUI.TreeItem>().ToArray())
            {
                if (RemoveItemFromCollection(item.Sub, target))
                {
                    return true;
                }
            }

            return false;
        }
    }

    internal sealed record ProjectExplorerPartGroup(
        string Key,
        string Text,
        IReadOnlyList<AntdUI.TreeItem> Items);

    internal sealed record ProjectExplorerGroupTag(string Key);

    internal sealed class ProjectExplorerDisplayItemEventArgs(
        AntdUI.TreeItem item) : EventArgs
    {
        internal AntdUI.TreeItem Item { get; } =
            item ?? throw new ArgumentNullException(nameof(item));
    }
}
