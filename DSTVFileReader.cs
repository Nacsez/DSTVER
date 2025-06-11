using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace DSTVER
{
    public partial class DSTVFileReader : UserControl
    {
        public event EventHandler<TreeViewEventArgs> FileSelected;

        public DSTVFileReader()
        {
            InitializeComponent();
        }

        private void OnFileSelected(object sender, TreeViewEventArgs e)
        {
            FileSelected?.Invoke(this, e);
        }

        private void fileTreeView_AfterSelect(object sender, TreeViewEventArgs e)
        {
            OnFileSelected(sender, e);
        }

        public ListBox DSTVFileListBox => listBox;
        public TreeView FileTreeView => fileTreeView;
    }
}
