using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace DSTVER.Infrastructure.Settings
{
    public static class UiStyler
    {
        private static readonly ConditionalWeakTable<Control, RoundedOutlineState> RoundedOutlineStates = new();
        private static readonly ConditionalWeakTable<TabControl, TabThemeState> TabThemes = new();

        public static bool IsCompact(AppSettings settings)
        {
            return string.Equals(settings.UiDensity, "Compact", StringComparison.OrdinalIgnoreCase);
        }

        public static void ApplyTheme(Control root, ThemePalette palette, bool compact)
        {
            switch (root)
            {
                case StatusStrip status:
                    ApplyStatusStripTheme(status, palette);
                    break;
                case ToolStrip toolStrip:
                    ApplyToolStripTheme(toolStrip, palette, compact);
                    break;
                case DataGridView grid:
                    ApplyDataGridTheme(grid, palette, compact);
                    break;
                case ListView listView:
                    ApplyListViewTheme(listView, palette, compact);
                    break;
                case PropertyGrid propertyGrid:
                    ApplyPropertyGridTheme(propertyGrid, palette);
                    break;
                case TreeView tree:
                    ApplyTreeViewTheme(tree, palette);
                    break;
                case ListBox list:
                    ApplyListBoxTheme(list, palette);
                    break;
                case ComboBox combo:
                    ApplyComboBoxTheme(combo, palette);
                    break;
                case NumericUpDown numeric:
                    ApplyNumericTheme(numeric, palette);
                    break;
                case TextBox box:
                    ApplyTextBoxTheme(box, palette);
                    break;
                case Button button:
                    ApplySecondaryButtonStyle(button, palette, compact);
                    break;
                case Label label:
                    ApplyLabelTheme(label, palette);
                    break;
                case TabControl tabs:
                    ApplyTabControlTheme(tabs, palette, compact);
                    break;
                case TabPage tabPage:
                    ApplyTabPageTheme(tabPage, palette);
                    break;
                case SplitContainer split:
                    ApplySplitContainerTheme(split, palette);
                    break;
                case FlowLayoutPanel flow:
                    flow.BackColor = palette.Surface;
                    flow.ForeColor = palette.TextPrimary;
                    break;
                case TableLayoutPanel table:
                    table.BackColor = palette.Surface;
                    table.ForeColor = palette.TextPrimary;
                    break;
                case GroupBox group:
                    group.BackColor = palette.Surface;
                    group.ForeColor = palette.TextPrimary;
                    break;
                case Panel panel:
                    panel.BackColor = palette.Surface;
                    panel.ForeColor = palette.TextPrimary;
                    break;
                case Form form:
                    form.BackColor = palette.Surface;
                    form.ForeColor = palette.TextPrimary;
                    break;
                default:
                    root.BackColor = palette.Surface;
                    root.ForeColor = palette.TextPrimary;
                    break;
            }

            foreach (Control child in root.Controls)
            {
                ApplyTheme(child, palette, compact);
            }
        }

        public static void ApplyToolStripTheme(ToolStrip strip, ThemePalette palette, bool compact)
        {
            int spacing = GetSpacing(palette, compact);
            strip.BackColor = palette.Chrome;
            strip.ForeColor = palette.TextPrimary;
            strip.GripStyle = ToolStripGripStyle.Hidden;
            strip.Padding = new Padding(spacing, compact ? 4 : 6, spacing, compact ? 4 : 6);
            strip.RenderMode = ToolStripRenderMode.Professional;
            strip.Renderer = new ToolStripProfessionalRenderer(new PaletteColorTable(palette));

            foreach (ToolStripItem item in strip.Items)
            {
                ApplyToolStripItemTheme(item, palette, compact, spacing);
            }
        }

        public static void ApplyCommandBarTheme(ToolStrip strip, ThemePalette palette, bool compact)
        {
            int spacing = GetSpacing(palette, compact);
            strip.BackColor = palette.Chrome;
            strip.ForeColor = palette.TextPrimary;
            strip.GripStyle = ToolStripGripStyle.Hidden;
            strip.Padding = new Padding(
                spacing + 5,
                compact ? Math.Max(4, spacing - 2) : Math.Max(6, spacing - 1),
                spacing + 5,
                compact ? Math.Max(4, spacing - 2) : Math.Max(6, spacing - 1));
            strip.RenderMode = ToolStripRenderMode.Professional;
            strip.Renderer = new CommandBarRenderer(palette, compact);

            foreach (ToolStripItem item in strip.Items)
            {
                ApplyCommandBarItemTheme(item, palette, compact, spacing);
            }
        }

        public static void ApplyDataGridTheme(DataGridView grid, ThemePalette palette, bool compact)
        {
            Color rowBackground = palette.SurfaceAlt;
            Color alternateRowBackground = BlendColors(palette.SurfaceAlt, palette.Chrome, palette.Mode == ThemeMode.Dark ? 0.3d : 0.18d);
            Color selectionBackground = BlendColors(palette.Accent, palette.Surface, palette.Mode == ThemeMode.Dark ? 0.36d : 0.14d);
            Color headerBackground = palette.Chrome;

            grid.BackgroundColor = palette.Surface;
            grid.BorderStyle = BorderStyle.None;
            grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
            grid.RowHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
            grid.GridColor = palette.SoftBorder;
            grid.EnableHeadersVisualStyles = false;
            grid.RowHeadersVisible = false;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;

            grid.DefaultCellStyle.BackColor = rowBackground;
            grid.DefaultCellStyle.ForeColor = palette.TextPrimary;
            grid.DefaultCellStyle.SelectionBackColor = selectionBackground;
            grid.DefaultCellStyle.SelectionForeColor = GetReadableTextColor(selectionBackground);
            grid.DefaultCellStyle.Padding = new Padding(8, 2, 8, 2);

            grid.AlternatingRowsDefaultCellStyle.BackColor = alternateRowBackground;
            grid.AlternatingRowsDefaultCellStyle.ForeColor = palette.TextPrimary;
            grid.AlternatingRowsDefaultCellStyle.SelectionBackColor = selectionBackground;
            grid.AlternatingRowsDefaultCellStyle.SelectionForeColor = GetReadableTextColor(selectionBackground);

            grid.ColumnHeadersDefaultCellStyle.BackColor = headerBackground;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = palette.TextPrimary;
            grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = headerBackground;
            grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = palette.TextPrimary;
            grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(8, 4, 8, 4);

            grid.RowHeadersDefaultCellStyle.BackColor = headerBackground;
            grid.RowHeadersDefaultCellStyle.ForeColor = palette.TextMuted;
            int measuredTextHeight = TextRenderer.MeasureText(
                "Ag",
                grid.Font,
                Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;
            grid.RowTemplate.Height = UiLayoutMetrics.CalculateTextControlHeight(
                measuredTextHeight,
                compact ? 3 : 5,
                compact ? palette.CompactRowHeight + 2 : palette.RowHeight + 4);
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            grid.ColumnHeadersHeight = UiLayoutMetrics.CalculateTextControlHeight(
                measuredTextHeight,
                compact ? 5 : 7,
                compact ? palette.CompactRowHeight + 6 : palette.RowHeight + 8);
        }

        public static void ApplyCardStyle(Control control, ThemePalette palette, bool compact)
        {
            control.BackColor = palette.Card;
            control.ForeColor = palette.TextPrimary;
            ApplyRoundedOutline(control, compact ? 12 : 16, palette.SoftBorder);
        }

        public static void ApplySectionChrome(Control control, ThemePalette palette, bool compact)
        {
            control.BackColor = palette.Chrome;
            control.ForeColor = palette.TextPrimary;
            ApplyRoundedOutline(control, compact ? 12 : 16, palette.SoftBorder);
        }

        public static void ApplySecondaryButtonStyle(Button button, ThemePalette palette, bool compact)
        {
            Color fill = palette.Card;
            Color border = palette.SoftBorder;
            Color hover = BlendColors(fill, palette.Accent, palette.Mode == ThemeMode.Dark ? 0.16d : 0.1d);
            Color pressed = BlendColors(fill, palette.Accent, palette.Mode == ThemeMode.Dark ? 0.24d : 0.16d);

            button.FlatStyle = FlatStyle.Flat;
            button.UseVisualStyleBackColor = false;
            button.BackColor = fill;
            button.ForeColor = button.Enabled ? palette.TextPrimary : BlendColors(palette.TextMuted, palette.Surface, 0.35d);
            button.FlatAppearance.BorderSize = 0;
            button.FlatAppearance.BorderColor = border;
            button.FlatAppearance.MouseOverBackColor = hover;
            button.FlatAppearance.MouseDownBackColor = pressed;
            button.Padding = new Padding(compact ? 10 : 14, compact ? 5 : 7, compact ? 10 : 14, compact ? 5 : 7);
            button.Height = Math.Max(button.Height, compact ? palette.CompactRowHeight + 10 : palette.RowHeight + 12);
            ApplyRoundedOutline(button, compact ? 12 : 16, border);
        }

        public static void ApplyPrimaryButtonStyle(Button button, ThemePalette palette, bool compact)
        {
            Color fill = palette.Accent;
            Color border = BlendColors(palette.Accent, palette.Border, 0.35d);
            Color hover = BlendColors(fill, Color.White, palette.Mode == ThemeMode.Dark ? 0.12d : 0.18d);
            Color pressed = BlendColors(fill, Color.Black, palette.Mode == ThemeMode.Dark ? 0.16d : 0.1d);

            button.FlatStyle = FlatStyle.Flat;
            button.UseVisualStyleBackColor = false;
            button.BackColor = fill;
            button.ForeColor = GetReadableTextColor(fill);
            button.FlatAppearance.BorderSize = 0;
            button.FlatAppearance.BorderColor = border;
            button.FlatAppearance.MouseOverBackColor = hover;
            button.FlatAppearance.MouseDownBackColor = pressed;
            button.Padding = new Padding(compact ? 10 : 14, compact ? 5 : 7, compact ? 10 : 14, compact ? 5 : 7);
            button.Height = Math.Max(button.Height, compact ? palette.CompactRowHeight + 10 : palette.RowHeight + 12);
            ApplyRoundedOutline(button, compact ? 12 : 16, border);
        }

        private static void ApplyListViewTheme(ListView listView, ThemePalette palette, bool compact)
        {
            listView.BackColor = palette.Card;
            listView.ForeColor = palette.TextPrimary;
            listView.BorderStyle = BorderStyle.None;
            listView.GridLines = false;
            listView.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            listView.HideSelection = false;
        }

        private static void ApplyPropertyGridTheme(PropertyGrid grid, ThemePalette palette)
        {
            Color selectionBackground = BlendColors(palette.Accent, palette.Surface, palette.Mode == ThemeMode.Dark ? 0.36d : 0.14d);

            grid.BackColor = palette.Chrome;
            grid.ViewBackColor = palette.Card;
            grid.ViewForeColor = palette.TextPrimary;
            grid.ViewBorderColor = palette.SoftBorder;
            grid.LineColor = palette.SoftBorder;
            grid.CategoryForeColor = palette.TextPrimary;
            grid.CategorySplitterColor = palette.SoftBorder;
            grid.HelpBackColor = palette.Card;
            grid.HelpForeColor = palette.TextMuted;
            grid.HelpBorderColor = palette.SoftBorder;
            grid.CommandsBackColor = palette.Chrome;
            grid.CommandsForeColor = palette.TextPrimary;
            grid.CommandsBorderColor = palette.SoftBorder;
            grid.SelectedItemWithFocusBackColor = selectionBackground;
            grid.SelectedItemWithFocusForeColor = GetReadableTextColor(selectionBackground);
        }

        private static void ApplyTreeViewTheme(TreeView tree, ThemePalette palette)
        {
            tree.BackColor = palette.Card;
            tree.ForeColor = palette.TextPrimary;
            tree.BorderStyle = BorderStyle.None;
            tree.HideSelection = false;
            tree.LineColor = palette.SoftBorder;
        }

        private static void ApplyListBoxTheme(ListBox list, ThemePalette palette)
        {
            list.BackColor = palette.Card;
            list.ForeColor = palette.TextPrimary;
            list.BorderStyle = BorderStyle.None;
        }

        private static void ApplyComboBoxTheme(ComboBox combo, ThemePalette palette)
        {
            combo.BackColor = palette.InputSurface;
            combo.ForeColor = palette.TextPrimary;
            combo.FlatStyle = FlatStyle.Flat;
        }

        private static void ApplyNumericTheme(NumericUpDown numeric, ThemePalette palette)
        {
            numeric.BackColor = palette.InputSurface;
            numeric.ForeColor = palette.TextPrimary;
            numeric.BorderStyle = BorderStyle.FixedSingle;
        }

        private static void ApplyTextBoxTheme(TextBox box, ThemePalette palette)
        {
            bool useCardSurface = box.Multiline && box.ReadOnly;
            box.BackColor = useCardSurface ? palette.Card : palette.InputSurface;
            box.ForeColor = palette.TextPrimary;
            box.BorderStyle = useCardSurface ? BorderStyle.None : BorderStyle.FixedSingle;
        }

        private static void ApplyLabelTheme(Label label, ThemePalette palette)
        {
            label.ForeColor = palette.TextPrimary;
            label.BackColor = Color.Transparent;
        }

        private static void ApplyTabControlTheme(TabControl tabs, ThemePalette palette, bool compact)
        {
            tabs.DrawMode = TabDrawMode.OwnerDrawFixed;
            tabs.Appearance = TabAppearance.Normal;
            tabs.SizeMode = TabSizeMode.Normal;
            tabs.Multiline = true;
            tabs.BackColor = palette.Chrome;
            tabs.ForeColor = palette.TextPrimary;
            tabs.Padding = new Point(compact ? 18 : 22, compact ? 6 : 8);
            int measuredTextHeight = TextRenderer.MeasureText(
                "Ag",
                tabs.Font,
                Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;
            tabs.ItemSize = new Size(
                Math.Max(1, tabs.ItemSize.Width),
                UiLayoutMetrics.CalculateTextControlHeight(
                    measuredTextHeight,
                    compact ? 4 : 6,
                    compact ? 26 : 30));
            tabs.DrawItem -= TabControl_DrawItem;
            tabs.DrawItem += TabControl_DrawItem;
            tabs.Resize -= TabControl_Resize;
            tabs.Resize += TabControl_Resize;

            TabThemeState state = TabThemes.GetOrCreateValue(tabs);
            state.Mode = palette.Mode;
            state.FillColor = palette.Chrome;
            state.SurfaceColor = palette.Surface;
            state.BorderColor = palette.SoftBorder;
            state.AccentColor = palette.Accent;
            state.TextPrimary = palette.TextPrimary;
            state.TextMuted = palette.TextMuted;
            state.Radius = compact ? 10 : 12;
        }

        private static void ApplyTabPageTheme(TabPage tabPage, ThemePalette palette)
        {
            tabPage.UseVisualStyleBackColor = false;
            tabPage.BackColor = palette.Surface;
            tabPage.ForeColor = palette.TextPrimary;
        }

        private static void ApplySplitContainerTheme(SplitContainer split, ThemePalette palette)
        {
            split.BackColor = palette.Separator;
            split.ForeColor = palette.TextPrimary;
            split.BorderStyle = BorderStyle.None;
            split.Panel1.BackColor = palette.Surface;
            split.Panel2.BackColor = palette.Surface;
            split.Panel1.ForeColor = palette.TextPrimary;
            split.Panel2.ForeColor = palette.TextPrimary;
        }

        private static void ApplyStatusStripTheme(StatusStrip status, ThemePalette palette)
        {
            status.BackColor = palette.Chrome;
            status.ForeColor = palette.TextMuted;
            status.SizingGrip = false;
            status.Padding = new Padding(10, 4, 10, 4);
            status.RenderMode = ToolStripRenderMode.Professional;
            status.Renderer = new StatusStripRenderer(palette);
        }

        private static void ApplyToolStripItemTheme(ToolStripItem item, ThemePalette palette, bool compact, int spacing)
        {
            item.ForeColor = palette.TextPrimary;

            if (item is ToolStripButton button)
            {
                int horizontalPadding = Math.Max(3, spacing / 2);
                int verticalPadding = compact ? 1 : 2;
                int margin = compact ? Math.Max(1, spacing / 3) : Math.Max(2, spacing / 2);

                button.Padding = new Padding(horizontalPadding, verticalPadding, horizontalPadding, verticalPadding);
                button.Margin = new Padding(1, margin, 1, margin);
                button.BackColor = palette.Card;
                button.TextAlign = ContentAlignment.MiddleCenter;
            }
            else if (item is ToolStripTextBox textBox)
            {
                textBox.BackColor = palette.InputSurface;
                textBox.ForeColor = palette.TextPrimary;
                textBox.BorderStyle = BorderStyle.FixedSingle;
            }
            else if (item is ToolStripSeparator separator && Equals(separator.Tag, "group-separator"))
            {
                separator.ForeColor = palette.Separator;
            }

            if (item is not ToolStripDropDownItem dropDown)
            {
                return;
            }

            dropDown.DropDown.BackColor = palette.Chrome;
            dropDown.DropDown.ForeColor = palette.TextPrimary;

            foreach (ToolStripItem child in dropDown.DropDownItems)
            {
                ApplyToolStripItemTheme(child, palette, compact, spacing);
            }
        }

        private static void ApplyCommandBarItemTheme(ToolStripItem item, ThemePalette palette, bool compact, int spacing)
        {
            item.ForeColor = palette.TextPrimary;

            if (item is ToolStripButton button)
            {
                int horizontalPadding = compact ? Math.Max(5, spacing - 1) : Math.Max(7, spacing + 1);
                int verticalPadding = compact ? Math.Max(4, spacing - 2) : Math.Max(5, spacing - 1);
                int margin = compact ? Math.Max(2, spacing / 2) : Math.Max(3, spacing / 2);

                button.Padding = new Padding(horizontalPadding, verticalPadding, horizontalPadding, verticalPadding);
                button.Margin = new Padding(2, margin, 2, margin);
                button.BackColor = Color.Transparent;
                button.TextAlign = ContentAlignment.MiddleCenter;
                button.ImageAlign = ContentAlignment.MiddleCenter;
                button.TextImageRelation = TextImageRelation.ImageAboveText;
            }
            else if (item is ToolStripSeparator separator && Equals(separator.Tag, "group-separator"))
            {
                separator.ForeColor = palette.Separator;
            }
        }

        private static void ApplyRoundedOutline(Control control, int radius, Color borderColor)
        {
            RoundedOutlineState state = RoundedOutlineStates.GetOrCreateValue(control);
            state.Radius = radius;
            state.BorderColor = borderColor;

            control.Paint -= RoundedOutline_Paint;
            control.Paint += RoundedOutline_Paint;
            control.Resize -= RoundedOutline_Resize;
            control.Resize += RoundedOutline_Resize;

            UpdateRoundedRegion(control, state);
            control.Invalidate();
        }

        private static void UpdateRoundedRegion(Control control, RoundedOutlineState state)
        {
            if (control.Width <= 1 || control.Height <= 1)
            {
                return;
            }

            Rectangle bounds = new Rectangle(0, 0, control.Width, control.Height);
            using GraphicsPath path = CreateRoundedRectanglePath(bounds, state.Radius);
            Region? previousRegion = control.Region;
            control.Region = new Region(path);
            previousRegion?.Dispose();
        }

        private static void RoundedOutline_Paint(object? sender, PaintEventArgs e)
        {
            if (sender is not Control control || !RoundedOutlineStates.TryGetValue(control, out RoundedOutlineState? state))
            {
                return;
            }

            Rectangle bounds = control.ClientRectangle;
            bounds.Inflate(-1, -1);
            if (bounds.Width <= 0 || bounds.Height <= 0)
            {
                return;
            }

            SmoothingMode originalMode = e.Graphics.SmoothingMode;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            using GraphicsPath path = CreateRoundedRectanglePath(bounds, state.Radius);
            using Pen pen = new Pen(state.BorderColor);
            e.Graphics.DrawPath(pen, path);

            e.Graphics.SmoothingMode = originalMode;
        }

        private static void RoundedOutline_Resize(object? sender, EventArgs e)
        {
            if (sender is Control control && RoundedOutlineStates.TryGetValue(control, out RoundedOutlineState? state))
            {
                UpdateRoundedRegion(control, state);
            }
        }

        private static void TabControl_DrawItem(object? sender, DrawItemEventArgs e)
        {
            if (sender is not TabControl tabs || !TabThemes.TryGetValue(tabs, out TabThemeState? state))
            {
                return;
            }

            Rectangle bounds = tabs.GetTabRect(e.Index);
            if (bounds.Width <= 0 || bounds.Height <= 0)
            {
                return;
            }

            bool selected = e.Index == tabs.SelectedIndex;
            Rectangle fillBounds = bounds;
            fillBounds.Inflate(-2, -1);

            Color fill = selected
                ? BlendColors(state.FillColor, state.BorderColor, state.Mode == ThemeMode.Dark ? 0.18d : 0.08d)
                : BlendColors(state.FillColor, state.SurfaceColor, state.Mode == ThemeMode.Dark ? 0.22d : 0.08d);
            Color border = selected
                ? BlendColors(state.BorderColor, state.AccentColor, 0.35d)
                : state.BorderColor;
            Color textColor = selected ? state.TextPrimary : state.TextMuted;

            SmoothingMode originalMode = e.Graphics.SmoothingMode;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            using (GraphicsPath path = CreateRoundedRectanglePath(fillBounds, state.Radius))
            using (SolidBrush brush = new SolidBrush(fill))
            using (Pen pen = new Pen(border))
            {
                e.Graphics.FillPath(brush, path);
                e.Graphics.DrawPath(pen, path);
            }

            TextRenderer.DrawText(
                e.Graphics,
                tabs.TabPages[e.Index].Text,
                tabs.Font,
                fillBounds,
                textColor,
                TextFormatFlags.HorizontalCenter |
                TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine |
                TextFormatFlags.NoPrefix);

            e.Graphics.SmoothingMode = originalMode;
        }

        private static void TabControl_Resize(object? sender, EventArgs e)
        {
            if (sender is Control control)
            {
                control.Invalidate();
            }
        }

        private static int GetSpacing(ThemePalette palette, bool compact)
        {
            int baseSpacing = Math.Max(4, palette.BaseSpacing);
            return compact ? Math.Max(4, baseSpacing - 2) : baseSpacing;
        }

        private static Color BlendColors(Color baseColor, Color mixColor, double mixAmount)
        {
            double amount = Math.Clamp(mixAmount, 0d, 1d);
            int alpha = (int)Math.Round((baseColor.A * (1d - amount)) + (mixColor.A * amount));
            int red = (int)Math.Round((baseColor.R * (1d - amount)) + (mixColor.R * amount));
            int green = (int)Math.Round((baseColor.G * (1d - amount)) + (mixColor.G * amount));
            int blue = (int)Math.Round((baseColor.B * (1d - amount)) + (mixColor.B * amount));
            return Color.FromArgb(alpha, red, green, blue);
        }

        private static Color GetReadableTextColor(Color background)
        {
            double luminance = (0.299 * background.R) + (0.587 * background.G) + (0.114 * background.B);
            return luminance >= 160d ? Color.Black : Color.White;
        }

        private static GraphicsPath CreateRoundedRectanglePath(Rectangle bounds, int radius)
        {
            int clampedRadius = Math.Max(2, Math.Min(radius, Math.Min(bounds.Width, bounds.Height) / 2));
            int diameter = clampedRadius * 2;
            var path = new GraphicsPath();
            path.StartFigure();
            path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180f, 90f);
            path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270f, 90f);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0f, 90f);
            path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90f, 90f);
            path.CloseFigure();
            return path;
        }

        private sealed class RoundedOutlineState
        {
            public int Radius { get; set; }
            public Color BorderColor { get; set; }
        }

        private sealed class TabThemeState
        {
            public ThemeMode Mode { get; set; }
            public Color FillColor { get; set; }
            public Color SurfaceColor { get; set; }
            public Color BorderColor { get; set; }
            public Color AccentColor { get; set; }
            public Color TextPrimary { get; set; }
            public Color TextMuted { get; set; }
            public int Radius { get; set; }
        }

        private sealed class CommandBarRenderer : ToolStripProfessionalRenderer
        {
            private readonly ThemePalette palette;
            private readonly bool compact;

            public CommandBarRenderer(ThemePalette palette, bool compact)
                : base(new PaletteColorTable(palette))
            {
                this.palette = palette;
                this.compact = compact;
            }

            protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
            {
                using var brush = new SolidBrush(palette.Chrome);
                e.Graphics.FillRectangle(brush, e.AffectedBounds);
            }

            protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
            {
                using var pen = new Pen(palette.Separator);
                int bottom = e.ToolStrip.Height - 1;
                e.Graphics.DrawLine(pen, 0, bottom, e.ToolStrip.Width, bottom);
            }

            protected override void OnRenderButtonBackground(ToolStripItemRenderEventArgs e)
            {
                if (e.Item is not ToolStripButton button)
                {
                    base.OnRenderButtonBackground(e);
                    return;
                }

                Rectangle bounds = new Rectangle(Point.Empty, button.Size);
                bounds.Inflate(-1, -1);
                if (bounds.Width <= 0 || bounds.Height <= 0)
                {
                    return;
                }

                Color fill = GetFillColor(button);
                Color border = GetBorderColor(button);
                int radius = compact ? 14 : 18;
                SmoothingMode originalMode = e.Graphics.SmoothingMode;
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

                using (GraphicsPath path = CreateRoundedRectanglePath(bounds, radius))
                using (SolidBrush brush = new SolidBrush(fill))
                using (Pen pen = new Pen(border))
                {
                    e.Graphics.FillPath(brush, path);
                    e.Graphics.DrawPath(pen, path);
                }

                e.Graphics.SmoothingMode = originalMode;
            }

            protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
            {
                if (!Equals(e.Item.Tag, "group-separator"))
                {
                    base.OnRenderSeparator(e);
                    return;
                }

                Rectangle bounds = new Rectangle(Point.Empty, e.Item.Size);
                using var pen = new Pen(palette.Separator);
                float x = bounds.Left + (bounds.Width / 2f);
                float top = bounds.Top + Math.Max(10f, bounds.Height * 0.18f);
                float bottom = bounds.Bottom - Math.Max(10f, bounds.Height * 0.18f);
                e.Graphics.DrawLine(pen, x, top, x, bottom);
            }

            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
            {
                e.TextColor = e.Item.Enabled
                    ? palette.TextPrimary
                    : BlendColors(palette.TextMuted, palette.Surface, 0.4d);
                base.OnRenderItemText(e);
            }

            private Color GetFillColor(ToolStripButton button)
            {
                if (!button.Enabled)
                {
                    return BlendColors(palette.Card, palette.Surface, 0.5d);
                }

                if (button.Checked)
                {
                    return BlendColors(palette.Card, palette.Accent, palette.Mode == ThemeMode.Dark ? 0.34d : 0.22d);
                }

                if (button.Selected)
                {
                    return BlendColors(palette.Card, palette.Accent, palette.Mode == ThemeMode.Dark ? 0.18d : 0.12d);
                }

                return BlendColors(palette.Card, palette.Chrome, palette.Mode == ThemeMode.Dark ? 0.08d : 0.04d);
            }

            private Color GetBorderColor(ToolStripButton button)
            {
                if (!button.Enabled)
                {
                    return BlendColors(palette.SoftBorder, palette.Surface, 0.45d);
                }

                if (button.Checked)
                {
                    return BlendColors(palette.Border, palette.Accent, 0.55d);
                }

                if (button.Selected)
                {
                    return BlendColors(palette.SoftBorder, palette.Accent, 0.35d);
                }

                return palette.SoftBorder;
            }
        }

        private sealed class StatusStripRenderer : ToolStripProfessionalRenderer
        {
            private readonly ThemePalette palette;

            public StatusStripRenderer(ThemePalette palette)
                : base(new PaletteColorTable(palette))
            {
                this.palette = palette;
            }

            protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
            {
                using var brush = new SolidBrush(palette.Chrome);
                e.Graphics.FillRectangle(brush, e.AffectedBounds);
            }

            protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
            {
                using var pen = new Pen(palette.Separator);
                e.Graphics.DrawLine(pen, 0, 0, e.ToolStrip.Width, 0);
            }
        }

        private sealed class PaletteColorTable : ProfessionalColorTable
        {
            private readonly ThemePalette palette;

            public PaletteColorTable(ThemePalette palette)
            {
                this.palette = palette;
                UseSystemColors = false;
            }

            public override Color ToolStripGradientBegin => palette.Chrome;
            public override Color ToolStripGradientMiddle => palette.Chrome;
            public override Color ToolStripGradientEnd => palette.Chrome;
            public override Color MenuBorder => palette.SoftBorder;
            public override Color MenuItemBorder => palette.SoftBorder;
            public override Color MenuItemSelected => BlendColors(palette.Accent, palette.Chrome, palette.Mode == ThemeMode.Dark ? 0.34d : 0.16d);
            public override Color MenuItemSelectedGradientBegin => MenuItemSelected;
            public override Color MenuItemSelectedGradientEnd => MenuItemSelected;
            public override Color MenuItemPressedGradientBegin => palette.Card;
            public override Color MenuItemPressedGradientMiddle => palette.Card;
            public override Color MenuItemPressedGradientEnd => palette.Card;
            public override Color ButtonSelectedHighlight => BlendColors(palette.Accent, palette.Chrome, palette.Mode == ThemeMode.Dark ? 0.34d : 0.16d);
            public override Color ButtonSelectedHighlightBorder => palette.SoftBorder;
            public override Color CheckBackground => palette.Card;
            public override Color CheckSelectedBackground => MenuItemSelected;
            public override Color CheckPressedBackground => MenuItemSelected;
            public override Color ImageMarginGradientBegin => palette.Chrome;
            public override Color ImageMarginGradientMiddle => palette.Chrome;
            public override Color ImageMarginGradientEnd => palette.Chrome;
            public override Color SeparatorDark => palette.Separator;
            public override Color SeparatorLight => palette.Separator;
        }
    }
}
