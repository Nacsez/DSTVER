using Microsoft.Win32;
using System.Runtime.InteropServices;
using System.Runtime.CompilerServices;

namespace DSTVER.Infrastructure.Settings
{
    public static class NativeWindowTheme
    {
        private const int DwmwaUseImmersiveDarkModeBefore20H1 = 19;
        private const int DwmwaUseImmersiveDarkMode = 20;
        private const int DwmwaBorderColor = 34;
        private const int DwmwaCaptionColor = 35;
        private const int DwmwaTextColor = 36;
        private static readonly ConditionalWeakTable<Form, PendingThemeState> PendingThemes = new();

        public static void Apply(Form form, ThemeContext context)
        {
            ArgumentNullException.ThrowIfNull(form);
            ArgumentNullException.ThrowIfNull(context);

            PendingThemeState pending = PendingThemes.GetOrCreateValue(form);
            pending.Context = context;

            if (form.IsHandleCreated)
            {
                ApplyToHandle(form, context);
                return;
            }

            if (pending.HandleCreatedHooked) return;
            pending.HandleCreatedHooked = true;
            form.HandleCreated += Form_HandleCreated;

            void Form_HandleCreated(object? sender, EventArgs e)
            {
                form.HandleCreated -= Form_HandleCreated;
                pending.HandleCreatedHooked = false;
                ApplyToHandle(form, pending.Context);
            }
        }

        public static void TrackSystemTheme(Form form, Func<AppSettings> getSettings, Action applyTheme)
        {
            ArgumentNullException.ThrowIfNull(form);
            ArgumentNullException.ThrowIfNull(getSettings);
            ArgumentNullException.ThrowIfNull(applyTheme);

            UserPreferenceChangedEventHandler? handler = null;
            handler = (_, args) =>
            {
                bool highContrastChange = args.Category == UserPreferenceCategory.Accessibility;
                bool relevantSystemThemeChange = args.Category is UserPreferenceCategory.General or
                    UserPreferenceCategory.VisualStyle or UserPreferenceCategory.Color;
                if ((!highContrastChange && !relevantSystemThemeChange) ||
                    (!highContrastChange && ThemeManager.ParseThemeMode(getSettings().ThemeMode) != ThemeMode.System))
                {
                    return;
                }

                if (form.IsDisposed || !form.IsHandleCreated)
                {
                    return;
                }

                form.BeginInvoke(applyTheme);
            };

            SystemEvents.UserPreferenceChanged += handler;
            form.Disposed += (_, _) => SystemEvents.UserPreferenceChanged -= handler;
        }

        private static int ColorRef(Color color) => color.R | (color.G << 8) | (color.B << 16);

        private static void ApplyToHandle(Form form, ThemeContext context)
        {
            if (!OperatingSystem.IsWindowsVersionAtLeast(10) || !form.IsHandleCreated) return;

            bool dark = context.EffectiveMode == ThemeMode.Dark && !SystemInformation.HighContrast;
            int enabled = dark ? 1 : 0;
            int attribute = OperatingSystem.IsWindowsVersionAtLeast(10, 0, 18985)
                ? DwmwaUseImmersiveDarkMode
                : DwmwaUseImmersiveDarkModeBefore20H1;
            _ = DwmSetWindowAttribute(form.Handle, attribute, ref enabled, sizeof(int));

            if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000)) return;
            int border = ColorRef(context.Palette.Border);
            int caption = ColorRef(context.Palette.Chrome);
            int text = ColorRef(context.Palette.TextPrimary);
            _ = DwmSetWindowAttribute(form.Handle, DwmwaBorderColor, ref border, sizeof(int));
            _ = DwmSetWindowAttribute(form.Handle, DwmwaCaptionColor, ref caption, sizeof(int));
            _ = DwmSetWindowAttribute(form.Handle, DwmwaTextColor, ref text, sizeof(int));
        }

        private sealed class PendingThemeState
        {
            public ThemeContext Context { get; set; } = ThemeManager.GetContext(new AppSettings());
            public bool HandleCreatedHooked { get; set; }
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(
            IntPtr hwnd,
            int attribute,
            ref int attributeValue,
            int attributeSize);
    }
}
