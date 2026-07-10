using System;
using System.Collections.Generic;
using System.Numerics;

namespace DSTVER.Core.Geometry
{
    internal readonly struct StrokeSegment2
    {
        public StrokeSegment2(float ax, float ay, float bx, float by)
        {
            Start = new Vector2(ax, ay);
            End = new Vector2(bx, by);
        }

        public Vector2 Start { get; }
        public Vector2 End { get; }
    }

    internal static class ManufacturingStrokeFont
    {
        private const float BaseCapHeight = 10f;
        private const float DefaultAdvance = 7f;
        private const float SpaceAdvance = 4f;
        private const float LetterSpacing = 1.4f;

        private readonly struct StrokeGlyph
        {
            public StrokeGlyph(float advance, StrokeSegment2[] segments)
            {
                Advance = advance;
                Segments = segments;
            }

            public float Advance { get; }
            public StrokeSegment2[] Segments { get; }
        }

        public static float CapHeight => BaseCapHeight;

        private static readonly StrokeGlyph MissingGlyph = Glyph(6f,
            1f, 0f, 1f, 10f,
            1f, 10f, 5f, 10f,
            5f, 10f, 5f, 0f,
            5f, 0f, 1f, 0f,
            1f, 0f, 5f, 10f);

        private static readonly Dictionary<char, StrokeGlyph> Glyphs = new()
        {
            ['A'] = Glyph(DefaultAdvance,
                0f, 0f, 3f, 10f,
                3f, 10f, 6f, 0f,
                1f, 5f, 5f, 5f),
            ['B'] = Glyph(DefaultAdvance,
                1f, 0f, 1f, 10f,
                1f, 10f, 5f, 10f,
                5f, 10f, 5f, 5f,
                5f, 5f, 1f, 5f,
                5f, 5f, 5f, 0f,
                5f, 0f, 1f, 0f),
            ['C'] = Glyph(DefaultAdvance,
                5f, 10f, 1f, 10f,
                1f, 10f, 1f, 0f,
                1f, 0f, 5f, 0f),
            ['D'] = Glyph(DefaultAdvance,
                1f, 0f, 1f, 10f,
                1f, 10f, 5f, 8.8f,
                5f, 8.8f, 5f, 1.2f,
                5f, 1.2f, 1f, 0f),
            ['E'] = Glyph(DefaultAdvance,
                5f, 10f, 1f, 10f,
                1f, 10f, 1f, 0f,
                1f, 5f, 4f, 5f,
                1f, 0f, 5f, 0f),
            ['F'] = Glyph(DefaultAdvance,
                1f, 0f, 1f, 10f,
                1f, 10f, 5f, 10f,
                1f, 5f, 4f, 5f),
            ['G'] = Glyph(DefaultAdvance,
                5f, 10f, 1f, 10f,
                1f, 10f, 1f, 0f,
                1f, 0f, 5f, 0f,
                5f, 0f, 5f, 5f,
                5f, 5f, 3f, 5f),
            ['H'] = Glyph(DefaultAdvance,
                1f, 0f, 1f, 10f,
                5f, 0f, 5f, 10f,
                1f, 5f, 5f, 5f),
            ['I'] = Glyph(5f,
                1f, 10f, 4f, 10f,
                2.5f, 10f, 2.5f, 0f,
                1f, 0f, 4f, 0f),
            ['J'] = Glyph(DefaultAdvance,
                1f, 10f, 5f, 10f,
                3f, 10f, 3f, 1f,
                3f, 1f, 1f, 1f,
                1f, 1f, 1f, 3f),
            ['K'] = Glyph(DefaultAdvance,
                1f, 0f, 1f, 10f,
                5f, 10f, 1f, 5f,
                1f, 5f, 5f, 0f),
            ['L'] = Glyph(DefaultAdvance,
                1f, 10f, 1f, 0f,
                1f, 0f, 5f, 0f),
            ['M'] = Glyph(DefaultAdvance,
                1f, 0f, 1f, 10f,
                1f, 10f, 3f, 5f,
                3f, 5f, 5f, 10f,
                5f, 10f, 5f, 0f),
            ['N'] = Glyph(DefaultAdvance,
                1f, 0f, 1f, 10f,
                1f, 10f, 5f, 0f,
                5f, 0f, 5f, 10f),
            ['O'] = Glyph(DefaultAdvance,
                1f, 0f, 1f, 10f,
                1f, 10f, 5f, 10f,
                5f, 10f, 5f, 0f,
                5f, 0f, 1f, 0f),
            ['P'] = Glyph(DefaultAdvance,
                1f, 0f, 1f, 10f,
                1f, 10f, 5f, 10f,
                5f, 10f, 5f, 5f,
                5f, 5f, 1f, 5f),
            ['Q'] = Glyph(DefaultAdvance,
                1f, 0f, 1f, 10f,
                1f, 10f, 5f, 10f,
                5f, 10f, 5f, 0f,
                5f, 0f, 1f, 0f,
                3f, 3f, 6f, 0f),
            ['R'] = Glyph(DefaultAdvance,
                1f, 0f, 1f, 10f,
                1f, 10f, 5f, 10f,
                5f, 10f, 5f, 5f,
                5f, 5f, 1f, 5f,
                1f, 5f, 5f, 0f),
            ['S'] = Glyph(DefaultAdvance,
                5f, 10f, 1f, 10f,
                1f, 10f, 1f, 5f,
                1f, 5f, 5f, 5f,
                5f, 5f, 5f, 0f,
                5f, 0f, 1f, 0f),
            ['T'] = Glyph(DefaultAdvance,
                1f, 10f, 5f, 10f,
                3f, 10f, 3f, 0f),
            ['U'] = Glyph(DefaultAdvance,
                1f, 10f, 1f, 0f,
                1f, 0f, 5f, 0f,
                5f, 0f, 5f, 10f),
            ['V'] = Glyph(DefaultAdvance,
                1f, 10f, 3f, 0f,
                3f, 0f, 5f, 10f),
            ['W'] = Glyph(DefaultAdvance,
                1f, 10f, 2f, 0f,
                2f, 0f, 3f, 5f,
                3f, 5f, 4f, 0f,
                4f, 0f, 5f, 10f),
            ['X'] = Glyph(DefaultAdvance,
                1f, 10f, 5f, 0f,
                5f, 10f, 1f, 0f),
            ['Y'] = Glyph(DefaultAdvance,
                1f, 10f, 3f, 5f,
                5f, 10f, 3f, 5f,
                3f, 5f, 3f, 0f),
            ['Z'] = Glyph(DefaultAdvance,
                1f, 10f, 5f, 10f,
                5f, 10f, 1f, 0f,
                1f, 0f, 5f, 0f),
            ['0'] = Glyph(DefaultAdvance,
                1f, 0f, 1f, 10f,
                1f, 10f, 5f, 10f,
                5f, 10f, 5f, 0f,
                5f, 0f, 1f, 0f,
                1f, 0f, 5f, 10f),
            ['1'] = Glyph(5f,
                2.5f, 0f, 2.5f, 10f,
                1.5f, 9f, 2.5f, 10f,
                1f, 0f, 4f, 0f),
            ['2'] = Glyph(DefaultAdvance,
                1f, 10f, 5f, 10f,
                5f, 10f, 5f, 6f,
                5f, 6f, 1f, 0f,
                1f, 0f, 5f, 0f),
            ['3'] = Glyph(DefaultAdvance,
                1f, 10f, 5f, 10f,
                5f, 10f, 5f, 0f,
                1f, 5f, 5f, 5f,
                1f, 0f, 5f, 0f),
            ['4'] = Glyph(DefaultAdvance,
                1f, 10f, 1f, 5f,
                1f, 5f, 5f, 5f,
                5f, 10f, 5f, 0f),
            ['5'] = Glyph(DefaultAdvance,
                5f, 10f, 1f, 10f,
                1f, 10f, 1f, 5f,
                1f, 5f, 5f, 5f,
                5f, 5f, 5f, 0f,
                5f, 0f, 1f, 0f),
            ['6'] = Glyph(DefaultAdvance,
                5f, 10f, 1f, 5f,
                1f, 5f, 1f, 0f,
                1f, 0f, 5f, 0f,
                5f, 0f, 5f, 5f,
                5f, 5f, 1f, 5f),
            ['7'] = Glyph(DefaultAdvance,
                1f, 10f, 5f, 10f,
                5f, 10f, 2f, 0f),
            ['8'] = Glyph(DefaultAdvance,
                1f, 0f, 1f, 10f,
                1f, 10f, 5f, 10f,
                5f, 10f, 5f, 0f,
                5f, 0f, 1f, 0f,
                1f, 5f, 5f, 5f),
            ['9'] = Glyph(DefaultAdvance,
                5f, 5f, 1f, 5f,
                1f, 5f, 1f, 10f,
                1f, 10f, 5f, 10f,
                5f, 10f, 5f, 0f,
                5f, 0f, 1f, 0f),
            ['-'] = Glyph(5f,
                1f, 5f, 4f, 5f),
            ['_'] = Glyph(6f,
                1f, 0f, 5f, 0f),
            ['/'] = Glyph(6f,
                1f, 0f, 5f, 10f),
            ['\\'] = Glyph(6f,
                1f, 10f, 5f, 0f),
            ['.'] = Glyph(3f,
                1.5f, 0f, 1.5f, 1f),
            [':'] = Glyph(3f,
                1.5f, 7f, 1.5f, 8f,
                1.5f, 2f, 1.5f, 3f),
            ['+'] = Glyph(6f,
                3f, 2f, 3f, 8f,
                1f, 5f, 5f, 5f),
            ['*'] = Glyph(6f,
                1f, 2f, 5f, 8f,
                1f, 8f, 5f, 2f,
                3f, 1f, 3f, 9f)
        };

        public static void BuildSegments(string? rawText, List<StrokeSegment2> output, out float width)
        {
            output.Clear();

            string text = string.IsNullOrWhiteSpace(rawText) ? "?" : rawText.Trim();
            float penX = 0f;
            bool emitted = false;

            foreach (char raw in text)
            {
                if (char.IsWhiteSpace(raw))
                {
                    penX += SpaceAdvance;
                    continue;
                }

                char key = char.IsLetter(raw) ? char.ToUpperInvariant(raw) : raw;
                if (!Glyphs.TryGetValue(key, out StrokeGlyph glyph))
                {
                    glyph = MissingGlyph;
                }

                foreach (StrokeSegment2 segment in glyph.Segments)
                {
                    output.Add(new StrokeSegment2(
                        segment.Start.X + penX,
                        segment.Start.Y,
                        segment.End.X + penX,
                        segment.End.Y));
                }

                penX += glyph.Advance + LetterSpacing;
                emitted = true;
            }

            if (emitted)
            {
                penX -= LetterSpacing;
            }

            width = Math.Max(BaseCapHeight * 0.45f, penX);
        }

        private static StrokeGlyph Glyph(float advance, params float[] segmentCoords)
        {
            if (segmentCoords.Length % 4 != 0)
            {
                throw new ArgumentException("Segment coordinate count must be a multiple of 4.", nameof(segmentCoords));
            }

            var segments = new StrokeSegment2[segmentCoords.Length / 4];
            int segmentIndex = 0;
            for (int i = 0; i < segmentCoords.Length; i += 4)
            {
                segments[segmentIndex++] = new StrokeSegment2(
                    segmentCoords[i],
                    segmentCoords[i + 1],
                    segmentCoords[i + 2],
                    segmentCoords[i + 3]);
            }

            return new StrokeGlyph(advance, segments);
        }
    }
}
