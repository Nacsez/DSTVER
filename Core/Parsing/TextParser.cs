using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Diagnostics;
using DSTVER.Core.Domain;

namespace DSTVER.Core.Parsing
{
    public class NumericAnnotation
    {
        private static readonly Regex NumericAnnotationRegex = new(@"(-?\d+\.?\d*)(\D*)", RegexOptions.Compiled);

        public decimal Value { get; set; }
        public string Annotation { get; set; }

        public NumericAnnotation(decimal value, string annotation)
        {
            Value = value;
            Annotation = annotation;
        }

        public override string ToString()
        {
            return $"{Value}{Annotation}";
        }

        public static NumericAnnotation? Parse(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
            {
                return null;
            }

            var match = NumericAnnotationRegex.Match(input);
            if (!match.Success)
            {
                Debug.WriteLine($"Failed to parse '{input}': no numeric token found.");
                return null;
            }

            if (!decimal.TryParse(match.Groups[1].Value, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal value))
            {
                Debug.WriteLine($"Failed to parse '{input}': numeric value is invalid.");
                return null;
            }

            string annotation = match.Groups[2].Value.Trim();
            return new NumericAnnotation(value, annotation);
        }
    }

    public class TextParser
    {
        private static readonly Regex MatrixCodeRegex = new(@"^\s*([A-Z]{2})\s*$", RegexOptions.Compiled);

        public List<string> ParseFile(string filePath)
        {
            return File.ReadLines(filePath).ToList();
        }

        public List<string> ParseFile(SourceSnapshot snapshot)
        {
            ArgumentNullException.ThrowIfNull(snapshot);
            return snapshot.LineIndex
                .Select(line => snapshot.GetLineText(line.LineNumber))
                .ToList();
        }

        public DstvPartModel ParsePart(string filePath)
        {
            return DstvPartParser.Parse(filePath);
        }

        public DstvParseResult ParsePart(SourceSnapshot snapshot, DstvParserOptions? options = null)
        {
            return DstvPartParser.Parse(snapshot, options);
        }

        public void Arrayer(string filePath, out string[] array1, out Dictionary<string, List<List<NumericAnnotation>>> matrices)
        {
            var lines = ParseFile(filePath);
            var list1 = new List<string>();
            var codeCounts = new Dictionary<string, int>();
            matrices = new Dictionary<string, List<List<NumericAnnotation>>>();
            List<List<NumericAnnotation>>? currentMatrix = null;
            string? currentCode = null;

            int lineCounter = 0;
            foreach (var line in lines)
            {
                if (lineCounter < 26)  // First 26 lines go to array1
                {
                    list1.Add(line);
                    lineCounter++;
                }
                else if (!string.IsNullOrWhiteSpace(line))  // Process lines for matrices
                {
                    Match codeMatch = MatrixCodeRegex.Match(line);
                    if (codeMatch.Success)  // Start new matrix block
                    {
                        if (currentMatrix != null && currentMatrix.Count > 0 && currentCode != null)
                        {
                            string matrixName = $"{currentCode}{codeCounts[currentCode]:D2}";
                            matrices[matrixName] = currentMatrix;
                        }

                        currentCode = codeMatch.Groups[1].Value;
                        if (!codeCounts.ContainsKey(currentCode))
                        {
                            codeCounts[currentCode] = 0;
                        }
                        else
                        {
                            codeCounts[currentCode]++;
                        }

                        currentMatrix = new List<List<NumericAnnotation>>();
                    }
                    else if (currentMatrix != null)  // Add numbers to the current matrix
                    {
                        var numbers = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
                                           .Select(NumericAnnotation.Parse)
                                           .Where(x => x is not null)
                                           .Select(x => x!)
                                           .ToList();
                        currentMatrix.Add(numbers);
                    }
                }
            }

            // Add the last matrix if not already added
            if (currentMatrix != null && currentMatrix.Count > 0 && currentCode != null)
            {
                string matrixName = $"{currentCode}{codeCounts[currentCode]:D2}";
                matrices[matrixName] = currentMatrix;
            }

            array1 = list1.ToArray();

            // DEBUG FEATURE: Write matrix data to file
            // Comment out the block below when not needed
            //try
            //{
            //   string debugFilePath = Path.Combine(Path.GetDirectoryName(filePath),
            //        Path.GetFileNameWithoutExtension(filePath) + "_matrix_debug.txt");
            //
            //    using (StreamWriter writer = new StreamWriter(debugFilePath))
            //    {
            //        writer.WriteLine($"Debug file for: {Path.GetFileName(filePath)}");
            //        writer.WriteLine($"Created: {DateTime.Now}");
            //       writer.WriteLine("-------------------------------------");
            //
            //        // Write header data
            //        writer.WriteLine("\nHEADER DATA:");
            //        for (int i = 0; i < array1.Length; i++)
            //        {
            //            writer.WriteLine($"[{i}] {array1[i]}");
            //        }
            //
            //        // Write matrix data
            //        writer.WriteLine("\nMATRIX DATA:");
            //        foreach (var entry in matrices)
            //        {
            //            writer.WriteLine($"\nMatrix: {entry.Key}");
            //            writer.WriteLine("-------------------------------------");
            //
            //            for (int rowIndex = 0; rowIndex < entry.Value.Count; rowIndex++)
            //            {
            //                var row = entry.Value[rowIndex];
            //                writer.Write($"Row {rowIndex}: ");
            //                for (int colIndex = 0; colIndex < row.Count; colIndex++)
            //                {
            //                    writer.Write($"{row[colIndex].Value}{row[colIndex].Annotation} ");
            //                }
            //                writer.WriteLine();
            //            }
            //        }
            //    }
            //
            //    Debug.WriteLine($"Matrix debug file written to: {debugFilePath}");
            //}
            //catch (Exception ex)
            //{
            //    Debug.WriteLine($"Error writing debug file: {ex.Message}");
            //}
            // END DEBUG FEATURE
        }
    }

    public class Headerizer
    {
        public string StStartFile { get; set; } = string.Empty;
        public string StCommentLine { get; set; } = string.Empty;
        public string StOrderIdentification { get; set; } = string.Empty;
        public string StDrawingIdentification { get; set; } = string.Empty;
        public string StPhaseIdentification { get; set; } = string.Empty;
        public string StPieceIdentification { get; set; } = string.Empty;
        public string StSteelQuality { get; set; } = string.Empty;

        public string StQuantityOfPieces { get; set; } = string.Empty;
        public float NbQuantityOfPieces { get; set; }

        public string StProfile { get; set; } = string.Empty;

        public string StCodeProfile { get; set; } = string.Empty;

        public string StLength { get; set; } = string.Empty;
        public float NbLength { get; set; }

        public string StProfileHeight { get; set; } = string.Empty;
        public float NbProfileHeight { get; set; }

        public string StFlangeWidth { get; set; } = string.Empty;
        public float NbFlangeWidth { get; set; }

        public string StFlangeThickness { get; set; } = string.Empty;
        public float NbFlangeThickness { get; set; }

        public string StWebThickness { get; set; } = string.Empty;
        public float NbWebThickness { get; set; }

        public string StRadius { get; set; } = string.Empty;
        public float NbRadius { get; set; }

        public string StWeightByMeter { get; set; } = string.Empty;
        public float NbWeightByMeter { get; set; }

        public string StPaintingSurfaceByMeter { get; set; } = string.Empty;
        public float NbPaintingSurfaceByMeter { get; set; }

        public string StWebStartCut { get; set; } = string.Empty;
        public float NbWebStartCut { get; set; }

        public string StWebEndCut { get; set; } = string.Empty;
        public float NbWebEndCut { get; set; }

        public string StFlangeStartCut { get; set; } = string.Empty;
        public float NbFlangeStartCut { get; set; }

        public string StFlangeEndCut { get; set; } = string.Empty;
        public float NbFlangeEndCut { get; set; }

        public string StTextInfoOnPiece1 { get; set; } = string.Empty;
        public string StTextInfoOnPiece2 { get; set; } = string.Empty;
        public string StTextInfoOnPiece3 { get; set; } = string.Empty;
        public string StTextInfoOnPiece4 { get; set; } = string.Empty;

        public void LoadHeader(string[] array1)
        {
            if (array1.Length < 26)
                throw new ArgumentException("Header array does not contain enough lines.");

            // Direct String Assignments (Trimmed)
            // upper header
            StStartFile = array1[0].Trim();
            StCommentLine = array1[1]; // no trim on comment
            StOrderIdentification = array1[2].Trim();
            StDrawingIdentification = array1[3].Trim();
            StPhaseIdentification = array1[4].Trim();
            StPieceIdentification = array1[5].Trim();
            StSteelQuality = array1[6].Trim();
            StQuantityOfPieces = array1[7].Trim();
            StProfile = array1[8].Trim();
            StCodeProfile = array1[9].Trim();
            // dimensions
            StLength = array1[10].Trim();
            StProfileHeight = array1[11].Trim();
            StFlangeWidth = array1[12].Trim();
            StFlangeThickness = array1[13].Trim();
            StWebThickness = array1[14].Trim();
            StRadius = array1[15].Trim();
            // properties
            StWeightByMeter = array1[16].Trim();
            StPaintingSurfaceByMeter = array1[17].Trim();
            StWebStartCut = array1[18].Trim();
            StWebEndCut = array1[19].Trim();
            StFlangeStartCut = array1[20].Trim();
            StFlangeEndCut = array1[21].Trim();
            // misc info
            StTextInfoOnPiece1 = array1[22];
            StTextInfoOnPiece2 = array1[23];
            StTextInfoOnPiece3 = array1[24];
            StTextInfoOnPiece4 = array1[25];

            // Parse and Assign Floats
            NbQuantityOfPieces = ParseFloat(array1[7], "NbQuantityOfPieces");
            // dimensions
            NbLength = ParseFloat(array1[10], "NbLength");
            NbProfileHeight = ParseFloat(array1[11], "NbProfileHeight");
            NbFlangeWidth = ParseFloat(array1[12], "NbFlangeWidth");
            NbFlangeThickness = ParseFloat(array1[13], "NbFlangeThickness");
            NbWebThickness = ParseFloat(array1[14], "NbWebThickness");
            NbRadius = ParseFloat(array1[15], "NbRadius");
            // properties
            NbWeightByMeter = ParseFloat(array1[16], "NbWeightByMeter");
            NbPaintingSurfaceByMeter = ParseFloat(array1[17], "NbPaintingSurfaceByMeter");
            NbWebStartCut = ParseFloat(array1[18], "NbWebStartCut");
            NbWebEndCut = ParseFloat(array1[19], "NbWebEndCut");
            NbFlangeStartCut = ParseFloat(array1[20], "NbFlangeStartCut");
            NbFlangeEndCut = ParseFloat(array1[21], "NbFlangeEndCut");
        }

        private float ParseFloat(string input, string variableName)
        {
            string trimmed = input.Trim();
            if (float.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out float result) &&
                float.IsFinite(result))
            {
                Debug.WriteLine($"Parsed {variableName}: {result}");
                return result;
            }
            else
            {
                Debug.WriteLine($"Failed to parse {variableName}, setting to 0.0f. Input was: '{input}'");
                return 0.0f;
            }
        }
    }
}
