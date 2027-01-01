using Godot;

namespace MandelbrotFlyer.Engine;

/// <summary>Builds a mesh from curved surfaces. Texture coordinates are in metres, so that grain has the same size everywhere.</summary>
public sealed class MeshMaker
{
    private readonly List<Vector3> _points = [], _normals = [];
    private readonly List<Vector2> _uvs = [];
    private readonly List<int> _indices = [];

    /// <summary>Mirrors everything that is added from left to right.</summary>
    public bool Mirrored { get; init; }

    /// <summary>Moves everything that is added.</summary>
    public Vector3 Offset { get; init; }

    /// <param name="f">Point for two parameters from 0 to 1.</param>
    /// <param name="core">Point in the middle of the body at v; the surface faces away from it. Without one it faces up.</param>
    /// <param name="inside">Faces towards the core instead.</param>
    public MeshMaker Surface(int across, int along, Func<float, float, Vector3> f, Func<float, Vector3>? core = null,
        bool inside = false, Func<float, float, Vector2>? uv = null)
    {
        int first = _points.Count;
        const float e = 1e-3f;
        float around = 0;
        for (int i = 0; i < across; i++) around += f((float)i / across, 0.5f).DistanceTo(f((i + 1f) / across, 0.5f));
        float length = 0;
        for (int j = 0; j < along; j++) length += f(0, (float)j / along).DistanceTo(f(0, (j + 1f) / along));
        for (int j = 0; j <= along; j++)
        {
            for (int i = 0; i <= across; i++)
            {
                float u = (float)i / across, v = (float)j / along;
                var p = f(u, v);
                float w = Math.Clamp(v, 2 * e, 1 - 2 * e); // at the poles of a sphere, use the normal next to them
                var n = (f(u + e, w) - f(u - e, w)).Cross(f(u, w + e) - f(u, w - e)).Normalized();
                var outwards = core != null ? f(u, w) - core(w) : Vector3.Up;
                if (n.Dot(outwards) < 0 != inside) n = -n;
                if (Mirrored) (p.X, n.X) = (-p.X, -n.X);
                _points.Add(p + Offset);
                _normals.Add(n);
                _uvs.Add(uv?.Invoke(u, v) ?? new Vector2(u * around, v * length));
            }
        }
        for (int j = 0; j < along; j++)
        {
            for (int i = 0; i < across; i++)
            {
                int a = first + j * (across + 1) + i, b = a + 1, c = a + across + 1, d = c + 1;
                Triangle(a, b, d);
                Triangle(a, d, c);
            }
        }
        return this;
    }

    /// <summary>Godot shows triangles whose corners run clockwise.</summary>
    private void Triangle(int a, int b, int c)
    {
        var n = (_points[b] - _points[a]).Cross(_points[c] - _points[a]);
        if (n.LengthSquared() < 1e-16f) return;
        if (n.Dot(_normals[a] + _normals[b] + _normals[c]) > 0) (b, c) = (c, b);
        _indices.AddRange([a, b, c]);
    }

    /// <param name="from">Part along z: 0 is the front end, 1 the back end.</param>
    public MeshMaker Ellipsoid(Vector3 center, Vector3 radii, float from = 0, float to = 1, bool inside = false, int detail = 24) =>
        Surface(detail, detail / 2, (u, v) =>
        {
            var (s, c) = MathF.SinCos(Mathf.Pi * Mathf.Lerp(from, to, v));
            return center + radii * new Vector3(s * MathF.Cos(u * Mathf.Tau), s * MathF.Sin(u * Mathf.Tau), -c);
        }, _ => center, inside);

    public MeshMaker Ball(Vector3 center, float radius, int detail = 14) => Ellipsoid(center, Vector3.One * radius, detail: detail);

    /// <param name="reference">Any direction that the path never follows.</param>
    public MeshMaker Tube(Func<float, Vector3> path, Func<float, float> radius, Vector3 reference, int along, int across = 10) =>
        Surface(across, along, (u, v) =>
        {
            var way = (path(v + 1e-3f) - path(v - 1e-3f)).Normalized();
            var side = way.Cross(reference).Normalized();
            return path(v) + (side * MathF.Cos(u * Mathf.Tau) + side.Cross(way) * MathF.Sin(u * Mathf.Tau)) * radius(v);
        }, path);

    public MeshMaker Rod(Vector3 a, Vector3 b, float ra, float rb, int across = 10)
    {
        var way = (b - a).Normalized();
        Tube(t => a.Lerp(b, t), t => Mathf.Lerp(ra, rb, t), Math.Abs(way.Y) < 0.9f ? Vector3.Up : Vector3.Right, 1, across);
        return Ball(a, ra, across).Ball(b, rb, across);
    }

    /// <summary>Oval ring around the z axis of <paramref name="at"/>.</summary>
    public MeshMaker Ring(Transform3D at, Vector2 radii, float thickness, int detail = 32) => Tube(t =>
    {
        var (s, c) = MathF.SinCos(t * Mathf.Tau);
        return at * new Vector3(c * radii.X, s * radii.Y, 0);
    }, _ => thickness, at.Basis.Z, detail, 8);

    public void AddTo(ArrayMesh mesh, Material material)
    {
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = _points.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = _normals.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = _uvs.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = _indices.ToArray();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        mesh.SurfaceSetMaterial(mesh.GetSurfaceCount() - 1, material);
    }
}
