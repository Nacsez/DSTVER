using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using OpenTK.Mathematics;
using OpenTK.Graphics.OpenGL4;

namespace DSTVER.Core.Rendering
{
    public class ProfileRender
    {
        /// <summary>
        /// Unprojects a screen-space point into world space.
        /// </summary>
        /// <param name="screenPos">Screen-space coordinates (X, Y in pixels, Z in [0,1]).</param>
        /// <param name="view">The view matrix.</param>
        /// <param name="projection">The projection matrix.</param>
        /// <param name="viewport">The viewport rectangle.</param>
        /// <returns>The unprojected world-space coordinate.</returns>
        public static Vector3 UnProject(Vector3 screenPos, Matrix4 view, Matrix4 projection, Rectangle viewport)
        {
            // Convert screen coordinates to normalized device coordinates.
            Vector4 ndc = new Vector4();
            ndc.X = (screenPos.X - viewport.X) / viewport.Width * 2.0f - 1.0f;
            ndc.Y = (screenPos.Y - viewport.Y) / viewport.Height * 2.0f - 1.0f;
            ndc.Z = 2.0f * screenPos.Z - 1.0f;
            ndc.W = 1.0f;

            // Compute combined projection-view matrix and invert it.
            Matrix4 projView = projection * view;
            Matrix4 invProjView = Matrix4.Invert(projView);

            // Explicitly use the Matrix4 overload.
            Vector4 world = invProjView * ndc;

            // Perform perspective divide.
            if (world.W != 0.0f)
            {
                world.X /= world.W;
                world.Y /= world.W;
                world.Z /= world.W;
            }

            return new Vector3(world.X, world.Y, world.Z);
        }

        public static class CalculateVerticesCount
        {
            /// <summary>
            /// Decides which profile we are are rendering and sends the required parameters to the Draw###() functions.
            /// </summary>
            /// <param name="headerizer.NbLength">array1[10] = Line 11 in file</param>
            /// <param name="headerizer.NbProfileHeight">array1[11] = Line 12 in file</param>
            /// <param name="headerizer.NbFlangeWidth">array1[12] = Line 13 in file</param>
            /// <param name="headerizer.NbFlangeThickness">array1[13] = Line 14 in file</param>
            /// <param name="headerizer.NbWebThickness">array1[14] = Line 15 in file</param>
            /// <param name="headerizer.NbRadius">array1[15] = Line 16 in file</param>
            public static (float[] vertices, int vertexCount) RenderProfile(string StcodeProfile, float NbLength, float NbWebThickness, float NbFlangeWidth, float NbProfileHeight, float NbFlangeThickness)
            {
                switch (StcodeProfile)
                {
                    case "I":
                        (float[] iBeamGeometry, int iBeamVertexCount) = DrawIbeam(NbLength, NbProfileHeight, NbFlangeWidth, NbFlangeThickness, NbWebThickness);
                        return (iBeamGeometry, iBeamVertexCount);
                    case "L":
                        (float[] AngleGeometry, int AngleVertexCount) = DrawAngle(NbLength, NbProfileHeight, NbFlangeWidth, NbFlangeThickness);
                        return (AngleGeometry, AngleVertexCount);
                    case "U":
                        (float[] UChannelGeometry, int UChannelVertexCount) = DrawUChannel(NbLength, NbProfileHeight, NbFlangeWidth, NbWebThickness);
                        return (UChannelGeometry, UChannelVertexCount);
                    case "B":
                        (float[] PlateGeometry, int PlateVertexCount) = DrawPlate(NbLength, NbProfileHeight, NbWebThickness);
                        return (PlateGeometry, PlateVertexCount);
                    case "RU":
                        (float[] RoundTubeGeometry, int RoundTubeVertexCount) = DrawRoundTube(NbLength, NbProfileHeight, NbFlangeThickness);
                        return (RoundTubeGeometry, RoundTubeVertexCount);
                    case "RO":
                        (float[] RoundBarGeometry, int RoundBarVertexCount) = DrawRoundBar(NbLength, NbProfileHeight);
                        return (RoundBarGeometry, RoundBarVertexCount);
                    case "M":
                        (float[] RectTubeGeometry, int RectTubeVertexCount) = DrawRectangularTube(NbLength, NbProfileHeight, NbFlangeWidth, NbWebThickness);
                        return (RectTubeGeometry, RectTubeVertexCount);
                    case "T":
                        (float[] TBeamGeometry, int TBeamVertexCount) = DrawTBeam(NbLength, NbProfileHeight, NbFlangeWidth, NbFlangeThickness);
                        return (TBeamGeometry, TBeamVertexCount);
                    default:
                        float[] junk2 = new float[5];
                        return (junk2, 0);
                }
            }

            /// <summary>
            /// Functions to calculate the vertices and vertex count for each profile type.
            /// </summary>
            static (float[] vertices, int vertexCount) DrawIbeam(float ProfileLength, float ProfileHeight, float FlangeWidth, float FlangeThickness, float WebThickness)
            {
                // Convert decimal values to float for OpenGL
                float height = ProfileHeight;
                float width = FlangeWidth;
                // Flange thickness is provided as full physical thickness in DSTV headers.
                float thickness = FlangeThickness;
                float webThick = WebThickness;
                float depth = ProfileLength; // Thickness of the I-beam in the Z direction

                // Compute offsets for easy positioning
                float halfWidth = width / 2;
                float halfHeight = height / 2;
                float halfWebThick = webThick / 2;
                float halfDepth = depth / 2;

                // Define vertices for I-Beam
                Vector3[] v = new Vector3[]
                {
                    // Top flange front face
                    new Vector3(-halfWidth, halfHeight, halfDepth), // 0
                    new Vector3(halfWidth, halfHeight, halfDepth),  // 1
                    new Vector3(halfWidth, halfHeight - thickness, halfDepth), // 2
                    new Vector3(-halfWidth, halfHeight - thickness, halfDepth), // 3

                    // Bottom flange front face
                    new Vector3(-halfWidth, -halfHeight + thickness, halfDepth), // 4
                    new Vector3(halfWidth, -halfHeight + thickness, halfDepth),  // 5
                    new Vector3(halfWidth, -halfHeight, halfDepth),  // 6
                    new Vector3(-halfWidth, -halfHeight, halfDepth), // 7

                    // Web front face
                    new Vector3(-halfWebThick, -halfHeight + thickness, halfDepth), // 8
                    new Vector3(halfWebThick, -halfHeight + thickness, halfDepth), // 9
                    new Vector3(halfWebThick, halfHeight - thickness, halfDepth), // 10
                    new Vector3(-halfWebThick, halfHeight - thickness, halfDepth), // 11

                    // Duplicate for back face (shifted in Z)
                    new Vector3(-halfWidth, halfHeight, -halfDepth), // 12
                    new Vector3(halfWidth, halfHeight, -halfDepth),  // 13
                    new Vector3(halfWidth, halfHeight - thickness, -halfDepth), // 14
                    new Vector3(-halfWidth, halfHeight - thickness, -halfDepth), // 15

                    new Vector3(-halfWidth, -halfHeight + thickness, -halfDepth), // 16
                    new Vector3(halfWidth, -halfHeight + thickness, -halfDepth),  // 17
                    new Vector3(halfWidth, -halfHeight, -halfDepth),  // 18
                    new Vector3(-halfWidth, -halfHeight, -halfDepth), // 19

                    new Vector3(-halfWebThick, -halfHeight + thickness, -halfDepth), // 20
                    new Vector3(halfWebThick, -halfHeight + thickness, -halfDepth), // 21
                    new Vector3(halfWebThick, halfHeight - thickness, -halfDepth), // 22
                    new Vector3(-halfWebThick, halfHeight - thickness, -halfDepth)  // 23
                };

                // Create a list of floats for our vertex data.
                List<float> verts = new List<float>();

                // Define colors as Vector3 (RGB)
                Vector3 red = new Vector3(1, 0, 0);
                Vector3 green = new Vector3(0, 1, 0);
                Vector3 blue = new Vector3(0, 0, 1);
                Vector3 orange = new Vector3(1, 0.65f, 0);
                Vector3 cyan = new Vector3(0, 1, 1);
                Vector3 magenta = new Vector3(1, 0, 1);
                Vector3 magenta2 = new Vector3(1, 0, 0.5f);
                Vector3 magenta3 = new Vector3(1, 0, 0.7f);
                Vector3 yellow = new Vector3(1, 1, 0);
                Vector3 yellow2 = new Vector3(1, 0.88f, 0);
                Vector3 yellow3 = new Vector3(1, 0.92f, 0);
                Vector3 purple = new Vector3(0.5f, 0, 0.5f);
                Vector3 purple2 = new Vector3(0.55f, 0, 0.5f);
                Vector3 purple3 = new Vector3(0.6f, 0, 0.5f);
                Vector3 white = new Vector3(1, 1, 1);

                // Add quads (each quad is specified by four vertices)
                AddQuad(verts, v[0], v[1], v[2], v[3], red);           // Top flange front
                AddQuad(verts, v[4], v[5], v[6], v[7], green);          // Bottom flange front
                AddQuad(verts, v[8], v[9], v[10], v[11], blue);          // Web front
                AddQuad(verts, v[12], v[13], v[14], v[15], orange);       // Top flange back
                AddQuad(verts, v[16], v[17], v[18], v[19], cyan);         // Bottom flange back
                AddQuad(verts, v[20], v[21], v[22], v[23], magenta3);      // Web back
                AddQuad(verts, v[8], v[11], v[23], v[20], magenta2);      // Web side R
                AddQuad(verts, v[9], v[10], v[22], v[21], magenta);      // Web side L

                AddQuad(verts, v[0], v[1], v[13], v[12], yellow);        // Top flange top
                AddQuad(verts, v[2], v[3], v[15], v[14], yellow2);         // Lower top flange side
                AddQuad(verts, v[0], v[3], v[15], v[12], yellow3);         // Top flange side R
                AddQuad(verts, v[1], v[2], v[14], v[13], yellow3);         // Top flange side L
                AddQuad(verts, v[4], v[5], v[17], v[16], purple);         // Bottom flange top
                AddQuad(verts, v[6], v[7], v[19], v[18], purple2);         // Bottom flange bottom
                AddQuad(verts, v[4], v[7], v[19], v[16], purple3);         // Bottom flange side
                AddQuad(verts, v[5], v[6], v[18], v[17], purple3);         // Bottom flange side
                AddQuad(verts, v[8], v[9], v[21], v[20], white);          // Web left side
                AddQuad(verts, v[10], v[11], v[23], v[22], white);         // Web right side

                return (verts.ToArray(), verts.Count / 6);
            }

            static (float[] vertices, int vertexCount) DrawAngle(float ProfileLength, float ProfileHeight, float FlangeWidth, float FlangeThickness)
            {
                // Convert decimal values to float for OpenGL
                float height = ProfileHeight;
                float width = FlangeWidth;
                float thickness = FlangeThickness;
                float depth = ProfileLength; // Thickness of the L-beam in the Z direction

                // Compute offsets for correct positioning
                float halfWidth = width / 2;
                float halfHeight = height / 2;
                float halfDepth = depth / 2;

                // Compute adjusted edges to position the L shape correctly
                float verticalFarX = halfWidth;                     // Far edge of vertical flange
                float verticalNearX = halfWidth - thickness;        // Near edge of vertical flange

                float horizontalFarY = halfHeight;                  // Far face of bottom flange
                float horizontalNearY = halfHeight - thickness;     // Near face of bottom flange

                // Define vertices for L-Beam (Correctly Positioned)
                Vector3[] v = new Vector3[]
                {
                    // Vertical flange front face
                    new Vector3(verticalNearX, halfHeight, halfDepth), // 0
                    new Vector3(verticalFarX, halfHeight, halfDepth),  // 1
                    new Vector3(verticalFarX, -halfHeight, halfDepth), // 2
                    new Vector3(verticalNearX, -halfHeight, halfDepth),// 3

                    // Horizontal flange front face
                    new Vector3(-halfWidth, -horizontalNearY, halfDepth), // 4
                    new Vector3(halfWidth, -horizontalNearY, halfDepth),  // 5
                    new Vector3(halfWidth, -horizontalFarY, halfDepth),   // 6
                    new Vector3(-halfWidth, -horizontalFarY, halfDepth),  // 7

                    // Duplicate for back face (shifted in Z)
                    new Vector3(verticalNearX, halfHeight, -halfDepth), // 8
                    new Vector3(verticalFarX, halfHeight, -halfDepth),  // 9
                    new Vector3(verticalFarX, -halfHeight, -halfDepth), // 10
                    new Vector3(verticalNearX, -halfHeight, -halfDepth),// 11

                    new Vector3(-halfWidth, -horizontalNearY, -halfDepth), // 12
                    new Vector3(halfWidth, -horizontalNearY, -halfDepth),  // 13
                    new Vector3(halfWidth, -horizontalFarY, -halfDepth),   // 14
                    new Vector3(-halfWidth, -horizontalFarY, -halfDepth)   // 15
                };

                // Create a list of floats for our vertex data.
                List<float> verts = new List<float>();

                // Define colors as Vector3 (RGB)
                Vector3 red = new Vector3(1, 0, 0);
                Vector3 green = new Vector3(0, 1, 0);
                Vector3 blue = new Vector3(0, 0, 1);
                Vector3 orange = new Vector3(1, 0.65f, 0);
                Vector3 cyan = new Vector3(0, 1, 1);
                Vector3 magenta = new Vector3(1, 0, 1);
                Vector3 magenta2 = new Vector3(1, 0, 0.5f);
                Vector3 magenta3 = new Vector3(1, 0, 0.7f);
                Vector3 yellow = new Vector3(1, 1, 0);
                Vector3 yellow2 = new Vector3(1, 0.88f, 0);
                Vector3 yellow3 = new Vector3(1, 0.92f, 0);
                Vector3 purple = new Vector3(0.5f, 0, 0.5f);
                Vector3 purple2 = new Vector3(0.55f, 0, 0.5f);
                Vector3 purple3 = new Vector3(0.6f, 0, 0.5f);
                Vector3 white = new Vector3(1, 1, 1);

                // Add quads (each quad is specified by four vertices)
                AddQuad(verts, v[0], v[1], v[2], v[3], red);           // Vertical flange back
                AddQuad(verts, v[4], v[5], v[6], v[7], green);          // Horizontal flange back
                AddQuad(verts, v[8], v[9], v[10], v[11], blue);          // Vertical flange front
                AddQuad(verts, v[12], v[13], v[14], v[15], orange);      // Horizontal flange front
                AddQuad(verts, v[0], v[1], v[9], v[8], cyan);           // Vertical side (left)
                AddQuad(verts, v[2], v[3], v[11], v[10], magenta);      // Vertical side (right)
                AddQuad(verts, v[4], v[5], v[13], v[12], yellow);       // Horizontal side (top)
                AddQuad(verts, v[6], v[7], v[15], v[14], purple);       // Horizontal side (bottom)
                AddQuad(verts, v[0], v[3], v[11], v[8], yellow2);        // Inner vertical connection
                AddQuad(verts, v[1], v[2], v[10], v[9], purple3);        // Inner horizontal connection
                AddQuad(verts, v[12], v[15], v[7], v[4], yellow3);        // Inner horizontal connection

                return (verts.ToArray(), verts.Count / 6);
            }

            static (float[] vertices, int vertexCount) DrawUChannel(float ProfileLength, float ProfileHeight, float FlangeWidth, float FlangeThickness)
            {
                // Convert decimal values to float for OpenGL
                float height = ProfileHeight;
                float width = FlangeWidth;
                float thickness = FlangeThickness;
                float depth = ProfileLength; // Thickness of the U-channel in the Z direction

                // Compute offsets for easy positioning
                float halfWidth = width / 2;
                float halfHeight = height / 2;
                float halfDepth = depth / 2;
                float halfThickness = thickness / 2;

                // Define vertices for U-Channel
                Vector3[] v = new Vector3[]
                {
                    // Front face vertices
                    // Left flange
                    new Vector3(-halfWidth, halfHeight, halfDepth),             // 0
                    new Vector3(-halfWidth + thickness, halfHeight, halfDepth), // 1
                    new Vector3(-halfWidth + thickness, -halfHeight, halfDepth),// 2
                    new Vector3(-halfWidth, -halfHeight, halfDepth),            // 3

                    // Right flange
                    new Vector3(halfWidth - thickness, halfHeight, halfDepth),  // 4
                    new Vector3(halfWidth, halfHeight, halfDepth),              // 5
                    new Vector3(halfWidth, -halfHeight, halfDepth),             // 6
                    new Vector3(halfWidth - thickness, -halfHeight, halfDepth), // 7

                    // Web (bottom)
                    new Vector3(-halfWidth + thickness, -halfHeight + thickness, halfDepth), // 8
                    new Vector3(halfWidth - thickness, -halfHeight + thickness, halfDepth),  // 9
                    new Vector3(halfWidth - thickness, -halfHeight, halfDepth),             // 10
                    new Vector3(-halfWidth + thickness, -halfHeight, halfDepth),            // 11

                    // Back face vertices (same pattern, different Z)
                    // Left flange
                    new Vector3(-halfWidth, halfHeight, -halfDepth),             // 12
                    new Vector3(-halfWidth + thickness, halfHeight, -halfDepth), // 13
                    new Vector3(-halfWidth + thickness, -halfHeight, -halfDepth),// 14
                    new Vector3(-halfWidth, -halfHeight, -halfDepth),            // 15

                    // Right flange
                    new Vector3(halfWidth - thickness, halfHeight, -halfDepth),  // 16
                    new Vector3(halfWidth, halfHeight, -halfDepth),              // 17
                    new Vector3(halfWidth, -halfHeight, -halfDepth),             // 18
                    new Vector3(halfWidth - thickness, -halfHeight, -halfDepth), // 19

                    // Web (bottom)
                    new Vector3(-halfWidth + thickness, -halfHeight + thickness, -halfDepth), // 20
                    new Vector3(halfWidth - thickness, -halfHeight + thickness, -halfDepth),  // 21
                    new Vector3(halfWidth - thickness, -halfHeight, -halfDepth),             // 22
                    new Vector3(-halfWidth + thickness, -halfHeight, -halfDepth)             // 23
                };

                // Create a list of floats for our vertex data
                List<float> verts = new List<float>();

                // Define colors as Vector3 (RGB)
                Vector3 red = new Vector3(1, 0, 0);         // Front faces
                Vector3 green = new Vector3(0, 1, 0);         // Back faces
                Vector3 blue = new Vector3(0, 0, 1);         // Top faces
                Vector3 yellow = new Vector3(1, 1, 0);         // Inner faces
                Vector3 orange = new Vector3(1, 0.65f, 0);     // Outer faces
                Vector3 purple = new Vector3(0.5f, 0, 0.5f);   // Bottom faces

                // Add quads for all faces
                // Front faces
                AddQuad(verts, v[0], v[1], v[2], v[3], red);     // Left flange front
                AddQuad(verts, v[4], v[5], v[6], v[7], red);     // Right flange front
                AddQuad(verts, v[8], v[9], v[10], v[11], red);   // Web front

                // Back faces
                AddQuad(verts, v[12], v[13], v[14], v[15], green); // Left flange back
                AddQuad(verts, v[16], v[17], v[18], v[19], green); // Right flange back
                AddQuad(verts, v[20], v[21], v[22], v[23], green); // Web back

                // Top faces
                AddQuad(verts, v[0], v[1], v[13], v[12], blue);   // Left flange top
                AddQuad(verts, v[4], v[5], v[17], v[16], blue);   // Right flange top

                // Inner faces
                AddQuad(verts, v[2], v[7], v[19], v[14], yellow); // Bottom inner face

                // *** Newly added: inner vertical flange walls ***
                AddQuad(verts, v[1], v[2], v[14], v[13], yellow); // Left flange inner face
                AddQuad(verts, v[4], v[7], v[19], v[16], yellow); // Right flange inner face

                // Outer faces
                AddQuad(verts, v[0], v[3], v[15], v[12], orange); // Left flange outer
                AddQuad(verts, v[5], v[6], v[18], v[17], orange); // Right flange outer

                // Bottom faces
                AddQuad(verts, v[3], v[2], v[14], v[15], purple); // Left flange bottom
                AddQuad(verts, v[7], v[6], v[18], v[19], purple); // Right flange bottom
                AddQuad(verts, v[8], v[9], v[21], v[20], purple); // Web bottom

                return (verts.ToArray(), verts.Count / 6);
            }

            static (float[] vertices, int vertexCount) DrawPlate(float ProfileLength, float PlateHeight, float PlateThickness)
            {
                // Convert decimal values to float for OpenGL
                float height = PlateHeight;
                float thickness = PlateThickness;
                float depth = 254.0f; // Depth of the plate steel in the Z direction

                // Compute offsets for correct positioning
                float halfHeight = height / 2;
                float halfThickness = thickness / 2;
                float halfDepth = depth / 2;

                // Define vertices for Plate Steel
                Vector3[] v = new Vector3[]
                {
                    // Front face
                    new Vector3(-halfThickness, halfHeight, halfDepth), // 0
                    new Vector3(halfThickness, halfHeight, halfDepth),  // 1
                    new Vector3(halfThickness, -halfHeight, halfDepth), // 2
                    new Vector3(-halfThickness, -halfHeight, halfDepth),// 3

                    // Back face
                    new Vector3(-halfThickness, halfHeight, -halfDepth), // 4
                    new Vector3(halfThickness, halfHeight, -halfDepth),  // 5
                    new Vector3(halfThickness, -halfHeight, -halfDepth), // 6
                    new Vector3(-halfThickness, -halfHeight, -halfDepth),// 7

                    // Top face
                    new Vector3(-halfThickness, halfHeight, halfDepth), // 8
                    new Vector3(halfThickness, halfHeight, halfDepth),  // 9
                    new Vector3(halfThickness, halfHeight, -halfDepth), // 10
                    new Vector3(-halfThickness, halfHeight, -halfDepth),// 11

                    // Bottom face
                    new Vector3(-halfThickness, -halfHeight, halfDepth), // 12
                    new Vector3(halfThickness, -halfHeight, halfDepth),  // 13
                    new Vector3(halfThickness, -halfHeight, -halfDepth), // 14
                    new Vector3(-halfThickness, -halfHeight, -halfDepth),// 15

                    // Left face
                    new Vector3(-halfThickness, halfHeight, halfDepth), // 16
                    new Vector3(-halfThickness, halfHeight, -halfDepth), // 17
                    new Vector3(-halfThickness, -halfHeight, -halfDepth), // 18
                    new Vector3(-halfThickness, -halfHeight, halfDepth), // 19

                    // Right face
                    new Vector3(halfThickness, halfHeight, halfDepth), // 20
                    new Vector3(halfThickness, halfHeight, -halfDepth), // 21
                    new Vector3(halfThickness, -halfHeight, -halfDepth), // 22
                    new Vector3(halfThickness, -halfHeight, halfDepth) // 23
                };

                // Create a list of floats for our vertex data.
                List<float> verts = new List<float>();

                // Define colors as Vector3 (RGB)
                Vector3 red = new Vector3(1, 0, 0);
                Vector3 green = new Vector3(0, 1, 0);
                Vector3 blue = new Vector3(0, 0, 1);
                Vector3 orange = new Vector3(1, 0.65f, 0);
                Vector3 cyan = new Vector3(0, 1, 1);
                Vector3 magenta = new Vector3(1, 0, 1);
                Vector3 yellow = new Vector3(1, 1, 0);
                Vector3 purple = new Vector3(0.5f, 0, 0.5f);
                Vector3 white = new Vector3(1, 1, 1);

                // Add quads (each quad is specified by four vertices)
                AddQuad(verts, v[0], v[1], v[2], v[3], red);       // Front face
                AddQuad(verts, v[4], v[5], v[6], v[7], green);     // Back face
                AddQuad(verts, v[8], v[9], v[10], v[11], blue);    // Top face
                AddQuad(verts, v[12], v[13], v[14], v[15], orange); // Bottom face
                AddQuad(verts, v[16], v[17], v[18], v[19], cyan);  // Left face
                AddQuad(verts, v[20], v[21], v[22], v[23], magenta); // Right face

                return (verts.ToArray(), verts.Count / 6);
            }

            static (float[] vertices, int vertexCount) DrawRoundTube(float ProfileLength, float ProfileHeight, float FlangeThickness)
            {
                const int segments = 36; // Number of segments for smoothness
                float outerRadius = ProfileHeight / 2; // Outer radius from the diameter
                float innerRadius = outerRadius - FlangeThickness; // Inner radius for the hollow part
                float halfLength = ProfileLength / 2;

                List<float> verts = new List<float>();

                // Define colors for different faces
                Vector3 outerColor = new Vector3(0.5f, 0.5f, 0.5f);  // Medium gray
                Vector3 innerColor = new Vector3(0.3f, 0.3f, 0.3f);  // Dark gray
                Vector3 capColor = new Vector3(0.7f, 0.7f, 0.7f);    // Light gray

                // Generate outer and inner circle vertices
                Vector3[] outerFront = new Vector3[segments];
                Vector3[] outerBack = new Vector3[segments];
                Vector3[] innerFront = new Vector3[segments];
                Vector3[] innerBack = new Vector3[segments];

                for (int i = 0; i < segments; i++)
                {
                    float theta = (float)(i * 2 * Math.PI / segments);
                    float cosTheta = (float)Math.Cos(theta);
                    float sinTheta = (float)Math.Sin(theta);

                    // Outer circle
                    outerFront[i] = new Vector3(outerRadius * cosTheta, outerRadius * sinTheta, halfLength);
                    outerBack[i] = new Vector3(outerRadius * cosTheta, outerRadius * sinTheta, -halfLength);

                    // Inner circle
                    innerFront[i] = new Vector3(innerRadius * cosTheta, innerRadius * sinTheta, halfLength);
                    innerBack[i] = new Vector3(innerRadius * cosTheta, innerRadius * sinTheta, -halfLength);
                }

                // Add quads for the cylindrical side surface (outer)
                for (int i = 0; i < segments; i++)
                {
                    int next = (i + 1) % segments;

                    // Outer surface
                    AddQuad(verts,
                        outerFront[i], outerFront[next],
                        outerBack[next], outerBack[i],
                        outerColor);

                    // Inner surface
                    AddQuad(verts,
                        innerBack[i], innerBack[next],
                        innerFront[next], innerFront[i],
                        innerColor);

                    // Side walls
                    AddQuad(verts,
                        outerFront[i], innerFront[i],
                        innerFront[next], outerFront[next],
                        capColor); // Front cap wall

                    AddQuad(verts,
                        innerBack[i], outerBack[i],
                        outerBack[next], innerBack[next],
                        capColor); // Back cap wall
                }

                // Front cap
                for (int i = 0; i < segments; i++)
                {
                    int next = (i + 1) % segments;
                    AddQuad(verts,
                        outerFront[i], outerFront[next],
                        innerFront[next], innerFront[i],
                        capColor);
                }

                // Back cap
                for (int i = 0; i < segments; i++)
                {
                    int next = (i + 1) % segments;
                    AddQuad(verts,
                        innerBack[i], innerBack[next],
                        outerBack[next], outerBack[i],
                        capColor);
                }

                return (verts.ToArray(), verts.Count / 6);
            }

            static (float[] vertices, int vertexCount) DrawRoundBar(float ProfileLength, float ProfileHeight)
            {
                const int segments = 36; // More segments for a smoother circle
                float radius = ProfileHeight / 2;
                float halfLength = ProfileLength / 2;

                List<float> verts = new List<float>();

                Vector3 darkGray = new Vector3(0.3f, 0.3f, 0.3f);    // Dark gray
                Vector3 mediumGray = new Vector3(0.5f, 0.5f, 0.5f);  // Medium gray
                Vector3 lightGray = new Vector3(0.7f, 0.7f, 0.7f);   // Light gray

                Vector3[] frontCircle = new Vector3[segments];
                Vector3[] backCircle = new Vector3[segments];

                // Generate circle vertices
                for (int i = 0; i < segments; i++)
                {
                    float theta = (float)(i * 2 * Math.PI / segments);
                    float x = radius * (float)Math.Cos(theta);
                    float y = radius * (float)Math.Sin(theta);

                    frontCircle[i] = new Vector3(x, y, halfLength);
                    backCircle[i] = new Vector3(x, y, -halfLength);
                }

                // Add quads for the cylindrical side surface
                for (int i = 0; i < segments; i++)
                {
                    int next = (i + 1) % segments; // Wrap around at the last segment

                    AddQuad(verts,
                        frontCircle[i], frontCircle[next],
                        backCircle[next], backCircle[i],
                        mediumGray);
                }

                // Add end caps using triangle fans
                Vector3 centerFront = new Vector3(0, 0, halfLength);
                Vector3 centerBack = new Vector3(0, 0, -halfLength);

                for (int i = 0; i < segments; i++)
                {
                    int next = (i + 1) % segments;

                    // Front face
                    AddQuad(verts,
                        centerFront, frontCircle[i],
                        frontCircle[next], centerFront,
                        darkGray);

                    // Back face
                    AddQuad(verts,
                        centerBack, backCircle[next],
                        backCircle[i], centerBack,
                        darkGray);
                }

                return (verts.ToArray(), verts.Count / 6);
            }

            static (float[] vertices, int vertexCount) DrawRectangularTube(float ProfileLength, float ProfileHeight, float FlangeWidth, float WallThickness)
            {
                // half‑dimensions
                float halfLen = ProfileLength * 0.5f;     // Z extents
                float halfH = ProfileHeight * 0.5f;     // Y extents
                float halfW = FlangeWidth * 0.5f;     // X extents
                float t = WallThickness;            // wall thickness

                // inner half‑dims
                float iH = halfH - t;
                float iW = halfW - t;

                // Outer corners (front 0–3, back 4–7), CCW
                Vector3[] o = new Vector3[8] {
                    new Vector3(-halfW,  halfH,  halfLen),  // 0
                    new Vector3( halfW,  halfH,  halfLen),  // 1
                    new Vector3( halfW, -halfH,  halfLen),  // 2
                    new Vector3(-halfW, -halfH,  halfLen),  // 3
                    new Vector3(-halfW,  halfH, -halfLen),  // 4
                    new Vector3( halfW,  halfH, -halfLen),  // 5
                    new Vector3( halfW, -halfH, -halfLen),  // 6
                    new Vector3(-halfW, -halfH, -halfLen)   // 7
                };

                // Inner corners (front 0–3, back 4–7)
                Vector3[] i = new Vector3[8] {
                    new Vector3(-iW,  iH,  halfLen),  // 0
                    new Vector3( iW,  iH,  halfLen),  // 1
                    new Vector3( iW, -iH,  halfLen),  // 2
                    new Vector3(-iW, -iH,  halfLen),  // 3
                    new Vector3(-iW,  iH, -halfLen),  // 4
                    new Vector3( iW,  iH, -halfLen),  // 5
                    new Vector3( iW, -iH, -halfLen),  // 6
                    new Vector3(-iW, -iH, -halfLen)   // 7
                };

                // Colors (reuse your U‑Channel palette)
                Vector3 red = new Vector3(1, 0, 0);
                Vector3 green = new Vector3(0, 1, 0);
                Vector3 blue = new Vector3(0, 0, 1);
                Vector3 orange = new Vector3(1, 0.65f, 0);
                Vector3 yellow = new Vector3(1, 1, 0);
                Vector3 purple = new Vector3(0.5f, 0, 0.5f);
                Vector3 white = new Vector3(1, 1, 1);

                var verts = new List<float>();

                // 1) Long faces of the tube
                AddQuad(verts, o[0], o[4], o[7], o[3], blue);    // left
                AddQuad(verts, o[1], o[5], o[6], o[2], orange);  // right
                AddQuad(verts, o[0], o[1], o[5], o[4], yellow);  // top
                AddQuad(verts, o[3], o[2], o[6], o[7], purple);  // bottom

                // 2) Front "ring" (four quads) instead of a solid face
                AddQuad(verts, o[0], o[1], i[1], i[0], red);  // front‑top
                AddQuad(verts, o[1], o[2], i[2], i[1], orange);  // front‑right
                AddQuad(verts, o[2], o[3], i[3], i[2], yellow);  // front‑bottom
                AddQuad(verts, o[3], o[0], i[0], i[3], blue);  // front‑left

                // 3) Back "ring" (four quads)
                AddQuad(verts, o[4], o[5], i[5], i[4], green);  // back‑top
                AddQuad(verts, o[5], o[6], i[6], i[5], red);  // back‑right
                AddQuad(verts, o[6], o[7], i[7], i[6], purple);  // back‑bottom
                AddQuad(verts, o[7], o[4], i[4], i[7], blue);  // back‑left

                // 4) Inner side walls to show the hollow interior
                AddQuad(verts, i[3], i[7], i[4], i[0], red);  // inner left
                AddQuad(verts, i[2], i[6], i[5], i[1], purple);  // inner right
                AddQuad(verts, i[0], i[1], i[5], i[4], orange);  // inner top
                AddQuad(verts, i[3], i[2], i[6], i[7], yellow);  // inner bottom

                return (verts.ToArray(), verts.Count / 6);
            }

            static (float[] vertices, int vertexCount) DrawCBeam(double length, double height, double width, double thickness)
            {
                // Sample logic for C-Beam
                // Draw C-shaped beam
                float[] junk2 = new float[5];
                return (junk2, 0);
            }

            static (float[] vertices, int vertexCount) DrawTBeam(double length, double height, double width, double thickness)
            {
                // Convert parameters to float for OpenGL
                float depth = (float)length;       // Depth of the T-beam in Z direction
                float beamHeight = (float)height;  // Total height of T-beam
                float flangeWidth = (float)width;  // Width of top flange
                float flangeThickness = (float)thickness; // Thickness of flange and web

                // Compute half dimensions for easier positioning
                float halfDepth = depth / 2;
                float halfHeight = beamHeight / 2;
                float halfWidth = flangeWidth / 2;
                float halfThickness = flangeThickness / 2;

                // Compute positions for the T shape
                float webBottom = -halfHeight;          // Bottom of the web
                float webTop = halfHeight - flangeThickness; // Top of the web, below the flange

                // Define vertices for T-Beam
                Vector3[] v = new Vector3[]
                {
                    // Top flange front face
                    new Vector3(-halfWidth, halfHeight, halfDepth),         // 0
                    new Vector3(halfWidth, halfHeight, halfDepth),          // 1
                    new Vector3(halfWidth, halfHeight - flangeThickness, halfDepth),  // 2
                    new Vector3(-halfWidth, halfHeight - flangeThickness, halfDepth), // 3

                    // Web front face
                    new Vector3(-halfThickness, halfHeight - flangeThickness, halfDepth),  // 4
                    new Vector3(halfThickness, halfHeight - flangeThickness, halfDepth),   // 5
                    new Vector3(halfThickness, webBottom, halfDepth),                      // 6
                    new Vector3(-halfThickness, webBottom, halfDepth),                     // 7

                    // Duplicate for back face (shifted in Z)
                    // Top flange back face
                    new Vector3(-halfWidth, halfHeight, -halfDepth),         // 8
                    new Vector3(halfWidth, halfHeight, -halfDepth),          // 9
                    new Vector3(halfWidth, halfHeight - flangeThickness, -halfDepth),  // 10
                    new Vector3(-halfWidth, halfHeight - flangeThickness, -halfDepth), // 11

                    // Web back face
                    new Vector3(-halfThickness, halfHeight - flangeThickness, -halfDepth),  // 12
                    new Vector3(halfThickness, halfHeight - flangeThickness, -halfDepth),   // 13
                    new Vector3(halfThickness, webBottom, -halfDepth),                      // 14
                    new Vector3(-halfThickness, webBottom, -halfDepth)                      // 15
                };

                // Create a list of floats for our vertex data
                List<float> verts = new List<float>();

                // Define colors as Vector3 (RGB)
                Vector3 red = new Vector3(1, 0, 0);        // Top flange front
                Vector3 green = new Vector3(0, 1, 0);      // Web front
                Vector3 blue = new Vector3(0, 0, 1);       // Top flange top
                Vector3 orange = new Vector3(1, 0.65f, 0); // Top flange back
                Vector3 cyan = new Vector3(0, 1, 1);       // Web back
                Vector3 magenta = new Vector3(1, 0, 1);    // Web sides
                Vector3 yellow = new Vector3(1, 1, 0);     // Flange sides
                Vector3 purple = new Vector3(0.5f, 0, 0.5f); // Web bottom
                Vector3 grey = new Vector3(0.8f, 0.8f, 0.8f);      // Flange-web connection

                // Add quads (each quad is specified by four vertices)
                // Front and back faces
                AddQuad(verts, v[0], v[1], v[2], v[3], red);        // Top flange front
                AddQuad(verts, v[4], v[5], v[6], v[7], green);      // Web front
                AddQuad(verts, v[8], v[9], v[10], v[11], orange);   // Top flange back
                AddQuad(verts, v[12], v[13], v[14], v[15], cyan);   // Web back

                // Top and bottom faces
                AddQuad(verts, v[0], v[1], v[9], v[8], blue);       // Top flange top (top surface)
                AddQuad(verts, v[6], v[7], v[15], v[14], purple);   // Web bottom

                // Side faces
                AddQuad(verts, v[0], v[3], v[11], v[8], yellow);    // Top flange left side
                AddQuad(verts, v[1], v[2], v[10], v[9], yellow);    // Top flange right side
                AddQuad(verts, v[4], v[7], v[15], v[12], magenta);  // Web left side
                AddQuad(verts, v[5], v[6], v[14], v[13], magenta);  // Web right side

                // Underside of flange and connection to web
                AddQuad(verts, v[3], v[2], v[10], v[11], grey);    // Underside of flange
                AddQuad(verts, v[3], v[4], v[12], v[11], grey);    // Flange-web connection left
                AddQuad(verts, v[2], v[5], v[13], v[10], grey);    // Flange-web connection right

                return (verts.ToArray(), verts.Count / 6);
            }

            /// <summary>
            /// Assist functions for calculating and creating quads.
            /// </summary>
            static void AddQuad(List<float> verts, Vector3 v1, Vector3 v2, Vector3 v3, Vector3 v4, Vector3 color)
            {
                // Triangle 1: v1, v2, v3
                verts.AddRange(new float[] { v1.X, v1.Y, v1.Z, color.X, color.Y, color.Z });
                verts.AddRange(new float[] { v2.X, v2.Y, v2.Z, color.X, color.Y, color.Z });
                verts.AddRange(new float[] { v3.X, v3.Y, v3.Z, color.X, color.Y, color.Z });
                // Triangle 2: v1, v3, v4
                verts.AddRange(new float[] { v1.X, v1.Y, v1.Z, color.X, color.Y, color.Z });
                verts.AddRange(new float[] { v3.X, v3.Y, v3.Z, color.X, color.Y, color.Z });
                verts.AddRange(new float[] { v4.X, v4.Y, v4.Z, color.X, color.Y, color.Z });
            }
        }
    }
}
