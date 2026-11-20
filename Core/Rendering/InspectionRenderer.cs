using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace DSTVER.Core.Rendering;

// Expand lines in device pixels. Core OpenGL only guarantees one-pixel native lines.
internal sealed class InspectionRenderer : IDisposable
{
    internal const string VertexShader = """
        #version 330 core
        layout(location=0) in vec3 position;
        uniform mat4 mvp;
        void main() { gl_Position = mvp * vec4(position, 1); }
        """;
    internal const string GeometryShader = """
        #version 330 core
        layout(lines) in;
        layout(triangle_strip, max_vertices=4) out;
        uniform vec2 viewport;
        uniform float scale;
        noperspective out vec2 local;
        flat out float phase;
        void corner(vec4 clip, vec2 offset, vec2 uv) {
            gl_Position = clip;
            gl_Position.xy += offset * 2.0 / viewport * clip.w;
            gl_Position.z -= 0.000002 * clip.w;
            local = uv; EmitVertex();
        }
        void main() {
            vec4 a = gl_in[0].gl_Position, b = gl_in[1].gl_Position;
            if (a.w <= 0 && b.w <= 0) return;
            if (a.z < -a.w && b.z < -b.w) return;
            if (a.z < -a.w) a = mix(a,b,(a.z+a.w)/((a.z+a.w)-(b.z+b.w)));
            if (b.z < -b.w) b = mix(b,a,(b.z+b.w)/((b.z+b.w)-(a.z+a.w)));
            vec2 p = (a.xy/a.w + 1.0) * viewport * 0.5;
            vec2 q = (b.xy/b.w + 1.0) * viewport * 0.5;
            float lengthPx = length(q-p);
            vec2 axis = lengthPx < 0.01 ? vec2(1,0) : (q-p)/lengthPx;
            vec2 side = vec2(-axis.y,axis.x) * 2.8 * scale;
            vec2 cap = axis * (lengthPx < 0.01 ? 4.0 : 0.7) * scale;
            phase = dot(p,axis)/scale;
            corner(a,-cap-side,vec2(0,-1)); corner(a,-cap+side,vec2(0,1));
            corner(b,cap-side,vec2(lengthPx/scale,-1)); corner(b,cap+side,vec2(lengthPx/scale,1));
            EndPrimitive();
        }
        """;
    internal const string FragmentShader = """
        #version 330 core
        noperspective in vec2 local;
        flat in float phase;
        uniform int dashed;
        uniform vec3 ink, halo;
        out vec4 color;
        void main() {
            if (dashed == 1 && mod(phase+local.x,10.0)>6.5) discard;
            color = vec4(abs(local.y)>0.56 ? halo : ink, 1);
        }
        """;
    private readonly int program, vao, buffer, matrix, viewport, scale, dashed, ink, halo;
    private InspectionTarget? uploaded;

    internal InspectionRenderer(int program)
    {
        this.program = program;
        matrix = GL.GetUniformLocation(program, "mvp");
        viewport = GL.GetUniformLocation(program, "viewport");
        scale = GL.GetUniformLocation(program, "scale");
        dashed = GL.GetUniformLocation(program, "dashed");
        ink = GL.GetUniformLocation(program, "ink");
        halo = GL.GetUniformLocation(program, "halo");
        vao = GL.GenVertexArray();
        buffer = GL.GenBuffer();
        GL.BindVertexArray(vao);
        GL.BindBuffer(BufferTarget.ArrayBuffer, buffer);
        GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, 12, 0);
        GL.EnableVertexAttribArray(0);
        GL.BindVertexArray(0);
    }

    internal void Draw(InspectionTarget target, ref Matrix4 transform, Size size, int dpi, bool marking)
    {
        if (size.Width < 1 || size.Height < 1) return;
        GL.BindVertexArray(vao);
        if (!ReferenceEquals(uploaded, target))
        {
            GL.BindBuffer(BufferTarget.ArrayBuffer, buffer);
            var vertices = System.Runtime.InteropServices.ImmutableCollectionsMarshal.AsArray(target.Vertices)!;
            GL.BufferData(BufferTarget.ArrayBuffer, vertices.Length * 12, vertices, BufferUsageHint.DynamicDraw);
            uploaded = target;
        }
        GL.UseProgram(program);
        GL.UniformMatrix4(matrix, false, ref transform);
        GL.Uniform2(viewport, (float)size.Width, size.Height);
        GL.Uniform1(scale, Math.Max(1f, dpi / 96f));
        // Ordinary contours are yellow. Keep source inspection distinct even with them enabled.
        Color center = SystemInformation.HighContrast ? SystemColors.HighlightText : Color.FromArgb(38, 253, 196);
        Color border = SystemInformation.HighContrast ? SystemColors.Highlight : Color.FromArgb(14, 26, 29);
        GL.Uniform3(ink, center.R / 255f, center.G / 255f, center.B / 255f);
        GL.Uniform3(halo, border.R / 255f, border.G / 255f, border.B / 255f);
        GL.Enable(EnableCap.DepthTest);
        GL.DepthMask(false);
        GL.DepthFunc(DepthFunction.Greater);
        GL.Uniform1(dashed, 1);
        GL.DrawArrays(PrimitiveType.Lines, 0, target.Vertices.Length);
        GL.DepthFunc(DepthFunction.Lequal);
        GL.Uniform1(dashed, marking ? 1 : 0);
        GL.DrawArrays(PrimitiveType.Lines, 0, target.Vertices.Length);
        GL.DepthMask(true);
        GL.DepthFunc(DepthFunction.Less);
        GL.BindVertexArray(0);
    }

    public void Dispose()
    {
        GL.DeleteBuffer(buffer);
        GL.DeleteVertexArray(vao);
        GL.DeleteProgram(program);
    }
}
