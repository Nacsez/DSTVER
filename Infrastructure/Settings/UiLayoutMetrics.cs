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

        private static int Scale(int value, float scale) =>
            Math.Max(1, (int)Math.Ceiling(value * scale));
    }

    public sealed record VerticalStackLayout(
        Size ContainerSize,
        IReadOnlyList<Rectangle> ItemBounds);
}
