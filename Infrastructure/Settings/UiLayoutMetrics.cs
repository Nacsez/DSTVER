using System.Drawing;

namespace DSTVER.Infrastructure.Settings
{
    /// <summary>
    /// Pure layout calculations shared by the WinForms surfaces. Callers provide
    /// measured text/image sizes so the calculations remain deterministic and
    /// independently testable without creating a window or graphics context.
    /// </summary>
    public static class UiLayoutMetrics
    {
        public static Size CalculateCommandButtonSize(
            Size measuredText,
            Size imageSize,
            bool hasImage,
            bool compact,
            float fontScale)
        {
            float scale = float.IsFinite(fontScale)
                ? Math.Clamp(fontScale, 0.75f, 2.5f)
                : 1f;

            int minimumWidth = Scale(compact ? 84 : 98, scale);
            int minimumHeight = Scale(compact ? 54 : 70, scale);
            int horizontalInset = Scale(compact ? 12 : 16, scale);
            int verticalInset = Scale(compact ? 7 : 9, scale);
            int imageTextGap = hasImage ? Scale(compact ? 3 : 5, scale) : 0;

            int contentWidth = Math.Max(
                Math.Max(0, measuredText.Width),
                hasImage ? Math.Max(0, imageSize.Width) : 0);
            int contentHeight =
                Math.Max(0, measuredText.Height) +
                (hasImage ? Math.Max(0, imageSize.Height) : 0) +
                imageTextGap;

            return new Size(
                Math.Max(minimumWidth, contentWidth + (horizontalInset * 2)),
                Math.Max(minimumHeight, contentHeight + (verticalInset * 2)));
        }

        public static VerticalStackLayout CalculateVerticalStack(
            IReadOnlyList<Size> preferredItemSizes,
            int padding,
            int gap,
            int minimumWidth,
            int maximumWidth)
        {
            ArgumentNullException.ThrowIfNull(preferredItemSizes);

            int safePadding = Math.Max(0, padding);
            int safeGap = Math.Max(0, gap);
            int safeMinimumWidth = Math.Max(1, minimumWidth);
            int safeMaximumWidth = Math.Max(safeMinimumWidth, maximumWidth);

            int widestItem = preferredItemSizes.Count == 0
                ? 0
                : preferredItemSizes.Max(size => Math.Max(0, size.Width));
            int desiredWidth = Math.Max(
                safeMinimumWidth,
                widestItem + (safePadding * 2));
            int containerWidth = Math.Min(safeMaximumWidth, desiredWidth);
            int availableItemWidth = Math.Max(1, containerWidth - (safePadding * 2));

            var bounds = new Rectangle[preferredItemSizes.Count];
            int y = safePadding;
            for (int index = 0; index < preferredItemSizes.Count; index++)
            {
                Size preferred = preferredItemSizes[index];
                int itemHeight = Math.Max(1, preferred.Height);
                int itemWidth = Math.Min(availableItemWidth, Math.Max(1, preferred.Width));
                bounds[index] = new Rectangle(safePadding, y, itemWidth, itemHeight);
                y += itemHeight;
                if (index < preferredItemSizes.Count - 1)
                {
                    y += safeGap;
                }
            }

            int containerHeight = y + safePadding;
            return new VerticalStackLayout(
                new Size(containerWidth, Math.Max(1, containerHeight)),
                bounds);
        }

        public static int CalculateTextControlHeight(
            int measuredTextHeight,
            int verticalPadding,
            int minimumHeight)
        {
            int contentHeight = Math.Max(1, measuredTextHeight);
            int padding = Math.Max(0, verticalPadding);
            return Math.Max(Math.Max(1, minimumHeight), contentHeight + (padding * 2));
        }

        public static int CalculateOccupiedTextControlHeight(
            int measuredTextHeight,
            int contentPaddingVertical,
            int externalMarginVertical,
            int borderHeight,
            int minimumHeight)
        {
            int occupiedHeight =
                Math.Max(1, measuredTextHeight) +
                Math.Max(0, contentPaddingVertical) +
                Math.Max(0, externalMarginVertical) +
                Math.Max(0, borderHeight);
            return Math.Max(Math.Max(1, minimumHeight), occupiedHeight);
        }

        public static int CalculateTextControlWidth(
            int measuredTextWidth,
            int horizontalPadding,
            int chromeWidth,
            int minimumWidth)
        {
            int occupiedWidth =
                Math.Max(1, measuredTextWidth) +
                Math.Max(0, horizontalPadding) +
                Math.Max(0, chromeWidth);
            return Math.Max(Math.Max(1, minimumWidth), occupiedWidth);
        }

        /// <summary>
        /// Converts a pixel measurement captured at one DPI into the equivalent
        /// device-pixel measurement at another DPI. A missing/legacy source DPI
        /// is interpreted as the WinForms design baseline of 96 DPI.
        /// </summary>
        public static int ScalePixelsBetweenDpi(
            int pixels,
            int sourceDpi,
            int targetDpi)
        {
            int safePixels = Math.Max(0, pixels);
            int safeSourceDpi = sourceDpi > 0 ? sourceDpi : 96;
            int safeTargetDpi = targetDpi > 0 ? targetDpi : 96;
            return (int)Math.Round(
                safePixels * (double)safeTargetDpi / safeSourceDpi,
                MidpointRounding.AwayFromZero);
        }

        /// <summary>
        /// Clamps a splitter distance while reserving room for both panes. The
        /// splitter itself is excluded from the usable pane width.
        /// </summary>
        public static int ClampSplitterDistance(
            int desiredDistance,
            int containerWidth,
            int splitterWidth,
            int leadingPaneMinimum,
            int trailingPaneMinimum)
        {
            int usableWidth = Math.Max(0, containerWidth - Math.Max(0, splitterWidth));
            int safeLeadingMinimum = Math.Min(
                usableWidth,
                Math.Max(0, leadingPaneMinimum));
            int maximumDistance = Math.Max(
                safeLeadingMinimum,
                usableWidth - Math.Max(0, trailingPaneMinimum));
            return Math.Clamp(desiredDistance, safeLeadingMinimum, maximumDistance);
        }

        /// <summary>
        /// Keeps a measured content surface at least as wide as its content.
        /// Scrollable parents can use the returned width as their horizontal
        /// extent when the viewport is narrower.
        /// </summary>
        public static int CalculateScrollableContentWidth(
            int availableWidth,
            int minimumContentWidth) =>
            Math.Max(Math.Max(1, availableWidth), Math.Max(1, minimumContentWidth));

        /// <summary>
        /// Fits restored window bounds completely inside a monitor working area.
        /// Minimum dimensions are honored whenever the working area can contain
        /// them; on a smaller display the available working dimension wins.
        /// </summary>
        public static Rectangle ClampWindowBoundsToWorkingArea(
            Rectangle requestedBounds,
            Rectangle workingArea,
            Size minimumSize)
        {
            if (workingArea.Width <= 0 || workingArea.Height <= 0)
            {
                return requestedBounds;
            }

            int feasibleMinimumWidth = Math.Min(
                workingArea.Width,
                Math.Max(100, minimumSize.Width));
            int feasibleMinimumHeight = Math.Min(
                workingArea.Height,
                Math.Max(100, minimumSize.Height));
            int width = Math.Clamp(
                requestedBounds.Width,
                feasibleMinimumWidth,
                workingArea.Width);
            int height = Math.Clamp(
                requestedBounds.Height,
                feasibleMinimumHeight,
                workingArea.Height);
            int x = Math.Clamp(
                requestedBounds.X,
                workingArea.Left,
                workingArea.Right - width);
            int y = Math.Clamp(
                requestedBounds.Y,
                workingArea.Top,
                workingArea.Bottom - height);
            return new Rectangle(x, y, width, height);
        }

        /// <summary>
        /// Splits spare vertical space around a control so the complete visual
        /// (icon and caption together, where applicable) remains centered.
        /// Odd pixels are deliberately assigned to the bottom edge.
        /// </summary>
        public static VerticalCenterInsets CalculateVerticalCenterInsets(
            int availableHeight,
            int contentHeight)
        {
            int spare = Math.Max(0, availableHeight - Math.Max(0, contentHeight));
            int top = spare / 2;
            return new VerticalCenterInsets(top, spare - top);
        }

        /// <summary>
        /// Calculates the occupied height of an adaptive status surface. The
        /// message/lifecycle row may wrap, while active progress gets a distinct
        /// second row so neither label competes with the progress indicator.
        /// </summary>
        public static int CalculateStatusSurfaceHeight(
            int messageRowHeight,
            int progressRowHeight,
            bool progressVisible,
            int verticalPadding,
            int rowGap,
            int minimumHeight)
        {
            int height = Math.Max(1, messageRowHeight) + (Math.Max(0, verticalPadding) * 2);
            if (progressVisible)
            {
                height += Math.Max(0, rowGap) + Math.Max(1, progressRowHeight);
            }

            return Math.Max(Math.Max(1, minimumHeight), height);
        }

        private static int Scale(int value, float scale) =>
            Math.Max(1, (int)Math.Ceiling(value * scale));
    }

    public sealed record VerticalStackLayout(
        Size ContainerSize,
        IReadOnlyList<Rectangle> ItemBounds);

    public readonly record struct VerticalCenterInsets(int Top, int Bottom);
}
