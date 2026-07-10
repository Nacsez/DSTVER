using System.Drawing;
using System.Windows.Forms;

namespace DSTVER.Infrastructure.Settings
{
    public static class FontManager
    {
        public static void ApplyGlobalFont(Control parent, Font font)
        {
            parent.Font = font;

            foreach (Control child in parent.Controls)
            {
                ApplyGlobalFont(child, font);
            }

            if (parent is ToolStrip strip)
            {
                ApplyToToolStrip(strip, font);
            }

            if (parent.ContextMenuStrip != null)
            {
                ApplyToToolStrip(parent.ContextMenuStrip, font);
            }
        }

        private static void ApplyToToolStrip(ToolStrip strip, Font font)
        {
            strip.Font = font;
            foreach (ToolStripItem item in strip.Items)
            {
                ApplyToItemAndChildren(item, font);
            }
        }

        private static void ApplyToItemAndChildren(ToolStripItem item, Font font)
        {
            item.Font = font;
            if (item is ToolStripDropDownItem dropDown)
            {
                foreach (ToolStripItem child in dropDown.DropDownItems)
                {
                    ApplyToItemAndChildren(child, font);
                }
            }
        }
    }
}
