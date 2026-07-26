// DebugExporter.cs
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using NumVec3 = System.Numerics.Vector3;
using OtVec2 = OpenTK.Mathematics.Vector2;
using OtVec4 = OpenTK.Mathematics.Vector4;
using OtMat4 = OpenTK.Mathematics.Matrix4;

namespace DSTVER.Core.Diagnostics
{
    public static class DebugExporter
    {
        /// <summary>
        /// Dumps all debug data into a single text file.
        /// </summary>
        public static void ExportDebugData(
            string filePath,
            float[] rawVerts,      // [x,y,z,r,g,b,…]
            int[] iBuf,          // triangle indices
            OtMat4 model,
            OtMat4 view,
            OtMat4 projection,
            OtVec2 dragNorm)
        {
            using var sw = new StreamWriter(filePath);
            sw.WriteLine("=== Matrices & Drag ===");
            sw.WriteLine("Model:");
            WriteMatrix4(sw, model);
            sw.WriteLine("View:");
            WriteMatrix4(sw, view);
            sw.WriteLine("Projection:");
            WriteMatrix4(sw, projection);
            sw.WriteLine($"viewportDrag = [{dragNorm.X}, {dragNorm.Y}]");
            sw.WriteLine();

            sw.WriteLine("=== rawVerts (pos + color) ===");
            sw.WriteLine($"Length: {rawVerts.Length}");
            for (int i = 0; i < rawVerts.Length; i += 6)
            {
                sw.WriteLine(
                    $"v{i / 6:D3}: pos=({rawVerts[i + 0]:F3},{rawVerts[i + 1]:F3},{rawVerts[i + 2]:F3})  " +
                    $"col=({rawVerts[i + 3]:F3},{rawVerts[i + 4]:F3},{rawVerts[i + 5]:F3})"
                );
            }
            sw.WriteLine();

            sw.WriteLine("=== Index Buffer (triangles) ===");
            sw.WriteLine($"Triangle count: {iBuf.Length / 3}");
            for (int t = 0; t < iBuf.Length; t += 3)
            {
                sw.WriteLine($"tri{t / 3:D3}: [{iBuf[t]}, {iBuf[t + 1]}, {iBuf[t + 2]}]");
            }
            sw.WriteLine();

            // Precompute depths & pixel coords
            sw.WriteLine("=== Per-vertex depth & pixel coords ===");
            int vCount = rawVerts.Length / 6;
            var pix = new OtVec2[vCount];
            var depth = new float[vCount];
            OtMat4 mvp = model * view * projection;
            for (int i = 0; i < vCount; ++i)
            {
                // world pos → clip
                var w = new OtVec4(rawVerts[6 * i + 0], rawVerts[6 * i + 1], rawVerts[6 * i + 2], 1f);
                var c = new OtVec4(
                    w.X * mvp.M11 + w.Y * mvp.M21 + w.Z * mvp.M31 + w.W * mvp.M41,
                    w.X * mvp.M12 + w.Y * mvp.M22 + w.Z * mvp.M32 + w.W * mvp.M42,
                    w.X * mvp.M13 + w.Y * mvp.M23 + w.Z * mvp.M33 + w.W * mvp.M43,
                    w.X * mvp.M14 + w.Y * mvp.M24 + w.Z * mvp.M34 + w.W * mvp.M44
                );
                c.X += dragNorm.X * c.W;
                c.Y += dragNorm.Y * c.W;
                depth[i] = c.Z / c.W;
                c /= c.W;
                pix[i] = new OtVec2(c.X, c.Y);
                sw.WriteLine($"v{i:D3}: depth={depth[i]:F6}, clipNDC=({c.X:F3},{c.Y:F3})");
            }
            sw.WriteLine();

            // Group faces by color
            sw.WriteLine("=== Face Groups ===");
            var faceGroups = new Dictionary<string, List<int>>();
            for (int t = 0; t < iBuf.Length / 3; ++t)
            {
                int i0 = iBuf[3 * t];
                float rf = rawVerts[6 * i0 + 3], gf = rawVerts[6 * i0 + 4], bf = rawVerts[6 * i0 + 5];
                // clamp
                rf = Math.Clamp(rf, 0f, 1f);
                gf = Math.Clamp(gf, 0f, 1f);
                bf = Math.Clamp(bf, 0f, 1f);
                string hex = $"#{(int)(rf * 255):X2}{(int)(gf * 255):X2}{(int)(bf * 255):X2}";
                if (!faceGroups.ContainsKey(hex))
                    faceGroups[hex] = new List<int>();
                faceGroups[hex].Add(t);
            }
            // Dump face info
            sw.WriteLine("Color   | TriIndices       |  minD    avgD    maxD    centroidX  centroidY");
            sw.WriteLine("--------+------------------+---------------------------------------------");
            foreach (var kv in faceGroups)
            {
                string hex = kv.Key;
                var tris = kv.Value;
                var allD = new List<float>();
                var allPts = new List<OtVec2>();
                foreach (var t in tris)
                {
                    int i0 = iBuf[3 * t], i1 = iBuf[3 * t + 1], i2 = iBuf[3 * t + 2];
                    allD.Add(depth[i0]); allD.Add(depth[i1]); allD.Add(depth[i2]);
                    allPts.Add(pix[i0]); allPts.Add(pix[i1]); allPts.Add(pix[i2]);
                }
                float minD = allD.Min(), avgD = allD.Average(), maxD = allD.Max();
                float cx = allPts.Average(p => p.X), cy = allPts.Average(p => p.Y);
                sw.WriteLine(
                    $"{hex} | [{string.Join(",", tris)}] | " +
                    $"{minD:F5}, {avgD:F5}, {maxD:F5} | {cx:F2}, {cy:F2}"
                );
            }

            sw.Flush();
            Debug.WriteLine($"Debug export written to: {filePath}");
        }

        static void WriteMatrix4(StreamWriter sw, OtMat4 M)
        {
            sw.WriteLine($"| {M.M11:F5} {M.M12:F5} {M.M13:F5} {M.M14:F5} |");
            sw.WriteLine($"| {M.M21:F5} {M.M22:F5} {M.M23:F5} {M.M24:F5} |");
            sw.WriteLine($"| {M.M31:F5} {M.M32:F5} {M.M33:F5} {M.M34:F5} |");
            sw.WriteLine($"| {M.M41:F5} {M.M42:F5} {M.M43:F5} {M.M44:F5} |");
        }
    }
}
