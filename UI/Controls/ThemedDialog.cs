using DSTVER.Infrastructure.Settings;

namespace DSTVER.UI.Controls
{
    internal static class ThemedDialog
    {
        public static void Info(Form owner, string title, string message) =>
            AntdUI.Modal.open(CreateConfig(owner, title, message, AntdUI.TType.Info));

        public static void Success(Form owner, string title, string message) =>
            AntdUI.Modal.open(CreateConfig(owner, title, message, AntdUI.TType.Success, "Close"));

        public static void ExportReceipt(Form owner, string title, string summary, string details,
            AntdUI.TType type = AntdUI.TType.Success)
        {
            var config = CreateConfig(owner, title, summary, type, "Close", compact: true);
            if (!string.IsNullOrWhiteSpace(details))
                config.Btns = [new AntdUI.Modal.Btn("details", "Details", AntdUI.TTypeMini.Default)];
            bool showDetails = false;
            config.OnBtns = _ => { showDetails = true; return true; };
            AntdUI.Modal.open(config);
            if (!showDetails) return;

            // Keep long paths, hashes and every batch issue selectable and scrollable.
            var detailConfig = CreateConfig(owner, "Details", details, AntdUI.TType.Info, "Close");
            using var text = new TextBox
            {
                AccessibleName = title + " details",
                Width = detailConfig.Width - 2 * detailConfig.Padding.Width - 2 * detailConfig.ContentPadding.Width,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                Text = details.ReplaceLineEndings(),
                Font = owner.Font,
                BackColor = owner.BackColor,
                ForeColor = owner.ForeColor,
                BorderStyle = BorderStyle.None,
                Height = Math.Min(owner.Height / 2, owner.Font.Height * 19)
            };
            detailConfig.Content = text;
            detailConfig.MinimumSize = new Size(detailConfig.Width, text.Height + owner.Font.Height * 8);
            AntdUI.Modal.open(detailConfig);
        }

        public static void Warning(Form owner, string title, string message) =>
            AntdUI.Modal.open(CreateConfig(owner, title, message, AntdUI.TType.Warn));

        public static void Error(Form owner, string title, string message) =>
            AntdUI.Modal.open(CreateConfig(owner, title, message, AntdUI.TType.Error));

        public static bool Confirm(
            Form owner,
            string title,
            string message,
            string acceptText = "Continue",
            string cancelText = "Cancel",
            bool compact = false)
        {
            AntdUI.Modal.Config config = CreateConfig(
                owner,
                title,
                message,
                AntdUI.TType.Info,
                acceptText,
                cancelText,
                compact);
            config.OkType = AntdUI.TTypeMini.Primary;
            return AntdUI.Modal.open(config) == DialogResult.OK;
        }

        internal static AntdUI.Modal.Config CreateConfig(
            Form owner,
            string title,
            string message,
            AntdUI.TType type,
            string acceptText = "OK",
            string? cancelText = null,
            bool compact = false)
        {
            ArgumentNullException.ThrowIfNull(owner);
            title ??= string.Empty;
            message ??= string.Empty;

            int dpi = Math.Max(96, owner.DeviceDpi);
            int Scale(int value) => Math.Max(1, (int)Math.Ceiling(value * dpi / 96f));

            Rectangle workingArea = Screen.FromControl(owner).WorkingArea;
            if (workingArea.Width <= 0 || workingArea.Height <= 0)
            {
                workingArea = new Rectangle(Point.Empty, new Size(1920, 1080));
            }

            int outerHorizontalPadding = Scale(24);
            int outerVerticalPadding = Scale(18);
            int contentHorizontalPadding = Scale(18);
            int contentVerticalPadding = Scale(14);
            int iconAndChromeWidth = Scale(72);
            int maximumDialogWidth = Math.Max(
                Scale(320),
                Math.Min(Scale(760), workingArea.Width - Scale(48)));
            Size acceptButtonSize = UiStyler.CalculateButtonMinimumSize(
                acceptText,
                owner.Font,
                dpi,
                horizontalPadding: 40,
                verticalPadding: 14,
                minimumWidth: 72,
                minimumHeight: 34);
            Size cancelButtonSize = cancelText is null
                ? Size.Empty
                : UiStyler.CalculateButtonMinimumSize(
                    cancelText,
                    owner.Font,
                    dpi,
                    horizontalPadding: 40,
                    verticalPadding: 14,
                    minimumWidth: 72,
                    minimumHeight: 34);
            int buttonGap = cancelText is null ? 0 : Scale(8);
            int buttonRowWidth =
                acceptButtonSize.Width + cancelButtonSize.Width + buttonGap;
            int minimumDialogWidth = Math.Min(
                maximumDialogWidth,
                Math.Max(
                    Scale(380),
                    buttonRowWidth + (outerHorizontalPadding * 2)));
            int maximumContentWidth = Math.Max(
                Scale(180),
                maximumDialogWidth -
                (outerHorizontalPadding * 2) -
                (contentHorizontalPadding * 2) -
                iconAndChromeWidth);

            int longestLineWidth = message
                .Replace("\r\n", "\n", StringComparison.Ordinal)
                .Split('\n')
                .DefaultIfEmpty(string.Empty)
                .Max(line => MeasureSingleLine(line, owner.Font).Width);
            int titleWidth = MeasureSingleLine(title, owner.Font).Width;
            int desiredContentWidth = Math.Min(
                maximumContentWidth,
                Math.Max(Scale(220), Math.Max(longestLineWidth, titleWidth)));
            int dialogWidth = Math.Clamp(
                desiredContentWidth +
                (outerHorizontalPadding * 2) +
                (contentHorizontalPadding * 2) +
                iconAndChromeWidth,
                minimumDialogWidth,
                maximumDialogWidth);

            Size wrappedMessage = TextRenderer.MeasureText(
                string.IsNullOrEmpty(message) ? " " : message,
                owner.Font,
                new Size(desiredContentWidth, int.MaxValue),
                TextFormatFlags.WordBreak |
                TextFormatFlags.NoPadding |
                TextFormatFlags.NoPrefix);
            int textHeight = MeasureSingleLine("Ag", owner.Font).Height;
            int buttonHeight = Math.Max(
                acceptButtonSize.Height,
                cancelButtonSize.Height);
            int buttonBarHeight = buttonHeight + Scale(18);
            int titleHeight = Math.Max(textHeight, MeasureSingleLine(title, owner.Font).Height);
            int minimumDialogHeight = Math.Min(
                workingArea.Height - Scale(48),
                titleHeight + wrappedMessage.Height + buttonBarHeight +
                (outerVerticalPadding * 2) +
                (contentVerticalPadding * 2) +
                Scale(compact ? 10 : 56));

            AntdUI.Modal.Config config = AntdUI.Modal.config(owner, title, message, type);
            config.Font = owner.Font;
            config.OkFont = owner.Font;
            config.CancelFont = owner.Font;
            config.OkText = acceptText;
            config.CancelText = cancelText;
            config.Width = dialogWidth;
            config.UseIconPadding = true;
            config.ContentPadding = new Size(contentHorizontalPadding, contentVerticalPadding);
            config.Padding = new Size(outerHorizontalPadding, outerVerticalPadding);
            // AntdUI's BtnHeight is the complete footer row, not the button
            // control height. Leave measured breathing room above and below.
            config.BtnHeight = buttonBarHeight;
            config.MinimumSize = new Size(dialogWidth, Math.Max(Scale(180), minimumDialogHeight));
            config.MaximumSize = new Size(
                Math.Max(dialogWidth, workingArea.Width - Scale(24)),
                Math.Max(minimumDialogHeight, workingArea.Height - Scale(24)));
            config.DefaultAcceptButton = true;
            config.Keyboard = true;
            config.Mask = true;
            config.MaskClosable = false;
            config.Draggable = true;
            config.Resizable = true;
            config.OnButtonStyle = (buttonId, button) =>
            {
                string caption = string.Equals(buttonId, "ok", StringComparison.OrdinalIgnoreCase)
                    ? acceptText
                    : cancelText ?? button.Text ?? string.Empty;
                Size minimumButtonSize = UiStyler.CalculateButtonMinimumSize(
                    caption,
                    owner.Font,
                    dpi,
                    horizontalPadding: 40,
                    verticalPadding: 14,
                    minimumWidth: 72,
                    minimumHeight: 34);
                button.Text = caption;
                button.Font = owner.Font;
                button.AutoEllipsis = false;
                button.TextAlign = ContentAlignment.MiddleCenter;
                // Width-only AntdUI auto sizing can run again after the modal footer
                // has measured its cells and shave the final caption/border at large
                // fonts. The caption is already measured with DPI-scaled padding, so
                // keep this as a fixed two-dimensional minimum instead.
                button.AutoSizeMode = AntdUI.TAutoSize.None;
                button.Padding = Padding.Empty;
                button.MinimumSize = minimumButtonSize;
                button.Size = button.MinimumSize;
                button.BorderWidth = 1f;
                ApplyDialogButtonStateTheme(button);
            };
            return config;
        }

        internal static Size CalculateButtonMinimumSize(
            Size measuredCaption,
            int dpi)
        {
            int safeDpi = Math.Max(96, dpi);
            int Scale(int value) => Math.Max(
                1,
                (int)Math.Ceiling(value * safeDpi / 96f));

            return new Size(
                Math.Max(Scale(72), Math.Max(1, measuredCaption.Width) + Scale(40)),
                DSTVER.Infrastructure.Settings.UiLayoutMetrics.CalculateTextControlHeight(
                    Math.Max(1, measuredCaption.Height),
                    Scale(7),
                    Scale(34)));
        }

        public static void ToastSuccess(Form owner, string message) =>
            AntdUI.Message.open(CreateToastConfig(owner, message, AntdUI.TType.Success, 3));

        public static void ToastError(Form owner, string message) =>
            AntdUI.Message.open(CreateToastConfig(owner, message, AntdUI.TType.Error, 5));

        internal static AntdUI.Message.Config CreateToastConfig(
            Form owner,
            string message,
            AntdUI.TType type,
            int autoCloseSeconds)
        {
            ArgumentNullException.ThrowIfNull(owner);
            int dpi = Math.Max(96, owner.DeviceDpi);
            int Scale(int value) => Math.Max(1, (int)Math.Ceiling(value * dpi / 96f));
            Rectangle workingArea = Screen.FromControl(owner).WorkingArea;
            int maximumWidth = workingArea.Width > 0
                ? Math.Min(Scale(760), Math.Max(Scale(260), workingArea.Width - Scale(48)))
                : Scale(760);

            return new AntdUI.Message.Config(
                owner,
                message ?? string.Empty,
                type,
                owner.Font,
                Math.Max(0, autoCloseSeconds))
            {
                Padding = new Size(Scale(18), Scale(12)),
                MaxWidth = maximumWidth,
                ClickClose = true,
                ShowInWindow = true
            };
        }

        private static Size MeasureSingleLine(string? text, Font font) => TextRenderer.MeasureText(
            string.IsNullOrEmpty(text) ? " " : text,
            font,
            Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);

        private static void ApplyDialogButtonStateTheme(AntdUI.Button button)
        {
            Color normalBackground;
            Color preferredForeground;
            Color hoverBackground;
            Color activeBackground;
            Color borderColor;
            switch (button.Type)
            {
                case AntdUI.TTypeMini.Primary:
                    normalBackground = AntdUI.Style.Get(AntdUI.Colour.Primary, nameof(AntdUI.Button));
                    preferredForeground = AntdUI.Style.Get(AntdUI.Colour.PrimaryColor, nameof(AntdUI.Button));
                    hoverBackground = AntdUI.Style.Get(AntdUI.Colour.PrimaryHover, nameof(AntdUI.Button));
                    activeBackground = AntdUI.Style.Get(AntdUI.Colour.PrimaryActive, nameof(AntdUI.Button));
                    borderColor = AntdUI.Style.Get(AntdUI.Colour.PrimaryBorder, nameof(AntdUI.Button));
                    break;

                case AntdUI.TTypeMini.Error:
                    normalBackground = AntdUI.Style.Get(AntdUI.Colour.Error, nameof(AntdUI.Button));
                    preferredForeground = AntdUI.Style.Get(AntdUI.Colour.ErrorColor, nameof(AntdUI.Button));
                    hoverBackground = AntdUI.Style.Get(AntdUI.Colour.ErrorHover, nameof(AntdUI.Button));
                    activeBackground = AntdUI.Style.Get(AntdUI.Colour.ErrorActive, nameof(AntdUI.Button));
                    borderColor = AntdUI.Style.Get(AntdUI.Colour.ErrorBorder, nameof(AntdUI.Button));
                    break;

                default:
                    normalBackground = AntdUI.Style.Get(AntdUI.Colour.DefaultBg, nameof(AntdUI.Button));
                    preferredForeground = AntdUI.Style.Get(AntdUI.Colour.DefaultColor, nameof(AntdUI.Button));
                    // AntdUI's outlined Default paint branch treats BackHover and
                    // BackActive as border/caption colors, not background fills.
                    // Use its semantic outlined-button tokens; UiStyler then verifies
                    // them against the actual modal surface before assignment.
                    hoverBackground = AntdUI.Style.Get(AntdUI.Colour.PrimaryHover, nameof(AntdUI.Button));
                    activeBackground = AntdUI.Style.Get(AntdUI.Colour.PrimaryActive, nameof(AntdUI.Button));
                    borderColor = AntdUI.Style.Get(AntdUI.Colour.DefaultBorder, nameof(AntdUI.Button));
                    break;
            }

            UiStyler.ApplyAntdButtonStateColors(
                button,
                normalBackground,
                preferredForeground,
                hoverBackground,
                activeBackground,
                borderColor,
                AntdUI.Style.Get(AntdUI.Colour.TextTertiary, nameof(AntdUI.Button)));
        }
    }
}
