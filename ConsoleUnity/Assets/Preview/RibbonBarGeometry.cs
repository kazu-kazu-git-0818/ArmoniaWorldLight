using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Fourteen physical fixtures are combined into an opaque chassis mesh and one optical mesh.
// Each lens carries its actual stage-space X/Y and its place along the installed ribbon.
public static class RibbonBarGeometry
{
    public const int ModuleCount = 14;
    public const int LensesPerModule = 8;

    public static Mesh Build(bool lenses)
    {
        var vertices = new List<Vector3>();
        var uv = new List<Vector2>();
        var location = new List<Vector2>();
        var address = new List<Vector2>();
        var indices = new List<int>();
        for (int module = 0; module < ModuleCount; module++)
        {
            bool front = module < 8;
            int vertical = module - 8;
            int tier = front ? 0 : vertical % 3;
            bool left = !front && vertical < 3;
            float pitch = front ? .145f : .183f;
            Vector3 axis = front ? Vector3.right : Vector3.up;
            Vector3 cross = front ? Vector3.up : Vector3.left;
            Vector3 origin = front
                ? new Vector3((module - 3.5f) * 1.245f, .46f, .396f)
                : new Vector3(left ? -6.97f : 6.97f, 1.69f + tier * 1.54f, 6.43f);
            if (!lenses)
            {
                float halfLength = pitch * 4f + .026f;
                AddCase(vertices, indices, origin + Vector3.forward * .07f,
                    axis * halfLength, cross * .089f, Vector3.forward * .063f);
                // End clamps seat the fronts on the fascia and the towers on their uprights.
                for (int sign = -1; sign <= 1; sign += 2)
                    AddCase(vertices, indices, origin + axis * sign * (halfLength - .086f) + Vector3.forward * .13f,
                        axis * .035f, cross * .105f, Vector3.forward * .079f);
                continue;
            }
            for (int cell = 0; cell < LensesPerModule; cell++)
            {
                var center = origin + axis * ((cell - 3.5f) * pitch);
                // The slots are routed from the top of stage left, along the footlights, up stage right.
                int order = front ? 24 + module * 8 + cell : left ? 23 - (tier * 8 + cell) : 88 + tier * 8 + cell;
                var position = new Vector2(Mathf.InverseLerp(-6.97f, 6.97f, center.x),
                    Mathf.InverseLerp(.46f, 5.42f, center.y));
                var slot = new Vector2(order, front ? 0 : 1);
                int start = vertices.Count;
                // The halo is expressed in metres around the real cell and depth-tests against scenery.
                // On the footlights it remains in front of the fascia, without crossing the access steps.
                for (int corner = 0; corner < 4; corner++)
                {
                    float x = (corner == 1 || corner == 2 ? 1f : -1f) * .24f;
                    float y = (corner >= 2 ? 1f : -1f) * .30f;
                    vertices.Add(center + axis * x + cross * y);
                    uv.Add(new Vector2(x, y));
                    location.Add(position);
                    address.Add(slot);
                }
                AddFace(indices, start);
            }
        }
        var mesh = new Mesh { name = lenses ? "RGB bar lenses and glow" : "RGB bar housings" };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(indices, 0);
        if (lenses)
        {
            mesh.SetUVs(0, uv);
            mesh.SetUVs(1, location);
            mesh.SetUVs(2, address);
        }
        else mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    static void AddCase(List<Vector3> vertices, List<int> indices, Vector3 center, Vector3 x, Vector3 y, Vector3 z)
    {
        // Each face owns its corners for crisp metal normals.
        Face(vertices, indices, center - z, x, y);
        Face(vertices, indices, center + z, -x, y);
        Face(vertices, indices, center + x, z, y);
        Face(vertices, indices, center - x, -z, y);
        Face(vertices, indices, center + y, x, z);
        Face(vertices, indices, center - y, -x, z);
    }

    static void Face(List<Vector3> vertices, List<int> indices, Vector3 center, Vector3 x, Vector3 y)
    {
        int first = vertices.Count;
        vertices.Add(center - x - y);
        vertices.Add(center + x - y);
        vertices.Add(center + x + y);
        vertices.Add(center - x + y);
        AddFace(indices, first);
    }

    static void AddFace(List<int> indices, int first)
    {
        indices.Add(first); indices.Add(first + 2); indices.Add(first + 1);
        indices.Add(first); indices.Add(first + 3); indices.Add(first + 2);
    }

    public static MeshRenderer Place(Transform parent, int layer, Mesh mesh, Material material)
    {
        var part = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
        part.transform.SetParent(parent, false);
        part.layer = layer;
        part.GetComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = part.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        return renderer;
    }
}
