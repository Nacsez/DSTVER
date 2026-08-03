using DSTVER.Infrastructure.Settings;
using DSTVER.UI.Forms;

namespace DSTVER.App
{
    internal static class Program
    {
        /// <summary>
        ///  The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main()
        {
            // To customize application configuration such as set high DPI settings or default font,
            // see https://aka.ms/applicationconfiguration.
            ApplicationConfiguration.Initialize();
            ThemeManager.ConfigureAntdUi(ThemeManager.GetContext(new AppSettings()));
            Application.Run(new MainForm());
        }
    }
}
