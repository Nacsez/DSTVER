namespace DSTVER.UI.Controls
{
    internal static class ThemedDialog
    {
        public static void Info(Form owner, string title, string message) =>
            AntdUI.Modal.open(owner, title, message, AntdUI.TType.Info);

        public static void Success(Form owner, string title, string message) =>
            AntdUI.Modal.open(owner, title, message, AntdUI.TType.Success);

        public static void Warning(Form owner, string title, string message) =>
            AntdUI.Modal.open(owner, title, message, AntdUI.TType.Warn);

        public static void Error(Form owner, string title, string message) =>
            AntdUI.Modal.open(owner, title, message, AntdUI.TType.Error);

        public static bool Confirm(
            Form owner,
            string title,
            string message,
            string acceptText = "Continue",
            string cancelText = "Cancel")
        {
            AntdUI.Modal.Config config = AntdUI.Modal.config(owner, title, message, AntdUI.TType.Info);
            config.OkText = acceptText;
            config.CancelText = cancelText;
            config.OkType = AntdUI.TTypeMini.Primary;
            config.DefaultAcceptButton = true;
            config.Keyboard = true;
            config.Mask = true;
            config.MaskClosable = false;
            config.Draggable = true;
            return AntdUI.Modal.open(config) == DialogResult.OK;
        }

        public static void ToastSuccess(Form owner, string message) =>
            AntdUI.Message.success(owner, message, owner.Font, 3);

        public static void ToastError(Form owner, string message) =>
            AntdUI.Message.error(owner, message, owner.Font, 5);
    }
}
