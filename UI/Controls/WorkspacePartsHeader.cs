namespace DSTVER.UI.Controls
{
    /// <summary>
    /// Compact, width-aware Workspace Parts heading. The view controls remain on
    /// the title row when they fit and move together below it at narrow widths or
    /// large font/DPI combinations.
    /// </summary>
    public sealed class WorkspacePartsHeader : Panel
    {
        private readonly FlowLayoutPanel controlsFlow;

        public WorkspacePartsHeader()
        {
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Dock = DockStyle.Fill;
            Margin = Padding.Empty;
            Padding = new Padding(8, 8, 8, 4);
            TabStop = false;

            TitleLabel = new Label
            {
                AutoSize = false,
                Margin = Padding.Empty,
                Text = "Workspace Parts",
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false
            };

            GroupByButton = CreateIconButton("Group Workspace Parts");
            GroupByButton.AccessibleRole = AccessibleRole.ButtonMenu;
            SortByButton = CreateIconButton("Sort Workspace Parts");
            SortByButton.AccessibleRole = AccessibleRole.ButtonMenu;
            SortDirectionButton = CreateIconButton("Sort direction: Descending");
            ClearGroupingButton = CreateIconButton("Clear Workspace Parts grouping");
            ClearGroupingButton.Type = AntdUI.TTypeMini.Error;
            ClearGroupingButton.Visible = false;

            controlsFlow = new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.LeftToRight,
                Margin = Padding.Empty,
                Padding = Padding.Empty,
                WrapContents = false
            };
            controlsFlow.Controls.Add(GroupByButton);
            controlsFlow.Controls.Add(SortByButton);
            controlsFlow.Controls.Add(SortDirectionButton);
            controlsFlow.Controls.Add(ClearGroupingButton);

            Controls.Add(TitleLabel);
            Controls.Add(controlsFlow);
        }

        public Label TitleLabel { get; }

        public AntdUI.Button GroupByButton { get; }

        public AntdUI.Button SortByButton { get; }

        public AntdUI.Button SortDirectionButton { get; }

        public AntdUI.Button ClearGroupingButton { get; }

        public void ApplyMetrics(bool compact, int dpi)
        {
            int safeDpi = Math.Max(96, dpi);
            int logicalSize = compact ? 26 : 30;
            int scaledSize = (int)Math.Ceiling(logicalSize * safeDpi / 96d);
            int gap = Scale(compact ? 2 : 3, safeDpi);
            foreach (AntdUI.Button button in ViewButtons)
            {
                button.Size = new Size(scaledSize, scaledSize);
                button.Margin = new Padding(gap, 0, 0, 0);
                button.Radius = Math.Max(3, Scale(compact ? 4 : 5, safeDpi));
                button.IconRatio = compact ? 0.66f : 0.7f;
            }

            Padding = new Padding(
                Scale(8, safeDpi),
                Scale(compact ? 6 : 8, safeDpi),
                Scale(8, safeDpi),
                Scale(4, safeDpi));
            PerformLayout();
            Parent?.PerformLayout();
        }

        public override Size GetPreferredSize(Size proposedSize)
        {
            if (TitleLabel is null || controlsFlow is null)
            {
                return base.GetPreferredSize(proposedSize);
            }

            Size naturalTitle = MeasureTitle(wrapWidth: null);
            int availableWidth = proposedSize.Width > 0
                ? proposedSize.Width
                : Math.Max(
                    Width,
                    Padding.Horizontal + naturalTitle.Width + controlsFlow.PreferredSize.Width);
            int contentWidth = Math.Max(0, availableWidth - Padding.Horizontal);
            Size controls = controlsFlow.GetPreferredSize(Size.Empty);
            bool stacked = naturalTitle.Width + controls.Width + Scale(8, DeviceDpi) > contentWidth;
            Size title = stacked
                ? MeasureTitle(Math.Max(1, contentWidth))
                : naturalTitle;
            int height = stacked
                ? title.Height + Scale(5, DeviceDpi) + controls.Height
                : Math.Max(title.Height, controls.Height);
            return new Size(availableWidth, Padding.Vertical + height);
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            if (TitleLabel is null || controlsFlow is null)
            {
                return;
            }

            Rectangle content = new(
                Padding.Left,
                Padding.Top,
                Math.Max(0, ClientSize.Width - Padding.Horizontal),
                Math.Max(0, ClientSize.Height - Padding.Vertical));
            Size naturalTitle = MeasureTitle(wrapWidth: null);
            Size controls = controlsFlow.GetPreferredSize(Size.Empty);
            int gap = Scale(8, DeviceDpi);
            bool stacked = naturalTitle.Width + controls.Width + gap > content.Width;
            Size title = stacked
                ? MeasureTitle(Math.Max(1, content.Width))
                : naturalTitle;

            if (stacked)
            {
                TitleLabel.Bounds = new Rectangle(
                    content.Left,
                    content.Top,
                    Math.Min(content.Width, title.Width),
                    title.Height);
                controlsFlow.Location = new Point(
                    Math.Max(content.Left, content.Right - controls.Width),
                    TitleLabel.Bottom + Scale(5, DeviceDpi));
            }
            else
            {
                int rowHeight = Math.Max(title.Height, controls.Height);
                TitleLabel.Bounds = new Rectangle(
                    content.Left,
                    content.Top + Math.Max(0, (rowHeight - title.Height) / 2),
                    title.Width,
                    title.Height);
                controlsFlow.Location = new Point(
                    Math.Max(content.Left, content.Right - controls.Width),
                    content.Top + Math.Max(0, (rowHeight - controls.Height) / 2));
            }
        }

        private Size MeasureTitle(int? wrapWidth)
        {
            Size constraint = wrapWidth.HasValue
                ? new Size(Math.Max(1, wrapWidth.Value), 0)
                : Size.Empty;
            return TitleLabel.GetPreferredSize(constraint);
        }

        private IEnumerable<AntdUI.Button> ViewButtons
        {
            get
            {
                yield return GroupByButton;
                yield return SortByButton;
                yield return SortDirectionButton;
                yield return ClearGroupingButton;
            }
        }

        private static AntdUI.Button CreateIconButton(string accessibleName) => new()
        {
            AccessibleName = accessibleName,
            AccessibleRole = AccessibleRole.PushButton,
            AutoEllipsis = false,
            BorderWidth = 1f,
            Margin = Padding.Empty,
            Radius = 5,
            TabStop = true,
            Text = string.Empty,
            TextCenterHasIcon = false,
            WaveSize = 0
        };

        private static int Scale(int logicalPixels, int dpi) =>
            (int)Math.Ceiling(logicalPixels * Math.Max(96, dpi) / 96d);
    }
}
