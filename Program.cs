using System;
using System.Windows.Forms;

namespace DSTVER
{
    public class Program
    {
        [STAThread]
        static void Main()
        {
            Application.SetCompatibleTextRenderingDefault(false);
            Application.EnableVisualStyles();
            
            var mainForm = new MainForm();
            Application.Run(mainForm);
        }
    }
}