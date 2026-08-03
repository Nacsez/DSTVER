using System.Drawing.Drawing2D;
using System.Runtime.CompilerServices;

namespace DSTVER.Infrastructure.Settings
{
    /// <summary>
    /// Narrow adapter for the native WinForms surfaces that remain around the
    /// AntdUI workspace. Component controls own their detailed token mapping.
    /// </summary>
    public static class UiStyler
    {
        private static readonly ConditionalWeakTable<Control, RoundedOutlineState> RoundedOutlineStates = new();

        public static bool IsCompact(AppSettings settings) =>
            string.Equals(settings.UiDensity, "Compact", StringComparison.OrdinalIgnoreCase);

        public static void ApplyTheme(Control root, ThemePalette palette, bool compact)
        {
            switch (root)
            {
                case ToolStrip strip:
                    ApplyToolStripTheme(strip, palette, compact);
                    break;
                case Label label:
                    label.ForeColor = palette.TextPrimary;
                    label.BackColor = Color.Transparent;
                    break;
                case TextBoxBase textBox:
                    textBox.BackColor = textBox.Multiline && textBox.ReadOnly ? palette.Card : palette.InputSurface;
                    textBox.ForeColor = palette.TextPrimary;
                    textBox.BorderStyle = textBox.Multiline && textBox.ReadOnly ? BorderStyle.None : BorderStyle.FixedSingle;
                    break;
                case Form:
                case UserControl:
                case TableLayoutPanel:
                case FlowLayoutPanel:
                case GroupBox:
                case Panel:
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

        public static void ApplyCardStyle(Control control, ThemePalette palette, bool compact)
        {
            control.BackColor = palette.Card;
            control.ForeColor = palette.TextPrimary;
            ApplyRoundedOutline(control, compact ? 6 : 8, palette.SoftBorder);
        }

        public static void ApplySectionChrome(Control control, ThemePalette palette, bool compact)
        {
            control.BackColor = palette.Chrome;
            control.ForeColor = palette.TextPrimary;
            ApplyRoundedOutline(control, compact ? 6 : 8, palette.SoftBorder);
        }

        private static void ApplyToolStripItemTheme(ToolStripItem item, ThemePalette palette, bool compact, int spacing)
        {
            item.ForeColor = item.Enabled ? palette.TextPrimary : palette.DisabledText;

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
            else if (item is ToolStripSeparator separator)
            {
                separator.ForeColor = palette.Separator;
            }

            if (item is not ToolStripDropDownItem dropDown) return;
            dropDown.DropDown.BackColor = palette.Chrome;
            dropDown.DropDown.ForeColor = palette.TextPrimary;
            foreach (ToolStripItem child in dropDown.DropDownItems)
            {
                ApplyToolStripItemTheme(child, palette, compact, spacing);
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
            if (control.Width <= 1 || control.Height <= 1) return;
            Rectangle bounds = new(0, 0, control.Width, control.Height);
            using GraphicsPath path = CreateRoundedRectanglePath(bounds, state.Radius);
            Region? previousRegion = control.Region;
            control.Region = new Region(path);
            previousRegion?.Dispose();
        }

        private static void RoundedOutline_Paint(object? sender, PaintEventArgs e)
        {
            if (sender is not Control control || !RoundedOutlineStates.TryGetValue(control, out RoundedOutlineState? state)) return;

            Rectangle bounds = control.ClientRectangle;
            bounds.Inflate(-1, -1);
            if (bounds.Width <= 0 || bounds.Height <= 0) return;

            SmoothingMode originalMode = e.Graphics.SmoothingMode;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using GraphicsPath path = CreateRoundedRectanglePath(bounds, state.Radius);
            using Pen pen = new(state.BorderColor);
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

        private static int GetSpacing(ThemePalette palette, bool compact)
        {
            int baseSpacing = Math.Max(4, palette.BaseSpacing);
            return compact ? Math.Max(4, baseSpacing - 2) : baseSpacing;
        }

        private sealed class RoundedOutlineState
        {
            public int Radius { get; set; }
            public Color BorderColor { get; set; }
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
            public override Color MenuBorder => palette.Border;
            public override Color MenuItemBorder => palette.SoftBorder;
            public override Color MenuItemSelected => palette.Hover;
            public override Color MenuItemSelectedGradientBegin => palette.Hover;
            public override Color MenuItemSelectedGradientEnd => palette.Hover;
            public override Color MenuItemPressedGradientBegin => palette.Pressed;
            public override Color MenuItemPressedGradientMiddle => palette.Pressed;
            public override Color MenuItemPressedGradientEnd => palette.Pressed;
            public override Color ButtonSelectedHighlight => palette.Hover;
            public override Color ButtonSelectedHighlightBorder => palette.Focus;
            public override Color CheckBackground => palette.Selection;
            public override Color CheckSelectedBackground => palette.Selection;
            public override Color CheckPressedBackground => palette.Pressed;
            public override Color ImageMarginGradientBegin => palette.Chrome;
            public override Color ImageMarginGradientMiddle => palette.Chrome;
            public override Color ImageMarginGradientEnd => palette.Chrome;
            public override Color SeparatorDark => palette.Separator;
            public override Color SeparatorLight => palette.Separator;
        }
    }
}
