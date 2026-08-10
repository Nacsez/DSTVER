namespace DSTVER.UI.Controls
{
    internal static class ThemedDialog
    {
        public static void Info(Form owner, string title, string message) =>
            AntdUI.Modal.open(CreateConfig(owner, title, message, AntdUI.TType.Info));

        public static void Success(Form owner, string title, string message) =>
            AntdUI.Modal.open(CreateConfig(owner, title, message, AntdUI.TType.Success));

        public static void Warning(Form owner, string title, string message) =>
            AntdUI.Modal.open(CreateConfig(owner, title, message, AntdUI.TType.Warn));

        public static void Error(Form owner, string title, string message) =>
            AntdUI.Modal.open(CreateConfig(owner, title, message, AntdUI.TType.Error));

        public static bool Confirm(
            Form owner,
            string title,
            string message,
            string acceptText = "Continue",
            string cancelText = "Cancel")
        {
            AntdUI.Modal.Config config = CreateConfig(
                owner,
                title,
                message,
                AntdUI.TType.Info,
                acceptText,
                cancelText);
            config.OkType = AntdUI.TTypeMini.Primary;
            return AntdUI.Modal.open(config) == DialogResult.OK;
        }

        internal static AntdUI.Modal.Config CreateConfig(
            Form owner,
            string title,
            string message,
            AntdUI.TType type,
            string acceptText = "OK",
            string? cancelText = null)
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
            int minimumDialogWidth = Math.Min(maximumDialogWidth, Scale(380));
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
            int buttonHeight = DSTVER.Infrastructure.Settings.UiLayoutMetrics.CalculateTextControlHeight(
                textHeight,
                Scale(7),
                Scale(34));
            int buttonBarHeight = buttonHeight + Scale(18);
            int titleHeight = Math.Max(textHeight, MeasureSingleLine(title, owner.Font).Height);
            int minimumDialogHeight = Math.Min(
                workingArea.Height - Scale(48),
                titleHeight + wrappedMessage.Height + buttonBarHeight +
                (outerVerticalPadding * 2) +
                (contentVerticalPadding * 2) +
                Scale(56));
            int buttonHorizontalPadding = Scale(20);

            AntdUI.Modal.Config config = AntdUI.Modal.config(owner, title, message, type);
            config.Font = owner.Font;
            config.OkFont = owner.Font;
            config.CancelFont = owner.Font;
            config.OkText = acceptText;
            if (cancelText is not null) config.CancelText = cancelText;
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
            config.OnButtonStyle = (_, button) =>
            {
                int captionWidth = MeasureSingleLine(button.Text, owner.Font).Width;
                button.Font = owner.Font;
                button.AutoEllipsis = false;
                button.Padding = new Padding(buttonHorizontalPadding, 0, buttonHorizontalPadding, 0);
                button.MinimumSize = new Size(
                    captionWidth + (buttonHorizontalPadding * 2),
                    buttonHeight);
                button.Size = button.MinimumSize;
            };
            return config;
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
    }
}
