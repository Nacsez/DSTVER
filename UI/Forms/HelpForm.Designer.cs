namespace DSTVER.UI.Forms
{
    partial class HelpForm
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            helpBrowser = new System.Windows.Forms.WebBrowser();
            SuspendLayout();
            // 
            // helpBrowser
            // 
            helpBrowser.AllowWebBrowserDrop = false;
            helpBrowser.Dock = System.Windows.Forms.DockStyle.Fill;
            helpBrowser.IsWebBrowserContextMenuEnabled = false;
            helpBrowser.Location = new System.Drawing.Point(0, 0);
            helpBrowser.MinimumSize = new System.Drawing.Size(20, 20);
            helpBrowser.Name = "helpBrowser";
            helpBrowser.ScriptErrorsSuppressed = true;
            helpBrowser.Size = new System.Drawing.Size(784, 561);
            helpBrowser.TabIndex = 0;
            helpBrowser.WebBrowserShortcutsEnabled = false;
            helpBrowser.Navigating += helpBrowser_Navigating;
            // 
            // HelpForm
            // 
            AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
            AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            ClientSize = new System.Drawing.Size(1100, 760);
            Controls.Add(helpBrowser);
            MinimumSize = new System.Drawing.Size(840, 600);
            Name = "HelpForm";
            StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            Text = "DSTVER Help";
            Load += HelpForm_Load;
            ResumeLayout(false);
        }

        #endregion

        private System.Windows.Forms.WebBrowser helpBrowser;
    }
}
