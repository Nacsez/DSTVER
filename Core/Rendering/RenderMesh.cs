// RenderMesh.cs
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using OpenTK.Graphics.OpenGL4;
using DSTVER.Core.Diagnostics;
using DSTVER.Core.Domain;
using DSTVER.Core.Geometry;

namespace DSTVER.Core.Rendering
{
    /// <summary>
    /// CPU-prepared buffers for one render mesh. Preparation may run on a worker thread;
    /// only <see cref="RenderMesh.BuildFromPreparedBuffers"/> performs OpenGL work.
    /// </summary>
    internal sealed record PreparedRenderMeshBuffers(
        float[] TriangleVertexData,
        int[] TriangleIndices,
        float[] ContourLineData,
        float[] GeometryMarkingLineData,
        float[] TextMarkingLineData)
    {
        internal SourceInspectionIndex? Inspection { get; init; }
        // Source inspection needs real cut edges even when their size or proximity
        // to a bore suppresses them in the normal viewport overlay.
        internal (Vector3 A, Vector3 B)[] PhysicalInspectionEdges { get; init; } = [];

        public long EstimatedByteWeight =>
            (Inspection?.EstimatedByteWeight ?? 0) + PhysicalInspectionEdges.LongLength * 6 * sizeof(float) +
            ((long)TriangleVertexData.Length +
             ContourLineData.Length +
             GeometryMarkingLineData.Length +
             TextMarkingLineData.Length) * sizeof(float) +
            (long)TriangleIndices.Length * sizeof(int);
    }

    /// <summary>
    /// Manages one mesh instance in GL: builds from profile data or an explicit mesh,
    /// uploads to GL buffers, and draws triangles with optional line overlays.
    /// </summary>
    public class RenderMesh : IDisposable
    {
        private int _vao;
        private int _vbo;
        private int _ebo;
        private int _indexCount;

        private int _lineVao;
        private int _lineVbo;
        private int _lineVertexCount;

        private int _markingLineVao;
        private int _markingLineVbo;
        private int _markingLineVertexCount;

        private int _textMarkingLineVao;
        private int _textMarkingLineVbo;
        private int _textMarkingLineVertexCount;

        /// <summary>
        /// Build the mesh for a given profile code ('I','L','U', etc.) and dimensions.
        /// </summary>
        public void BuildProfileMesh(
            string profileCode,
            float length,
            float webThickness,
            float flangeWidth,
            float profileHeight,
            float flangeThickness)
        {
            (float[] rawVerts, int vertCount) = ProfileRender.CalculateVerticesCount.RenderProfile(
                profileCode,
                length,
                webThickness,
                flangeWidth,
                profileHeight,
                flangeThickness);

            var indices = Enumerable.Range(0, vertCount).ToArray();
            UploadTriangleBuffers(rawVerts, indices);
            UploadLineOverlays(Array.Empty<float>());
            UploadMarkingOverlays(Array.Empty<float>());
            UploadTextMarkingOverlays(Array.Empty<float>());
        }

        /// <summary>
        /// Build the GL buffers from a CPU mesh and optional line overlays.
        /// </summary>
        public void BuildFromMesh(
            Mesh mesh,
            IReadOnlyList<Polyline3>? contourOverlays = null,
            IReadOnlyList<Polyline3>? markingOverlays = null,
            string? debugProfileCode = null,
            bool deriveFeatureEdges = true,
            Mesh? featureEdgeSourceMesh = null)
        {
            BuildFromPreparedBuffers(PrepareMeshBuffers(
                mesh,
                contourOverlays,
                markingOverlays,
                debugProfileCode,
                deriveFeatureEdges,
                featureEdgeSourceMesh));
        }

        /// <summary>
        /// Performs triangle flattening, feature-edge derivation, and annotation-layer
        /// separation without touching OpenGL. This is the potentially expensive half of
        /// <see cref="BuildFromMesh"/> and is safe to execute on a worker thread.
        /// </summary>
        internal static PreparedRenderMeshBuffers PrepareMeshBuffers(
            Mesh mesh,
            IReadOnlyList<Polyline3>? contourOverlays = null,
            IReadOnlyList<Polyline3>? markingOverlays = null,
            string? debugProfileCode = null,
            bool deriveFeatureEdges = true,
            Mesh? featureEdgeSourceMesh = null,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(mesh);
            cancellationToken.ThrowIfCancellationRequested();
            var sourceIndices = mesh.Triangles.Count > 0 ? mesh.Triangles : mesh.Indices;
            var triangleBuffer = new List<float>(sourceIndices.Count * 6);

            int sourceOffset = 0;
            foreach (int index in sourceIndices)
            {
                if ((sourceOffset++ & 1023) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                if (index < 0 || index >= mesh.Vertices.Count)
                {
                    continue;
                }

                var p = mesh.Vertices[index];
                triangleBuffer.Add(p.X);
                triangleBuffer.Add(p.Y);
                triangleBuffer.Add(p.Z);
                triangleBuffer.Add(0.78f);
                triangleBuffer.Add(0.80f);
                triangleBuffer.Add(0.86f);
            }

            int vertexCount = triangleBuffer.Count / 6;
            int[] indices = Enumerable.Range(0, vertexCount).ToArray();

            var inspectionEdges = new List<(Vector3 A, Vector3 B)>();
            float[] featureEdges = deriveFeatureEdges
                ? BuildFeatureEdgeOverlayBuffer(
                    featureEdgeSourceMesh ?? mesh,
                    (featureEdgeSourceMesh?.Triangles.Count ?? 0) > 0
                        ? featureEdgeSourceMesh!.Triangles
                        : featureEdgeSourceMesh?.Indices ?? sourceIndices,
                    contourOverlays,
                    inspectionEdges,
                    debugProfileCode,
                    cancellationToken)
                : Array.Empty<float>();
            float[] contourData = BuildLineOverlayBuffer(
                contourOverlays,
                1.0f,
                0.92f,
                0.20f,
                cancellationToken);
            float[] lineData = CombineLineBuffers(featureEdges, contourData);

            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyList<Polyline3> geometryMarkings = (markingOverlays ?? [])
                .Where(line => line.DisplayLayer != PolylineDisplayLayer.TextMarking)
                .ToArray();
            IReadOnlyList<Polyline3> textMarkings = (markingOverlays ?? [])
                .Where(line => line.DisplayLayer == PolylineDisplayLayer.TextMarking)
                .ToArray();
            float[] geometryMarkingData = BuildLineOverlayBuffer(
                geometryMarkings,
                0.95f,
                0.52f,
                0.18f,
                cancellationToken);
            float[] textMarkingData = BuildLineOverlayBuffer(
                textMarkings,
                0.72f,
                0.40f,
                0.96f,
                cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            return new PreparedRenderMeshBuffers(
                triangleBuffer.ToArray(),
                indices,
                lineData,
                geometryMarkingData,
                textMarkingData) { PhysicalInspectionEdges = inspectionEdges.ToArray() };
        }

        /// <summary>
        /// Uploads already-prepared CPU buffers. Call only while the owning OpenGL context
        /// is current on the UI/GL thread.
        /// </summary>
        internal void BuildFromPreparedBuffers(PreparedRenderMeshBuffers buffers)
        {
            ArgumentNullException.ThrowIfNull(buffers);
            UploadTriangleBuffers(buffers.TriangleVertexData, buffers.TriangleIndices);
            UploadLineOverlays(buffers.ContourLineData);
            UploadMarkingOverlays(buffers.GeometryMarkingLineData);
            UploadTextMarkingOverlays(buffers.TextMarkingLineData);
        }

        /// <summary>
        /// Draws triangle faces only (assumes your shader is already bound).
        /// </summary>
        public void DrawTriangles()
        {
            if (_vao != 0 && _indexCount > 0)
            {
                GL.BindVertexArray(_vao);
                GL.DrawElements(PrimitiveType.Triangles, _indexCount, DrawElementsType.UnsignedInt, 0);
                GL.BindVertexArray(0);
            }
        }

        /// <summary>
        /// Draws overlay polylines only (assumes your shader is already bound).
        /// </summary>
        public void DrawLineOverlays(float lineWidth = 2.0f)
        {
            if (_lineVao != 0 && _lineVertexCount > 0)
            {
                GL.LineWidth(Math.Clamp(lineWidth, 1.0f, 6.0f));
                GL.BindVertexArray(_lineVao);
                GL.DrawArrays(PrimitiveType.Lines, 0, _lineVertexCount);
                GL.BindVertexArray(0);
            }
        }

        /// <summary>
        /// Draws marking/etching polylines only (assumes your shader is already bound).
        /// </summary>
        public void DrawMarkingOverlays(float lineWidth = 2.0f)
        {
            if (_markingLineVao != 0 && _markingLineVertexCount > 0)
            {
                GL.LineWidth(Math.Clamp(lineWidth, 1.0f, 6.0f));
                GL.BindVertexArray(_markingLineVao);
                GL.DrawArrays(PrimitiveType.Lines, 0, _markingLineVertexCount);
                GL.BindVertexArray(0);
            }
        }

        /// <summary>
        /// Draws SI/Sn text-marking strokes separately from KO/PU geometry markings.
        /// </summary>
        public void DrawTextMarkingOverlays(float lineWidth = 2.0f)
        {
            if (_textMarkingLineVao != 0 && _textMarkingLineVertexCount > 0)
            {
                GL.LineWidth(Math.Clamp(lineWidth, 1.0f, 6.0f));
                GL.BindVertexArray(_textMarkingLineVao);
                GL.DrawArrays(PrimitiveType.Lines, 0, _textMarkingLineVertexCount);
                GL.BindVertexArray(0);
            }
        }

        /// <summary>
        /// Draws triangles and overlays.
        /// </summary>
        public void Draw()
        {
            DrawTriangles();
            DrawLineOverlays();
            DrawMarkingOverlays();
            DrawTextMarkingOverlays();
        }

        private void UploadTriangleBuffers(float[] vBuf, int[] iBuf)
        {
            if (_vao != 0)
            {
                DisposeTriangleBuffers();
            }

            _indexCount = iBuf.Length;
            _vao = GL.GenVertexArray();
            _vbo = GL.GenBuffer();
            _ebo = GL.GenBuffer();

            GL.BindVertexArray(_vao);

            GL.BindBuffer(BufferTarget.ArrayBuffer, _vbo);
            GL.BufferData(BufferTarget.ArrayBuffer, vBuf.Length * sizeof(float), vBuf, BufferUsageHint.StaticDraw);

            GL.BindBuffer(BufferTarget.ElementArrayBuffer, _ebo);
            GL.BufferData(BufferTarget.ElementArrayBuffer, iBuf.Length * sizeof(int), iBuf, BufferUsageHint.StaticDraw);

            GL.EnableVertexAttribArray(0);
            GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, 6 * sizeof(float), 0);

            GL.EnableVertexAttribArray(1);
            GL.VertexAttribPointer(1, 3, VertexAttribPointerType.Float, false, 6 * sizeof(float), 3 * sizeof(float));

            GL.BindVertexArray(0);
        }

        private void UploadLineOverlays(float[] lineData)
        {
            if (_lineVao != 0)
            {
                DisposeOverlayLineBuffers();
            }

            if (lineData.Length == 0)
            {
                _lineVertexCount = 0;
                return;
            }

            _lineVertexCount = lineData.Length / 6;
            _lineVao = GL.GenVertexArray();
            _lineVbo = GL.GenBuffer();

            GL.BindVertexArray(_lineVao);
            GL.BindBuffer(BufferTarget.ArrayBuffer, _lineVbo);
            GL.BufferData(BufferTarget.ArrayBuffer, lineData.Length * sizeof(float), lineData, BufferUsageHint.StaticDraw);

            GL.EnableVertexAttribArray(0);
            GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, 6 * sizeof(float), 0);

            GL.EnableVertexAttribArray(1);
            GL.VertexAttribPointer(1, 3, VertexAttribPointerType.Float, false, 6 * sizeof(float), 3 * sizeof(float));

            GL.BindVertexArray(0);
        }

        private void UploadMarkingOverlays(float[] lineData)
        {
            if (_markingLineVao != 0)
            {
                DisposeMarkingLineBuffers();
            }

            if (lineData.Length == 0)
            {
                _markingLineVertexCount = 0;
                return;
            }

            _markingLineVertexCount = lineData.Length / 6;
            _markingLineVao = GL.GenVertexArray();
            _markingLineVbo = GL.GenBuffer();

            GL.BindVertexArray(_markingLineVao);
            GL.BindBuffer(BufferTarget.ArrayBuffer, _markingLineVbo);
            GL.BufferData(BufferTarget.ArrayBuffer, lineData.Length * sizeof(float), lineData, BufferUsageHint.StaticDraw);

            GL.EnableVertexAttribArray(0);
            GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, 6 * sizeof(float), 0);

            GL.EnableVertexAttribArray(1);
            GL.VertexAttribPointer(1, 3, VertexAttribPointerType.Float, false, 6 * sizeof(float), 3 * sizeof(float));

            GL.BindVertexArray(0);
        }

        private void UploadTextMarkingOverlays(float[] lineData)
        {
            if (_textMarkingLineVao != 0)
            {
                DisposeTextMarkingLineBuffers();
            }

            if (lineData.Length == 0)
            {
                _textMarkingLineVertexCount = 0;
                return;
            }

            _textMarkingLineVertexCount = lineData.Length / 6;
            _textMarkingLineVao = GL.GenVertexArray();
            _textMarkingLineVbo = GL.GenBuffer();

            GL.BindVertexArray(_textMarkingLineVao);
            GL.BindBuffer(BufferTarget.ArrayBuffer, _textMarkingLineVbo);
            GL.BufferData(
                BufferTarget.ArrayBuffer,
                lineData.Length * sizeof(float),
                lineData,
                BufferUsageHint.StaticDraw);

            GL.EnableVertexAttribArray(0);
            GL.VertexAttribPointer(
                0,
                3,
                VertexAttribPointerType.Float,
                false,
                6 * sizeof(float),
                0);

            GL.EnableVertexAttribArray(1);
            GL.VertexAttribPointer(
                1,
                3,
                VertexAttribPointerType.Float,
                false,
                6 * sizeof(float),
                3 * sizeof(float));

            GL.BindVertexArray(0);
        }

        private static float[] CombineLineBuffers(params float[][] buffers)
        {
            int total = 0;
            foreach (float[] buffer in buffers)
            {
                total += buffer?.Length ?? 0;
            }

            if (total == 0)
            {
                return Array.Empty<float>();
            }

            var merged = new float[total];
            int offset = 0;
            foreach (float[] buffer in buffers)
            {
                if (buffer is null || buffer.Length == 0)
                {
                    continue;
                }

                Array.Copy(buffer, 0, merged, offset, buffer.Length);
                offset += buffer.Length;
            }

            return merged;
        }

        internal static float[] BuildFeatureEdgeOverlayBuffer(
            Mesh mesh,
            IReadOnlyList<int> sourceIndices,
            IReadOnlyList<Polyline3>? contourOverlays,
            List<(Vector3 A, Vector3 B)> inspectionEdges,
            string? debugProfileCode = null,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (mesh.Vertices.Count == 0 || sourceIndices.Count < 3)
            {
                return Array.Empty<float>();
            }

            const float minNormalLength = 1e-8f;
            const float minFeatureEdgeLength = 0.5f;
            const float minBoundaryEdgeLength = 0.04f;
            const float sharpEdgeCosineThreshold = 0.94f;
            const float edgeColorR = 1.0f;
            const float edgeColorG = 0.82f;
            const float edgeColorB = 0.26f;
            bool overlayDebug = OverlayDebugLogger.ShouldLogProfile(debugProfileCode);

            var edges = new Dictionary<EdgeKey, EdgeAccumulator>(sourceIndices.Count);
            for (int i = 0; i + 2 < sourceIndices.Count; i += 3)
            {
                if ((i & 3071) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                int ia = sourceIndices[i];
                int ib = sourceIndices[i + 1];
                int ic = sourceIndices[i + 2];

                if (!IsValidVertexIndex(mesh, ia) || !IsValidVertexIndex(mesh, ib) || !IsValidVertexIndex(mesh, ic))
                {
                    continue;
                }

                Vector3 a = mesh.Vertices[ia];
                Vector3 b = mesh.Vertices[ib];
                Vector3 c = mesh.Vertices[ic];
                Vector3 normal = Vector3.Cross(b - a, c - a);
                if (normal.LengthSquared() <= minNormalLength)
                {
                    continue;
                }

                normal = Vector3.Normalize(normal);
                AccumulateEdge(edges, a, b, normal);
                AccumulateEdge(edges, b, c, normal);
                AccumulateEdge(edges, c, a, normal);
            }

            if (edges.Count == 0)
            {
                return Array.Empty<float>();
            }

            (Vector3 boundsMin, Vector3 boundsMax) = GetBounds(mesh.Vertices);
            float boundsSpan = Vector3.Distance(boundsMin, boundsMax);
            float boundsTolerance = MathF.Max(0.2f, boundsSpan * 0.002f);
            List<OverlaySuppressionZone> contourSuppressionZones = BuildContourSuppressionZones(contourOverlays);

            var lineData = new List<float>(edges.Count * 12);
            int skippedNoBoundaryPlane = 0;
            int skippedNotFeature = 0;
            int skippedShort = 0;
            int skippedSuppressed = 0;
            int skippedSuppressedPrimary = 0;
            int skippedSuppressedNear = 0;
            int skippedSuppressedTangential = 0;
            int skippedSuppressedNearHoleBand = 0;
            int skippedSuppressedPlane = 0;
            int skippedSuppressedConnector = 0;
            int keptEdges = 0;
            int keptStrongEnvelope = 0;
            int skippedStrongEnvelopeSuppressed = 0;
            int keptIntersectingSuppression = 0;
            int keptNearSuppression = 0;
            int keptStrongNearSuppression = 0;
            int skippedSuppressedPrimaryStub = 0;
            int skippedSuppressedPrimaryStripe = 0;
            int skippedSuppressedNearStub = 0;
            int skippedSuppressedNearStripe = 0;
            const int maxNearSampleLogs = 6;
            int nearSampleLogs = 0;
            const int maxIntersectKeepLogs = 8;
            int intersectKeepLogs = 0;
            const int maxTangentialSampleLogs = 6;
            int tangentialSampleLogs = 0;
            int keptNearHoleShortEdges = 0;
            const int maxNearHoleShortEdgeLogs = 10;
            int nearHoleShortEdgeLogs = 0;

            int edgeOffset = 0;
            foreach (EdgeAccumulator edge in edges.Values)
            {
                if ((edgeOffset++ & 1023) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                int boundaryPlaneCount = CountEnvelopePlanesForEdge(edge.A, edge.B, boundsMin, boundsMax, boundsTolerance);
                if (edge.FaceCount == 1 && boundaryPlaneCount < 1)
                {
                    skippedNoBoundaryPlane++;
                    continue;
                }

                bool strongEnvelopeEdge = edge.FaceCount == 1 && boundaryPlaneCount >= 2;
                if (!strongEnvelopeEdge && !edge.IsFeatureEdge(sharpEdgeCosineThreshold))
                {
                    skippedNotFeature++;
                    continue;
                }

                inspectionEdges.Add((edge.A, edge.B));
                bool isBoundaryEnvelopeEdge = boundaryPlaneCount >= 1;
                float minEdgeLength = isBoundaryEnvelopeEdge ? minBoundaryEdgeLength : minFeatureEdgeLength;
                float edgeLength = (edge.B - edge.A).Length();
                // On a validated contour shell, a crease can be split into short pieces
                // by meshing adjacent cuts. Dropping one opens a gap in the visible rim.
                bool closedContourCrease = mesh.ContourArcSegments.HasValue && edge.FaceCount == 2;
                if (!closedContourCrease && edgeLength <= minEdgeLength)
                {
                    skippedShort++;
                    continue;
                }

                bool intersectsSuppression = TryFindIntersectingSuppressionZone(
                    edge.A,
                    edge.B,
                    contourSuppressionZones,
                    out int suppressionZoneIndex,
                    out float suppressionOverlap);
                if (intersectsSuppression)
                {
                    OverlaySuppressionZone zone = contourSuppressionZones[suppressionZoneIndex];
                    bool endpointsInside = IsPointInsideSuppressionZone(edge.A, zone) &&
                                           IsPointInsideSuppressionZone(edge.B, zone);
                    float maxSuppressedEdgeLength = MathF.Max(4.0f, zone.MaxSpan * (zone.IsConnector ? 1.15f : 2.0f));
                    bool suppressBoundaryBand = !strongEnvelopeEdge &&
                                                boundaryPlaneCount == 1 &&
                                                edgeLength <= zone.MaxSpan * 5.0f &&
                                                suppressionOverlap >= 0.55f;
                    bool suppressBoundaryNub = !strongEnvelopeEdge &&
                                                boundaryPlaneCount == 1 &&
                                                edgeLength <= zone.MaxSpan * 0.85f &&
                                                suppressionOverlap >= 0.08f;
                    bool suppressPrimaryStub = !strongEnvelopeEdge &&
                                               edgeLength <= MathF.Max(2.2f, zone.MaxSpan * 0.52f) &&
                                               suppressionOverlap >= 0.03f;
                    bool suppressPrimaryStripe = !strongEnvelopeEdge &&
                                                 !zone.IsConnector &&
                                                 boundaryPlaneCount == 1 &&
                                                 edgeLength <= zone.MaxSpan * 4.5f &&
                                                 suppressionOverlap >= 0.35f;
                    bool suppressByPrimary =
                        (edgeLength <= maxSuppressedEdgeLength && suppressionOverlap >= 0.22f) ||
                        (edgeLength <= zone.MaxSpan * 2.6f && endpointsInside) ||
                        (edgeLength <= zone.MaxSpan * 3.0f && suppressionOverlap >= 0.82f) ||
                        suppressPrimaryStripe ||
                        suppressBoundaryBand ||
                        suppressBoundaryNub ||
                        suppressPrimaryStub;
                    if (suppressByPrimary)
                    {
                        skippedSuppressed++;
                        skippedSuppressedPrimary++;
                        if (suppressPrimaryStub)
                        {
                            skippedSuppressedPrimaryStub++;
                        }

                        if (suppressPrimaryStripe)
                        {
                            skippedSuppressedPrimaryStripe++;
                        }

                        if (zone.IsConnector)
                        {
                            skippedSuppressedConnector++;
                        }
                        else
                        {
                            skippedSuppressedPlane++;
                        }

                        if (strongEnvelopeEdge)
                        {
                            skippedStrongEnvelopeSuppressed++;
                        }

                        continue;
                    }

                    keptIntersectingSuppression++;
                    if (overlayDebug && intersectKeepLogs < maxIntersectKeepLogs)
                    {
                        OverlayDebugLogger.Write(
                            $"FeatureEdge keep intersecting zone edge=({edge.A.X:F2},{edge.A.Y:F2},{edge.A.Z:F2})->({edge.B.X:F2},{edge.B.Y:F2},{edge.B.Z:F2}) " +
                            $"len={edgeLength:F3} overlap={suppressionOverlap:F3} maxSuppressedLen={maxSuppressedEdgeLength:F3} " +
                            $"zoneType={(zone.IsConnector ? "connector" : "plane")} zoneAxis={zone.PlaneAxis} zoneCoord={zone.PlaneCoordinate:F3}");
                        intersectKeepLogs++;
                    }
                }

                bool nearSuppression = TryFindNearbySuppressionZone(
                    edge.A,
                    edge.B,
                    contourSuppressionZones,
                    expansionPadding: 1.75f,
                    expansionPlaneTolerance: 0.65f,
                    out int nearZoneIndex,
                    out float nearOverlap);
                if (nearSuppression)
                {
                    OverlaySuppressionZone zone = contourSuppressionZones[nearZoneIndex];
                    float nearSuppressedLength = MathF.Max(3.5f, zone.MaxSpan * 1.45f);
                    bool suppressNearNub = !strongEnvelopeEdge &&
                                           boundaryPlaneCount == 1 &&
                                           edgeLength <= zone.MaxSpan * 0.9f &&
                                           nearOverlap >= 0.06f;
                    bool suppressNearStub = !strongEnvelopeEdge &&
                                            edgeLength <= MathF.Max(2.4f, zone.MaxSpan * 0.58f) &&
                                            nearOverlap >= 0.02f;
                    bool suppressNearStripe = !strongEnvelopeEdge &&
                                              !zone.IsConnector &&
                                              boundaryPlaneCount == 1 &&
                                              edgeLength <= zone.MaxSpan * 2.25f &&
                                              nearOverlap >= 0.04f;
                    bool suppressByNear =
                        (edgeLength <= nearSuppressedLength && nearOverlap >= 0.78f) ||
                        suppressNearStripe ||
                        suppressNearNub ||
                        suppressNearStub;
                    if (suppressByNear)
                    {
                        skippedSuppressed++;
                        skippedSuppressedNear++;
                        if (suppressNearStub)
                        {
                            skippedSuppressedNearStub++;
                        }

                        if (suppressNearStripe)
                        {
                            skippedSuppressedNearStripe++;
                        }

                        if (zone.IsConnector)
                        {
                            skippedSuppressedConnector++;
                        }
                        else
                        {
                            skippedSuppressedPlane++;
                        }

                        if (strongEnvelopeEdge)
                        {
                            skippedStrongEnvelopeSuppressed++;
                        }

                        continue;
                    }

                    keptNearSuppression++;
                    if (strongEnvelopeEdge)
                    {
                        keptStrongNearSuppression++;
                    }

                    if (overlayDebug && nearSampleLogs < maxNearSampleLogs)
                    {
                        OverlayDebugLogger.Write(
                            $"FeatureEdge nearZone keep edge=({edge.A.X:F2},{edge.A.Y:F2},{edge.A.Z:F2})->({edge.B.X:F2},{edge.B.Y:F2},{edge.B.Z:F2}) " +
                            $"len={edgeLength:F3} overlap={nearOverlap:F3} maxNearSuppressedLen={nearSuppressedLength:F3} " +
                            $"faceCount={edge.FaceCount} strongEnvelope={strongEnvelopeEdge} " +
                            $"zoneType={(zone.IsConnector ? "connector" : "plane")} zoneAxis={zone.PlaneAxis} zoneCoord={zone.PlaneCoordinate:F3}");
                        nearSampleLogs++;
                    }
                }

                // Second-pass filter for tiny tangential stubs that leak at ring endpoints.
                if (!strongEnvelopeEdge &&
                    edgeLength <= 14.0f &&
                    TryFindNearbySuppressionZone(
                        edge.A,
                        edge.B,
                        contourSuppressionZones,
                        expansionPadding: 4.5f,
                        expansionPlaneTolerance: 1.25f,
                        out int tangentialZoneIndex,
                        out float tangentialOverlap))
                {
                    OverlaySuppressionZone zone = contourSuppressionZones[tangentialZoneIndex];
                    if (ShouldSuppressTangentialHoleStub(edge.A, edge.B, edgeLength, boundaryPlaneCount, zone, tangentialOverlap))
                    {
                        skippedSuppressed++;
                        skippedSuppressedTangential++;
                        if (zone.IsConnector)
                        {
                            skippedSuppressedConnector++;
                        }
                        else
                        {
                            skippedSuppressedPlane++;
                        }

                        if (overlayDebug && tangentialSampleLogs < maxTangentialSampleLogs)
                        {
                            OverlayDebugLogger.Write(
                                $"FeatureEdge tangentialStub suppressed edge=({edge.A.X:F2},{edge.A.Y:F2},{edge.A.Z:F2})->({edge.B.X:F2},{edge.B.Y:F2},{edge.B.Z:F2}) " +
                                $"len={edgeLength:F3} overlap={tangentialOverlap:F3} planeAxis={zone.PlaneAxis} planeCoord={zone.PlaneCoordinate:F3} " +
                                $"zoneType={(zone.IsConnector ? "connector" : "plane")} zoneSpan={zone.MaxSpan:F3}");
                            tangentialSampleLogs++;
                        }

                        continue;
                    }
                }

                if (TryFindNearbySuppressionZone(
                        edge.A,
                        edge.B,
                        contourSuppressionZones,
                        expansionPadding: 6.0f,
                        expansionPlaneTolerance: 1.8f,
                        out int shortNearZoneIndex,
                        out float shortNearOverlap))
                {
                    OverlaySuppressionZone zone = contourSuppressionZones[shortNearZoneIndex];
                    float shortEdgeThreshold = MathF.Max(8.0f, zone.MaxSpan * 0.35f);

                    if (ShouldSuppressShortNearHoleBand(edge.A, edge.B, edgeLength, boundaryPlaneCount, zone, shortNearOverlap))
                    {
                        skippedSuppressed++;
                        skippedSuppressedNearHoleBand++;
                        if (zone.IsConnector)
                        {
                            skippedSuppressedConnector++;
                        }
                        else
                        {
                            skippedSuppressedPlane++;
                        }

                        continue;
                    }

                    if (edgeLength <= shortEdgeThreshold)
                    {
                        keptNearHoleShortEdges++;
                        if (overlayDebug && nearHoleShortEdgeLogs < maxNearHoleShortEdgeLogs)
                        {
                            OverlayDebugLogger.Write(
                                $"FeatureEdge short-near-hole kept edge=({edge.A.X:F2},{edge.A.Y:F2},{edge.A.Z:F2})->({edge.B.X:F2},{edge.B.Y:F2},{edge.B.Z:F2}) " +
                                $"len={edgeLength:F3} overlap={shortNearOverlap:F3} boundaryPlanes={boundaryPlaneCount} strongEnvelope={strongEnvelopeEdge} " +
                                $"zoneType={(zone.IsConnector ? "connector" : "plane")} zoneAxis={zone.PlaneAxis} zoneCoord={zone.PlaneCoordinate:F3} zoneSpan={zone.MaxSpan:F3}");
                            nearHoleShortEdgeLogs++;
                        }
                    }
                }

                AddLineVertex(lineData, edge.A, edgeColorR, edgeColorG, edgeColorB);
                AddLineVertex(lineData, edge.B, edgeColorR, edgeColorG, edgeColorB);
                keptEdges++;
                if (strongEnvelopeEdge)
                {
                    keptStrongEnvelope++;
                }
            }

            if (overlayDebug)
            {
                int connectorZoneCount = contourSuppressionZones.Count(zone => zone.IsConnector);
                OverlayDebugLogger.Write(
                    $"FeatureEdge overlay edges={edges.Count} zones={contourSuppressionZones.Count} kept={keptEdges} " +
                    $"skipNoBoundary={skippedNoBoundaryPlane} skipNotFeature={skippedNotFeature} " +
                    $"skipShort={skippedShort} skipSuppressed={skippedSuppressed} " +
                    $"skipSuppressedPrimary={skippedSuppressedPrimary} skipSuppressedNear={skippedSuppressedNear} " +
                    $"skipSuppressedTangential={skippedSuppressedTangential} " +
                    $"skipSuppressedNearHoleBand={skippedSuppressedNearHoleBand} " +
                    $"skipSuppressedPrimaryStub={skippedSuppressedPrimaryStub} skipSuppressedPrimaryStripe={skippedSuppressedPrimaryStripe} " +
                    $"skipSuppressedNearStub={skippedSuppressedNearStub} skipSuppressedNearStripe={skippedSuppressedNearStripe} " +
                    $"skipSuppressedPlane={skippedSuppressedPlane} skipSuppressedConnector={skippedSuppressedConnector} " +
                    $"keptStrongEnvelope={keptStrongEnvelope} skipStrongSuppressed={skippedStrongEnvelopeSuppressed} " +
                    $"keptIntersectingSuppression={keptIntersectingSuppression} " +
                    $"keptNearSuppression={keptNearSuppression} keptStrongNearSuppression={keptStrongNearSuppression} " +
                    $"keptNearHoleShortEdges={keptNearHoleShortEdges} " +
                    $"connectorZones={connectorZoneCount} " +
                    $"boundsSpan={boundsSpan:F3}");

                int zoneLogCount = Math.Min(8, contourSuppressionZones.Count);
                for (int i = 0; i < zoneLogCount; i++)
                {
                    OverlaySuppressionZone zone = contourSuppressionZones[i];
                    OverlayDebugLogger.Write(
                        $"FeatureEdge zone[{i}] type={(zone.IsConnector ? "connector" : "plane")} axis={zone.PlaneAxis} " +
                        $"coord={zone.PlaneCoordinate:F3} tol={zone.PlaneTolerance:F3} " +
                        $"padding={zone.Padding:F3} span={zone.MaxSpan:F3} min=({zone.Min.X:F2},{zone.Min.Y:F2},{zone.Min.Z:F2}) " +
                        $"max=({zone.Max.X:F2},{zone.Max.Y:F2},{zone.Max.Z:F2})");
                }
            }

            return lineData.Count == 0 ? Array.Empty<float>() : lineData.ToArray();
        }

        private static bool ShouldSuppressTangentialHoleStub(
            Vector3 a,
            Vector3 b,
            float edgeLength,
            int boundaryPlaneCount,
            OverlaySuppressionZone zone,
            float overlapRatio)
        {
            if (zone.IsConnector)
            {
                return false;
            }

            if (boundaryPlaneCount > 1)
            {
                return false;
            }

            float planeSlack = zone.PlaneTolerance + MathF.Max(0.8f, zone.MaxSpan * 0.06f);
            if (MathF.Abs(GetAxisValue(a, zone.PlaneAxis) - zone.PlaneCoordinate) > planeSlack ||
                MathF.Abs(GetAxisValue(b, zone.PlaneAxis) - zone.PlaneCoordinate) > planeSlack)
            {
                return false;
            }

            float maxTangentialLength = MathF.Max(2.4f, zone.MaxSpan * 0.44f);
            if (edgeLength > maxTangentialLength)
            {
                return false;
            }

            Vector2 pa = ProjectPointToZoneFootprint(a, zone.PlaneAxis);
            Vector2 pb = ProjectPointToZoneFootprint(b, zone.PlaneAxis);
            Vector2 midpoint = (pa + pb) * 0.5f;
            Vector2 direction = pb - pa;
            float directionLength = direction.Length();
            if (directionLength <= 1e-5f)
            {
                return true;
            }

            GetZoneFootprintExtents(zone, out float minU, out float maxU, out float minV, out float maxV);
            float radiusU = MathF.Max(0.35f, (maxU - minU) * 0.5f);
            float radiusV = MathF.Max(0.35f, (maxV - minV) * 0.5f);
            Vector2 center = new((minU + maxU) * 0.5f, (minV + maxV) * 0.5f);

            float rhoMid = ComputeNormalizedEllipseRadius(midpoint, center, radiusU, radiusV);
            float rhoA = ComputeNormalizedEllipseRadius(pa, center, radiusU, radiusV);
            float rhoB = ComputeNormalizedEllipseRadius(pb, center, radiusU, radiusV);

            float ringBand = MathF.Max(0.22f, MathF.Min(0.64f, 0.14f + zone.MaxSpan * 0.004f));
            bool nearRing = MathF.Abs(rhoMid - 1f) <= ringBand ||
                            MathF.Abs(rhoA - 1f) <= ringBand ||
                            MathF.Abs(rhoB - 1f) <= ringBand;
            if (!nearRing)
            {
                return false;
            }

            Vector2 radial = midpoint - center;
            float radialLength = radial.Length();
            if (radialLength <= 1e-4f)
            {
                return false;
            }

            float tangency = MathF.Abs(Vector2.Dot(direction / directionLength, radial / radialLength));
            if (tangency > 0.45f)
            {
                return false;
            }

            // Require at least slight overlap with the expanded suppression prism to avoid distant false positives.
            return overlapRatio >= 0.01f || edgeLength <= MathF.Max(1.8f, zone.MaxSpan * 0.2f);
        }

        private static bool ShouldSuppressShortNearHoleBand(
            Vector3 a,
            Vector3 b,
            float edgeLength,
            int boundaryPlaneCount,
            OverlaySuppressionZone zone,
            float overlapRatio)
        {
            if (zone.IsConnector || boundaryPlaneCount != 1)
            {
                return false;
            }

            if (overlapRatio < 0.85f)
            {
                return false;
            }

            float planeSlack = zone.PlaneTolerance + MathF.Max(0.8f, zone.MaxSpan * 0.04f);
            if (MathF.Abs(GetAxisValue(a, zone.PlaneAxis) - zone.PlaneCoordinate) > planeSlack ||
                MathF.Abs(GetAxisValue(b, zone.PlaneAxis) - zone.PlaneCoordinate) > planeSlack)
            {
                return false;
            }

            float maxLength = MathF.Max(5.2f, zone.MaxSpan * 0.62f);
            if (edgeLength > maxLength)
            {
                return false;
            }

            return true;
        }

        private static Vector2 ProjectPointToZoneFootprint(Vector3 point, int planeAxis)
        {
            return planeAxis switch
            {
                0 => new Vector2(point.Y, point.Z),
                1 => new Vector2(point.X, point.Z),
                _ => new Vector2(point.X, point.Y)
            };
        }

        private static void GetZoneFootprintExtents(
            OverlaySuppressionZone zone,
            out float minU,
            out float maxU,
            out float minV,
            out float maxV)
        {
            switch (zone.PlaneAxis)
            {
                case 0:
                    minU = zone.Min.Y;
                    maxU = zone.Max.Y;
                    minV = zone.Min.Z;
                    maxV = zone.Max.Z;
                    break;
                case 1:
                    minU = zone.Min.X;
                    maxU = zone.Max.X;
                    minV = zone.Min.Z;
                    maxV = zone.Max.Z;
                    break;
                default:
                    minU = zone.Min.X;
                    maxU = zone.Max.X;
                    minV = zone.Min.Y;
                    maxV = zone.Max.Y;
                    break;
            }
        }

        private static float ComputeNormalizedEllipseRadius(Vector2 point, Vector2 center, float radiusU, float radiusV)
        {
            float du = (point.X - center.X) / radiusU;
            float dv = (point.Y - center.Y) / radiusV;
            return MathF.Sqrt(du * du + dv * dv);
        }

        private static bool IsValidVertexIndex(Mesh mesh, int index) => index >= 0 && index < mesh.Vertices.Count;

        private static (Vector3 min, Vector3 max) GetBounds(IReadOnlyList<Vector3> points)
        {
            if (points.Count == 0)
            {
                return (Vector3.Zero, Vector3.Zero);
            }

            float minX = float.MaxValue;
            float minY = float.MaxValue;
            float minZ = float.MaxValue;
            float maxX = float.MinValue;
            float maxY = float.MinValue;
            float maxZ = float.MinValue;

            for (int i = 0; i < points.Count; i++)
            {
                Vector3 p = points[i];
                minX = MathF.Min(minX, p.X);
                minY = MathF.Min(minY, p.Y);
                minZ = MathF.Min(minZ, p.Z);
                maxX = MathF.Max(maxX, p.X);
                maxY = MathF.Max(maxY, p.Y);
                maxZ = MathF.Max(maxZ, p.Z);
            }

            return (new Vector3(minX, minY, minZ), new Vector3(maxX, maxY, maxZ));
        }

        private static int CountEnvelopePlanesForEdge(
            Vector3 a,
            Vector3 b,
            Vector3 boundsMin,
            Vector3 boundsMax,
            float tolerance)
        {
            bool nearMinX = MathF.Abs(a.X - boundsMin.X) <= tolerance && MathF.Abs(b.X - boundsMin.X) <= tolerance;
            bool nearMaxX = MathF.Abs(a.X - boundsMax.X) <= tolerance && MathF.Abs(b.X - boundsMax.X) <= tolerance;
            bool nearMinY = MathF.Abs(a.Y - boundsMin.Y) <= tolerance && MathF.Abs(b.Y - boundsMin.Y) <= tolerance;
            bool nearMaxY = MathF.Abs(a.Y - boundsMax.Y) <= tolerance && MathF.Abs(b.Y - boundsMax.Y) <= tolerance;
            bool nearMinZ = MathF.Abs(a.Z - boundsMin.Z) <= tolerance && MathF.Abs(b.Z - boundsMin.Z) <= tolerance;
            bool nearMaxZ = MathF.Abs(a.Z - boundsMax.Z) <= tolerance && MathF.Abs(b.Z - boundsMax.Z) <= tolerance;

            int count = 0;
            if (nearMinX) count++;
            if (nearMaxX) count++;
            if (nearMinY) count++;
            if (nearMaxY) count++;
            if (nearMinZ) count++;
            if (nearMaxZ) count++;
            return count;
        }

        private static List<OverlaySuppressionZone> BuildContourSuppressionZones(IReadOnlyList<Polyline3>? contourOverlays)
        {
            if (contourOverlays is null || contourOverlays.Count == 0)
            {
                return new List<OverlaySuppressionZone>();
            }

            var segments = new List<(Vector3 A, Vector3 B, QuantizedPoint KeyA, QuantizedPoint KeyB)>();
            for (int i = 0; i < contourOverlays.Count; i++)
            {
                Polyline3 polyline = contourOverlays[i];
                if (polyline.Points.Count < 2)
                {
                    continue;
                }

                for (int p = 0; p < polyline.Points.Count - 1; p++)
                {
                    Vector3 a = polyline.Points[p];
                    Vector3 b = polyline.Points[p + 1];
                    segments.Add((a, b, new QuantizedPoint(a), new QuantizedPoint(b)));
                }

                if (polyline.Closed)
                {
                    Vector3 a = polyline.Points[^1];
                    Vector3 b = polyline.Points[0];
                    segments.Add((a, b, new QuantizedPoint(a), new QuantizedPoint(b)));
                }
            }

            if (segments.Count == 0)
            {
                return new List<OverlaySuppressionZone>();
            }

            var pointToSegmentMap = new Dictionary<QuantizedPoint, List<int>>(segments.Count * 2);
            for (int i = 0; i < segments.Count; i++)
            {
                AddSegmentIndex(pointToSegmentMap, segments[i].KeyA, i);
                AddSegmentIndex(pointToSegmentMap, segments[i].KeyB, i);
            }

            var zones = new List<OverlaySuppressionZone>();
            var visited = new bool[segments.Count];
            var queue = new Queue<int>();
            var uniquePoints = new Dictionary<QuantizedPoint, Vector3>();

            for (int i = 0; i < segments.Count; i++)
            {
                if (visited[i])
                {
                    continue;
                }

                visited[i] = true;
                queue.Enqueue(i);
                uniquePoints.Clear();

                while (queue.Count > 0)
                {
                    int segmentIndex = queue.Dequeue();
                    var segment = segments[segmentIndex];
                    if (!uniquePoints.ContainsKey(segment.KeyA))
                    {
                        uniquePoints.Add(segment.KeyA, segment.A);
                    }

                    if (!uniquePoints.ContainsKey(segment.KeyB))
                    {
                        uniquePoints.Add(segment.KeyB, segment.B);
                    }

                    EnqueueConnectedSegments(segment.KeyA, pointToSegmentMap, visited, queue);
                    EnqueueConnectedSegments(segment.KeyB, pointToSegmentMap, visited, queue);
                }

                if (uniquePoints.Count < 6)
                {
                    continue;
                }

                (Vector3 min, Vector3 max) = GetBounds(uniquePoints.Values.ToList());
                Vector3 span = max - min;
                float maxSpan = MathF.Max(span.X, MathF.Max(span.Y, span.Z));
                if (maxSpan <= 0.5f)
                {
                    continue;
                }

                int thinAxis = GetThinAxis(span);
                float thinSpan = GetAxisValue(span, thinAxis);
                if (thinSpan > maxSpan * 0.45f)
                {
                    continue;
                }

                float planeCoord = (GetAxisValue(min, thinAxis) + GetAxisValue(max, thinAxis)) * 0.5f;
                float planeTolerance = MathF.Max(1.15f, thinSpan * 1.2f + 0.35f);
                float padding = ResolveSuppressionZonePadding(maxSpan);
                zones.Add(new OverlaySuppressionZone(min, max, thinAxis, planeCoord, planeTolerance, padding, maxSpan, false));
            }

            int baseZoneCount = zones.Count;
            const float minConnectorAxisGap = 0.2f;
            const float maxConnectorAxisGap = 40f;
            for (int i = 0; i < baseZoneCount; i++)
            {
                OverlaySuppressionZone a = zones[i];
                for (int j = i + 1; j < baseZoneCount; j++)
                {
                    OverlaySuppressionZone b = zones[j];
                    if (a.PlaneAxis != b.PlaneAxis)
                    {
                        continue;
                    }

                    float axisGap = MathF.Abs(a.PlaneCoordinate - b.PlaneCoordinate);
                    if (axisGap < minConnectorAxisGap || axisGap > maxConnectorAxisGap)
                    {
                        continue;
                    }

                    if (!HasMatchingFootprint(a, b))
                    {
                        continue;
                    }

                    Vector3 min = Vector3.Min(a.Min, b.Min);
                    Vector3 max = Vector3.Max(a.Max, b.Max);
                    float planeCoord = (a.PlaneCoordinate + b.PlaneCoordinate) * 0.5f;
                    float planeTolerance = axisGap * 0.5f + MathF.Max(a.PlaneTolerance, b.PlaneTolerance) * 0.85f;
                    float maxSpan = MathF.Max(a.MaxSpan, b.MaxSpan);
                    float padding = MathF.Max(2.2f, ResolveSuppressionZonePadding(maxSpan) * 0.9f);
                    zones.Add(new OverlaySuppressionZone(min, max, a.PlaneAxis, planeCoord, planeTolerance, padding, maxSpan, true));
                }
            }

            return zones;
        }

        private static float ResolveSuppressionZonePadding(float maxSpan)
        {
            if (maxSpan <= 30f)
            {
                return MathF.Max(2.2f, maxSpan * 0.56f);
            }

            if (maxSpan >= 60f)
            {
                return MathF.Max(4.5f, maxSpan * 0.24f);
            }

            float t = (maxSpan - 30f) / 30f;
            float scale = 0.56f + (0.24f - 0.56f) * t;
            return MathF.Max(2.2f, maxSpan * scale);
        }

        private static bool HasMatchingFootprint(OverlaySuppressionZone a, OverlaySuppressionZone b)
        {
            float footprintTolerance = MathF.Max(1.2f, MathF.Max(a.MaxSpan, b.MaxSpan) * 0.2f);
            for (int axis = 0; axis < 3; axis++)
            {
                if (axis == a.PlaneAxis)
                {
                    continue;
                }

                float minA = GetAxisValue(a.Min, axis);
                float maxA = GetAxisValue(a.Max, axis);
                float minB = GetAxisValue(b.Min, axis);
                float maxB = GetAxisValue(b.Max, axis);
                if (MathF.Abs(minA - minB) > footprintTolerance || MathF.Abs(maxA - maxB) > footprintTolerance)
                {
                    return false;
                }
            }

            return true;
        }

        private static void AddSegmentIndex(
            Dictionary<QuantizedPoint, List<int>> pointToSegmentMap,
            QuantizedPoint key,
            int segmentIndex)
        {
            if (!pointToSegmentMap.TryGetValue(key, out List<int>? indices))
            {
                indices = new List<int>(4);
                pointToSegmentMap[key] = indices;
            }

            indices.Add(segmentIndex);
        }

        private static void EnqueueConnectedSegments(
            QuantizedPoint key,
            Dictionary<QuantizedPoint, List<int>> pointToSegmentMap,
            bool[] visited,
            Queue<int> queue)
        {
            if (!pointToSegmentMap.TryGetValue(key, out List<int>? indices))
            {
                return;
            }

            for (int i = 0; i < indices.Count; i++)
            {
                int index = indices[i];
                if (visited[index])
                {
                    continue;
                }

                visited[index] = true;
                queue.Enqueue(index);
            }
        }

        private static bool IsSuppressedByContourZone(
            Vector3 a,
            Vector3 b,
            IReadOnlyList<OverlaySuppressionZone> suppressionZones)
        {
            if (suppressionZones.Count == 0)
            {
                return false;
            }

            for (int i = 0; i < suppressionZones.Count; i++)
            {
                OverlaySuppressionZone zone = suppressionZones[i];
                if (!IntersectsSuppressionZone(a, b, zone))
                {
                    continue;
                }

                return true;
            }

            return false;
        }

        private static bool TryFindIntersectingSuppressionZone(
            Vector3 a,
            Vector3 b,
            IReadOnlyList<OverlaySuppressionZone> suppressionZones,
            out int zoneIndex,
            out float overlapRatio)
        {
            for (int i = 0; i < suppressionZones.Count; i++)
            {
                OverlaySuppressionZone zone = suppressionZones[i];
                if (TryGetSegmentSuppressionOverlap(a, b, zone, out float overlap))
                {
                    zoneIndex = i;
                    overlapRatio = overlap;
                    return true;
                }
            }

            zoneIndex = -1;
            overlapRatio = 0f;
            return false;
        }

        private static bool TryFindNearbySuppressionZone(
            Vector3 a,
            Vector3 b,
            IReadOnlyList<OverlaySuppressionZone> suppressionZones,
            float expansionPadding,
            float expansionPlaneTolerance,
            out int zoneIndex,
            out float overlapRatio)
        {
            for (int i = 0; i < suppressionZones.Count; i++)
            {
                OverlaySuppressionZone zone = suppressionZones[i];
                if (!TryGetSegmentSuppressionOverlap(
                    a,
                    b,
                    zone,
                    out float overlap,
                    expansionPadding,
                    expansionPlaneTolerance))
                {
                    continue;
                }

                zoneIndex = i;
                overlapRatio = overlap;
                return true;
            }

            zoneIndex = -1;
            overlapRatio = 0f;
            return false;
        }

        private static bool IntersectsSuppressionZone(Vector3 a, Vector3 b, OverlaySuppressionZone zone)
        {
            return TryGetSegmentSuppressionOverlap(a, b, zone, out _);
        }

        private static bool TryGetSegmentSuppressionOverlap(
            Vector3 a,
            Vector3 b,
            OverlaySuppressionZone zone,
            out float overlapRatio,
            float extraPadding = 0f,
            float extraPlaneTolerance = 0f)
        {
            overlapRatio = 0f;
            if (!SegmentOverlapsSuppressionAabb(a, b, zone, extraPadding, extraPlaneTolerance))
            {
                return false;
            }

            GetSuppressionZoneBounds(
                zone,
                out float minX,
                out float maxX,
                out float minY,
                out float maxY,
                out float minZ,
                out float maxZ,
                extraPadding,
                extraPlaneTolerance);

            if (!TryClipSegmentToAabb(a, b, minX, maxX, minY, maxY, minZ, maxZ, out float tMin, out float tMax))
            {
                return false;
            }

            overlapRatio = Math.Clamp(tMax - tMin, 0f, 1f);
            return overlapRatio > 1e-4f;
        }

        private static bool SegmentOverlapsSuppressionAabb(
            Vector3 a,
            Vector3 b,
            OverlaySuppressionZone zone,
            float extraPadding = 0f,
            float extraPlaneTolerance = 0f)
        {
            GetSuppressionZoneBounds(
                zone,
                out float minX,
                out float maxX,
                out float minY,
                out float maxY,
                out float minZ,
                out float maxZ,
                extraPadding,
                extraPlaneTolerance);

            for (int axis = 0; axis < 3; axis++)
            {
                float segMin = MathF.Min(GetAxisValue(a, axis), GetAxisValue(b, axis));
                float segMax = MathF.Max(GetAxisValue(a, axis), GetAxisValue(b, axis));
                float zoneMin = axis switch
                {
                    0 => minX,
                    1 => minY,
                    _ => minZ
                };
                float zoneMax = axis switch
                {
                    0 => maxX,
                    1 => maxY,
                    _ => maxZ
                };

                if (segMax < zoneMin || segMin > zoneMax)
                {
                    return false;
                }
            }

            return true;
        }

        private static bool IsPointInsideSuppressionZone(Vector3 point, OverlaySuppressionZone zone)
        {
            GetSuppressionZoneBounds(
                zone,
                out float minX,
                out float maxX,
                out float minY,
                out float maxY,
                out float minZ,
                out float maxZ);

            if (point.X < minX || point.X > maxX)
            {
                return false;
            }

            if (point.Y < minY || point.Y > maxY)
            {
                return false;
            }

            if (point.Z < minZ || point.Z > maxZ)
            {
                return false;
            }

            return true;
        }

        private static void GetSuppressionZoneBounds(
            OverlaySuppressionZone zone,
            out float minX,
            out float maxX,
            out float minY,
            out float maxY,
            out float minZ,
            out float maxZ,
            float extraPadding = 0f,
            float extraPlaneTolerance = 0f)
        {
            minX = maxX = minY = maxY = minZ = maxZ = 0f;
            for (int axis = 0; axis < 3; axis++)
            {
                float min;
                float max;
                if (axis == zone.PlaneAxis)
                {
                    float planeTol = zone.PlaneTolerance + extraPlaneTolerance;
                    min = zone.PlaneCoordinate - planeTol;
                    max = zone.PlaneCoordinate + planeTol;
                }
                else
                {
                    float pad = zone.Padding + extraPadding;
                    min = GetAxisValue(zone.Min, axis) - pad;
                    max = GetAxisValue(zone.Max, axis) + pad;
                }

                switch (axis)
                {
                    case 0:
                        minX = min;
                        maxX = max;
                        break;
                    case 1:
                        minY = min;
                        maxY = max;
                        break;
                    default:
                        minZ = min;
                        maxZ = max;
                        break;
                }
            }
        }

        private static bool SegmentIntersectsAabb(
            Vector3 a,
            Vector3 b,
            float minX,
            float maxX,
            float minY,
            float maxY,
            float minZ,
            float maxZ)
        {
            return TryClipSegmentToAabb(a, b, minX, maxX, minY, maxY, minZ, maxZ, out _, out _);
        }

        private static bool TryClipSegmentToAabb(
            Vector3 a,
            Vector3 b,
            float minX,
            float maxX,
            float minY,
            float maxY,
            float minZ,
            float maxZ,
            out float tMin,
            out float tMax)
        {
            const float epsilon = 1e-6f;
            Vector3 direction = b - a;
            tMin = 0f;
            tMax = 1f;

            if (!ClipSegmentAxis(a.X, direction.X, minX, maxX, ref tMin, ref tMax, epsilon))
            {
                return false;
            }

            if (!ClipSegmentAxis(a.Y, direction.Y, minY, maxY, ref tMin, ref tMax, epsilon))
            {
                return false;
            }

            if (!ClipSegmentAxis(a.Z, direction.Z, minZ, maxZ, ref tMin, ref tMax, epsilon))
            {
                return false;
            }

            if (tMax < tMin || tMax < 0f || tMin > 1f)
            {
                return false;
            }

            tMin = MathF.Max(0f, tMin);
            tMax = MathF.Min(1f, tMax);
            return tMax >= tMin;
        }

        private static bool ClipSegmentAxis(
            float origin,
            float delta,
            float min,
            float max,
            ref float tMin,
            ref float tMax,
            float epsilon)
        {
            if (MathF.Abs(delta) <= epsilon)
            {
                return origin >= min && origin <= max;
            }

            float inv = 1f / delta;
            float t1 = (min - origin) * inv;
            float t2 = (max - origin) * inv;
            if (t1 > t2)
            {
                (t1, t2) = (t2, t1);
            }

            tMin = MathF.Max(tMin, t1);
            tMax = MathF.Min(tMax, t2);
            return tMax >= tMin;
        }

        private static int GetThinAxis(Vector3 span)
        {
            if (span.X <= span.Y && span.X <= span.Z)
            {
                return 0;
            }

            if (span.Y <= span.Z)
            {
                return 1;
            }

            return 2;
        }

        private static float GetAxisValue(Vector3 point, int axis)
        {
            return axis switch
            {
                0 => point.X,
                1 => point.Y,
                _ => point.Z
            };
        }

        private static void AccumulateEdge(Dictionary<EdgeKey, EdgeAccumulator> edges, Vector3 a, Vector3 b, Vector3 faceNormal)
        {
            EdgeKey key = EdgeKey.Create(a, b);
            if (!edges.TryGetValue(key, out EdgeAccumulator? accumulator))
            {
                edges[key] = new EdgeAccumulator(a, b, faceNormal);
                return;
            }

            accumulator.AddFace(faceNormal);
        }

        private static float[] BuildLineOverlayBuffer(
            IReadOnlyList<Polyline3>? overlays,
            float r,
            float g,
            float b,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (overlays is null || overlays.Count == 0)
            {
                return Array.Empty<float>();
            }

            int segmentCount = 0;
            foreach (Polyline3 polyline in overlays)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (polyline.Points.Count < 2)
                {
                    continue;
                }

                segmentCount += polyline.Points.Count - 1;
                if (polyline.Closed)
                {
                    segmentCount++;
                }
            }

            var data = new List<float>(segmentCount * 12);
            foreach (Polyline3 polyline in overlays)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (polyline.Points.Count < 2)
                {
                    continue;
                }

                for (int i = 0; i < polyline.Points.Count - 1; i++)
                {
                    AddLineVertex(data, polyline.Points[i], r, g, b);
                    AddLineVertex(data, polyline.Points[i + 1], r, g, b);
                }

                if (polyline.Closed)
                {
                    AddLineVertex(data, polyline.Points[^1], r, g, b);
                    AddLineVertex(data, polyline.Points[0], r, g, b);
                }
            }

            return data.ToArray();
        }

        private static void AddLineVertex(List<float> buffer, Vector3 p, float r, float g, float b)
        {
            buffer.Add(p.X);
            buffer.Add(p.Y);
            buffer.Add(p.Z);
            buffer.Add(r);
            buffer.Add(g);
            buffer.Add(b);
        }

        private readonly struct QuantizedPoint : IComparable<QuantizedPoint>
        {
            private const float Precision = 200f;

            public QuantizedPoint(Vector3 point)
            {
                X = (int)MathF.Round(point.X * Precision);
                Y = (int)MathF.Round(point.Y * Precision);
                Z = (int)MathF.Round(point.Z * Precision);
            }

            public int X { get; }
            public int Y { get; }
            public int Z { get; }

            public int CompareTo(QuantizedPoint other)
            {
                int x = X.CompareTo(other.X);
                if (x != 0)
                {
                    return x;
                }

                int y = Y.CompareTo(other.Y);
                if (y != 0)
                {
                    return y;
                }

                return Z.CompareTo(other.Z);
            }
        }

        private readonly struct EdgeKey : IEquatable<EdgeKey>
        {
            private EdgeKey(QuantizedPoint a, QuantizedPoint b)
            {
                A = a;
                B = b;
            }

            public QuantizedPoint A { get; }
            public QuantizedPoint B { get; }

            public static EdgeKey Create(Vector3 p0, Vector3 p1)
            {
                QuantizedPoint a = new(p0);
                QuantizedPoint b = new(p1);
                return a.CompareTo(b) <= 0 ? new EdgeKey(a, b) : new EdgeKey(b, a);
            }

            public bool Equals(EdgeKey other) => A.Equals(other.A) && B.Equals(other.B);
            public override bool Equals(object? obj) => obj is EdgeKey other && Equals(other);
            public override int GetHashCode() => HashCode.Combine(A, B);
        }

        private sealed class EdgeAccumulator
        {
            private const float NormalMergeCosineThreshold = 0.9995f;

            public EdgeAccumulator(Vector3 a, Vector3 b, Vector3 firstNormal)
            {
                A = a;
                B = b;
                DistinctNormals = new List<Vector3>(4) { firstNormal };
                FaceCount = 1;
            }

            public Vector3 A { get; }
            public Vector3 B { get; }
            public int FaceCount { get; private set; }
            private List<Vector3> DistinctNormals { get; }

            public void AddFace(Vector3 normal)
            {
                FaceCount++;
                foreach (Vector3 existing in DistinctNormals)
                {
                    float dot = MathF.Abs(Vector3.Dot(existing, normal));
                    if (dot >= NormalMergeCosineThreshold)
                    {
                        return;
                    }
                }

                if (DistinctNormals.Count < 4)
                {
                    DistinctNormals.Add(normal);
                }
            }

            public bool IsFeatureEdge(float sharpEdgeCosineThreshold)
            {
                // Keep true part boundaries and classify all multi-face sharp edges.
                if (FaceCount == 1)
                {
                    return true;
                }

                if (FaceCount < 2 || DistinctNormals.Count < 2)
                {
                    return false;
                }

                float minDot = 1f;
                for (int i = 0; i < DistinctNormals.Count; i++)
                {
                    for (int j = i + 1; j < DistinctNormals.Count; j++)
                    {
                        float dot = MathF.Abs(Vector3.Dot(DistinctNormals[i], DistinctNormals[j]));
                        minDot = MathF.Min(minDot, dot);
                    }
                }

                return minDot < sharpEdgeCosineThreshold;
            }
        }

        private readonly struct OverlaySuppressionZone
        {
            public OverlaySuppressionZone(
                Vector3 min,
                Vector3 max,
                int planeAxis,
                float planeCoordinate,
                float planeTolerance,
                float padding,
                float maxSpan,
                bool isConnector)
            {
                Min = min;
                Max = max;
                PlaneAxis = planeAxis;
                PlaneCoordinate = planeCoordinate;
                PlaneTolerance = planeTolerance;
                Padding = padding;
                MaxSpan = maxSpan;
                IsConnector = isConnector;
            }

            public Vector3 Min { get; }
            public Vector3 Max { get; }
            public int PlaneAxis { get; }
            public float PlaneCoordinate { get; }
            public float PlaneTolerance { get; }
            public float Padding { get; }
            public float MaxSpan { get; }
            public bool IsConnector { get; }
        }

        private void DisposeTriangleBuffers()
        {
            if (_ebo != 0)
            {
                GL.DeleteBuffer(_ebo);
            }

            if (_vbo != 0)
            {
                GL.DeleteBuffer(_vbo);
            }

            if (_vao != 0)
            {
                GL.DeleteVertexArray(_vao);
            }

            _ebo = 0;
            _vbo = 0;
            _vao = 0;
            _indexCount = 0;
        }

        private void DisposeOverlayLineBuffers()
        {
            if (_lineVbo != 0)
            {
                GL.DeleteBuffer(_lineVbo);
            }

            if (_lineVao != 0)
            {
                GL.DeleteVertexArray(_lineVao);
            }

            _lineVbo = 0;
            _lineVao = 0;
            _lineVertexCount = 0;
        }

        private void DisposeMarkingLineBuffers()
        {
            if (_markingLineVbo != 0)
            {
                GL.DeleteBuffer(_markingLineVbo);
            }

            if (_markingLineVao != 0)
            {
                GL.DeleteVertexArray(_markingLineVao);
            }

            _markingLineVbo = 0;
            _markingLineVao = 0;
            _markingLineVertexCount = 0;
        }

        private void DisposeTextMarkingLineBuffers()
        {
            if (_textMarkingLineVbo != 0)
            {
                GL.DeleteBuffer(_textMarkingLineVbo);
            }

            if (_textMarkingLineVao != 0)
            {
                GL.DeleteVertexArray(_textMarkingLineVao);
            }

            _textMarkingLineVbo = 0;
            _textMarkingLineVao = 0;
            _textMarkingLineVertexCount = 0;
        }

        private void DisposeBuffers()
        {
            DisposeTriangleBuffers();
            DisposeOverlayLineBuffers();
            DisposeMarkingLineBuffers();
            DisposeTextMarkingLineBuffers();
        }

        public void Dispose()
        {
            DisposeBuffers();
            GC.SuppressFinalize(this);
        }
    }
}
