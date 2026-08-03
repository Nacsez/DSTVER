namespace DSTVER.Infrastructure.Settings
{
    public enum IconDisplayMode
    {
        None,
        Small,
        Large
    }

    public static class IconDisplaySettings
    {
        public const IconDisplayMode DefaultMode = IconDisplayMode.Large;

        public static bool TryParse(string? value, out IconDisplayMode mode)
        {
            switch (value?.Trim().ToUpperInvariant())
            {
                case "NONE":
                    mode = IconDisplayMode.None;
                    return true;
                case "SMALL":
                    mode = IconDisplayMode.Small;
                    return true;
                case "LARGE":
                    mode = IconDisplayMode.Large;
                    return true;
                default:
                    mode = DefaultMode;
                    return false;
            }
        }

        public static int CalculatePixelSize(IconDisplayMode mode, int textHeight)
        {
            if (mode == IconDisplayMode.None || textHeight <= 0)
            {
                return 0;
            }

            double scale = mode == IconDisplayMode.Small ? 2d / 3d : 1.5d;
            return Math.Max(
                1,
                (int)Math.Round(textHeight * scale, MidpointRounding.AwayFromZero));
        }
    }
}
