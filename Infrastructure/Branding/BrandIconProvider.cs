namespace DSTVER.Infrastructure.Branding
{
    public static class BrandIconProvider
    {
        private static Icon? appIcon;

        public static void ApplyWindowIcon(Form form)
        {
            ArgumentNullException.ThrowIfNull(form);

            appIcon ??= ExtractExecutableIcon();
            if (appIcon == null)
            {
                return;
            }

            form.Icon = (Icon)appIcon.Clone();
        }

        private static Icon? ExtractExecutableIcon()
        {
            try
            {
                return Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch
            {
                return null;
            }
        }
    }
}
