using System.Drawing.Drawing2D;
using System.Runtime.CompilerServices;

namespace DSTVER.Infrastructure.Settings
{
    public enum UiButtonEmphasis
    {
        Neutral,
        Primary,
        Danger
    }

    /// <summary>
    /// Narrow adapter for the native WinForms surfaces that remain around the
    /// AntdUI workspace. Component controls own their detailed token mapping.
    /// </summary>
    public static class UiStyler
    {
        public const double MinimumButtonTextContrast = 4.5d;
        public const double MinimumDisabledButtonTextContrast = 3d;

        private static readonly ConditionalWeakTable<Control, RoundedOutlineState> RoundedOutlineStates = new();
        private static readonly ConditionalWeakTable<AntdUI.Button, AntdButtonStatePalette> AntdButtonStatePalettes = new();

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

        /// <summary>
        /// Applies explicit AntdUI button colors for every interactive state. AntdUI's
        /// semantic defaults are global, so relying on a normal-state override alone can
        /// leave a custom-accent caption paired with an unrelated hover surface.
        /// </summary>
        public static void ApplyAntdButtonTheme(
            AntdUI.Button button,
            ThemePalette palette,
            UiButtonEmphasis emphasis = UiButtonEmphasis.Neutral)
        {
            ArgumentNullException.ThrowIfNull(button);
            ArgumentNullException.ThrowIfNull(palette);

            button.Type = emphasis switch
            {
                UiButtonEmphasis.Primary => AntdUI.TTypeMini.Primary,
                UiButtonEmphasis.Danger => AntdUI.TTypeMini.Error,
                _ => AntdUI.TTypeMini.Default
            };

            Color normalBackground;
            Color preferredForeground;
            Color hoverBackground;
            Color activeBackground;
            Color border;
            switch (emphasis)
            {
                case UiButtonEmphasis.Primary:
                    normalBackground = palette.Accent;
                    preferredForeground = ThemeManager.GetReadableTextColor(normalBackground);
                    hoverBackground = ThemeManager.CreateInteractiveBackground(
                        normalBackground,
                        preferredForeground,
                        0.10d);
                    activeBackground = ThemeManager.CreateInteractiveBackground(
                        normalBackground,
                        preferredForeground,
                        0.18d);
                    border = palette.Focus;
                    break;

                case UiButtonEmphasis.Danger:
                    normalBackground = palette.Danger;
                    preferredForeground = ThemeManager.GetReadableTextColor(normalBackground);
                    hoverBackground = ThemeManager.CreateInteractiveBackground(
                        normalBackground,
                        preferredForeground,
                        0.10d);
                    activeBackground = ThemeManager.CreateInteractiveBackground(
                        normalBackground,
                        preferredForeground,
                        0.18d);
                    border = palette.Danger;
                    break;

                default:
                    normalBackground = palette.Card;
                    preferredForeground = palette.TextPrimary;
                    hoverBackground = palette.Hover;
                    activeBackground = palette.Pressed;
                    border = palette.Border;
                    // AntdUI 2.4.3 paints an outlined Default button's BackHover and
                    // BackActive values as its border *and caption* colors. Keep the
                    // outlined path explicit so those values are never mistaken for
                    // pale fill colors after this method returns.
                    if (button.Type == AntdUI.TTypeMini.Default)
                    {
                        button.BorderWidth = Math.Max(1f, button.BorderWidth);
                    }
                    break;
            }

            ApplyAntdButtonStateColors(
                button,
                normalBackground,
                preferredForeground,
                hoverBackground,
                activeBackground,
                border,
                palette.DisabledText);
        }

        /// <summary>
        /// Applies a complete state palette while preserving a muted disabled caption
        /// whenever it remains legible. If any requested foreground is too close to its
        /// background, it is moved only as far as necessary toward black or white.
        /// </summary>
        public static void ApplyAntdButtonStateColors(
            AntdUI.Button button,
            Color normalBackground,
            Color preferredForeground,
            Color hoverBackground,
            Color activeBackground,
            Color borderColor,
            Color disabledForeground)
        {
            ArgumentNullException.ThrowIfNull(button);

            AntdButtonStatePalette state = AntdButtonStatePalettes.GetOrCreateValue(button);
            state.NormalBackground = normalBackground;
            state.PreferredForeground = preferredForeground;
            state.HoverBackground = hoverBackground;
            state.ActiveBackground = activeBackground;
            state.BorderColor = borderColor;
            state.DisabledForeground = disabledForeground;
            state.UsesDefaultOutlinePaint =
                button.Type == AntdUI.TTypeMini.Default && button.BorderWidth > 0f;
            button.EnabledChanged -= AntdButton_EnabledChanged;
            button.EnabledChanged += AntdButton_EnabledChanged;
            ApplyAntdButtonStateColors(button, state);
        }

        private static void ApplyAntdButtonStateColors(
            AntdUI.Button button,
            AntdButtonStatePalette state)
        {

            double normalMinimum = button.Enabled
                ? MinimumButtonTextContrast
                : MinimumDisabledButtonTextContrast;
            Color normalForeground = EnsureTextContrast(
                button.Enabled ? state.PreferredForeground : state.DisabledForeground,
                state.NormalBackground,
                normalMinimum);
            double interactionMinimum = button.Enabled
                ? MinimumButtonTextContrast
                : MinimumDisabledButtonTextContrast;
            Color hoverForeground;
            Color activeForeground;
            if (state.UsesDefaultOutlinePaint)
            {
                // In AntdUI's outlined Default path these two properties are rendered
                // directly as text/border colors over DefaultBack. ForeHover and
                // ForeActive are ignored by that upstream paint branch.
                hoverForeground = EnsureTextContrast(
                    state.HoverBackground,
                    state.NormalBackground,
                    interactionMinimum);
                activeForeground = EnsureTextContrast(
                    state.ActiveBackground,
                    state.NormalBackground,
                    interactionMinimum);
            }
            else
            {
                hoverForeground = EnsureTextContrast(
                    button.Enabled ? state.PreferredForeground : state.DisabledForeground,
                    state.HoverBackground,
                    interactionMinimum);
                activeForeground = EnsureTextContrast(
                    button.Enabled ? state.PreferredForeground : state.DisabledForeground,
                    state.ActiveBackground,
                    interactionMinimum);
            }

            button.BackColor = state.NormalBackground;
            button.DefaultBack = state.NormalBackground;
            button.BackHover = state.UsesDefaultOutlinePaint
                ? hoverForeground
                : state.HoverBackground;
            button.BackActive = state.UsesDefaultOutlinePaint
                ? activeForeground
                : state.ActiveBackground;
            button.ForeColor = normalForeground;
            button.ForeHover = hoverForeground;
            button.ForeActive = activeForeground;
            button.DefaultBorderColor = state.BorderColor;
        }

        private static void AntdButton_EnabledChanged(object? sender, EventArgs e)
        {
            if (sender is AntdUI.Button button &&
                AntdButtonStatePalettes.TryGetValue(button, out AntdButtonStatePalette? state))
            {
                ApplyAntdButtonStateColors(button, state);
                button.Invalidate();
            }
        }

        public static Color EnsureTextContrast(
            Color preferredForeground,
            Color background,
            double minimumContrast = MinimumButtonTextContrast)
        {
            double safeMinimum = Math.Max(1d, minimumContrast);
            if (ThemeManager.GetContrastRatio(preferredForeground, background) >= safeMinimum)
            {
                return preferredForeground;
            }

            Color target = ThemeManager.GetReadableTextColor(background);
            for (int step = 1; step <= 20; step++)
            {
                Color candidate = ThemeManager.BlendColors(
                    preferredForeground,
                    target,
                    step / 20d);
                if (ThemeManager.GetContrastRatio(candidate, background) >= safeMinimum)
                {
                    return candidate;
                }
            }

            return target;
        }

        /// <summary>
        /// Measures the complete one-line caption box in physical pixels. Padding and
        /// minimum dimensions are logical (96-DPI) values and are scaled exactly once.
        /// </summary>
        public static Size CalculateButtonMinimumSize(
            string? caption,
            Font font,
            int dpi,
            int horizontalPadding,
            int verticalPadding,
            int minimumWidth,
            int minimumHeight)
        {
            ArgumentNullException.ThrowIfNull(font);
            int safeDpi = Math.Max(96, dpi);
            int Scale(int logicalPixels) => Math.Max(
                1,
                (int)Math.Ceiling(logicalPixels * safeDpi / 96d));
            Size measured = TextRenderer.MeasureText(
                string.IsNullOrEmpty(caption) ? " " : caption,
                font,
                Size.Empty,
                TextFormatFlags.SingleLine |
                TextFormatFlags.NoPadding |
                TextFormatFlags.NoPrefix);

            return new Size(
                Math.Max(Scale(minimumWidth), measured.Width + Scale(horizontalPadding)),
                Math.Max(Scale(minimumHeight), measured.Height + Scale(verticalPadding)));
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

        private sealed class AntdButtonStatePalette
        {
            public Color NormalBackground { get; set; }
            public Color PreferredForeground { get; set; }
            public Color HoverBackground { get; set; }
            public Color ActiveBackground { get; set; }
            public Color BorderColor { get; set; }
            public Color DisabledForeground { get; set; }
            public bool UsesDefaultOutlinePaint { get; set; }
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
