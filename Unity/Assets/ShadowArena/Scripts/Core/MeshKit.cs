using System.Collections.Generic;
using UnityEngine;

namespace ShadowArena
{
    public static class MeshKit
    {
        static readonly Dictionary<string, Mesh> cache = new Dictionary<string, Mesh>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache()
        {
            cache.Clear();
        }

        public static Mesh Box(Vector3 size)
        {
            string key = "box" + size.ToString("F3");
            Mesh mesh;
            if (cache.TryGetValue(key, out mesh) && mesh != null)
            {
                return mesh;
            }
            mesh = BuildBox(size, Vector3.zero, false);
            cache[key] = mesh;
            return mesh;
        }

        public static Mesh WorldBox(Vector3 size, Vector3 centre)
        {
            return BuildBox(size, centre, true);
        }

        static Mesh BuildBox(Vector3 size, Vector3 centre, bool worldUv)
        {
            Vector3 half = size * 0.5f;
            List<Vector3> vertices = new List<Vector3>();
            List<Vector3> normals = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> triangles = new List<int>();
            Vector3[] faceNormals = new Vector3[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (Vector3 normal in faceNormals)
            {
                Vector3 axisU;
                Vector3 axisV;
                if (Mathf.Abs(normal.y) > 0.5f)
                {
                    axisU = Vector3.right;
                    axisV = Vector3.forward;
                    if (normal.y < 0f)
                    {
                        axisV = Vector3.back;
                    }
                }
                else
                {
                    axisV = Vector3.up;
                    axisU = Vector3.Cross(normal, Vector3.up);
                }
                int start = vertices.Count;
                float[] signsU = new float[] { -1f, 1f, 1f, -1f };
                float[] signsV = new float[] { -1f, -1f, 1f, 1f };
                for (int corner = 0; corner < 4; corner++)
                {
                    Vector3 local = Vector3.Scale(normal + axisU * signsU[corner] + axisV * signsV[corner], half);
                    vertices.Add(local);
                    normals.Add(normal);
                    Vector3 uvSource = local;
                    if (worldUv)
                    {
                        uvSource = local + centre;
                    }
                    uvs.Add(new Vector2(Vector3.Dot(uvSource, axisU), Vector3.Dot(uvSource, axisV)));
                }
                triangles.Add(start);
                triangles.Add(start + 2);
                triangles.Add(start + 1);
                triangles.Add(start);
                triangles.Add(start + 3);
                triangles.Add(start + 2);
            }
            return Finish("Box", vertices, normals, uvs, triangles);
        }

        public static Mesh Cylinder(float radius, float height, int segments)
        {
            string key = "cyl" + radius.ToString("F3") + "_" + height.ToString("F3") + "_" + segments;
            Mesh mesh;
            if (cache.TryGetValue(key, out mesh) && mesh != null)
            {
                return mesh;
            }
            List<Vector3> vertices = new List<Vector3>();
            List<Vector3> normals = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> triangles = new List<int>();
            float half = height * 0.5f;
            float circumference = Mathf.PI * 2f * radius;
            for (int i = 0; i <= segments; i++)
            {
                float angle = (float)i / segments * Mathf.PI * 2f;
                Vector3 direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                vertices.Add(direction * radius + Vector3.down * half);
                vertices.Add(direction * radius + Vector3.up * half);
                normals.Add(direction);
                normals.Add(direction);
                float u = (float)i / segments * circumference;
                uvs.Add(new Vector2(u, 0f));
                uvs.Add(new Vector2(u, height));
            }
            for (int i = 0; i < segments; i++)
            {
                int a = i * 2;
                triangles.Add(a);
                triangles.Add(a + 1);
                triangles.Add(a + 2);
                triangles.Add(a + 2);
                triangles.Add(a + 1);
                triangles.Add(a + 3);
            }
            for (int cap = 0; cap < 2; cap++)
            {
                float y = -half;
                Vector3 normal = Vector3.down;
                if (cap == 1)
                {
                    y = half;
                    normal = Vector3.up;
                }
                int centreIndex = vertices.Count;
                vertices.Add(new Vector3(0f, y, 0f));
                normals.Add(normal);
                uvs.Add(Vector2.zero);
                for (int i = 0; i <= segments; i++)
                {
                    float angle = (float)i / segments * Mathf.PI * 2f;
                    Vector3 point = new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius);
                    vertices.Add(point);
                    normals.Add(normal);
                    uvs.Add(new Vector2(point.x, point.z));
                }
                for (int i = 0; i < segments; i++)
                {
                    if (cap == 1)
                    {
                        triangles.Add(centreIndex);
                        triangles.Add(centreIndex + i + 2);
                        triangles.Add(centreIndex + i + 1);
                    }
                    else
                    {
                        triangles.Add(centreIndex);
                        triangles.Add(centreIndex + i + 1);
                        triangles.Add(centreIndex + i + 2);
                    }
                }
            }
            mesh = Finish("Cylinder", vertices, normals, uvs, triangles);
            cache[key] = mesh;
            return mesh;
        }

        public static Mesh Quad(float width, float height)
        {
            string key = "quad" + width.ToString("F3") + "_" + height.ToString("F3");
            Mesh mesh;
            if (cache.TryGetValue(key, out mesh) && mesh != null)
            {
                return mesh;
            }
            float w = width * 0.5f;
            float h = height * 0.5f;
            List<Vector3> vertices = new List<Vector3> { new Vector3(-w, -h, 0f), new Vector3(w, -h, 0f), new Vector3(w, h, 0f), new Vector3(-w, h, 0f) };
            List<Vector3> normals = new List<Vector3> { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            List<Vector2> uvs = new List<Vector2> { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            List<int> triangles = new List<int> { 0, 2, 1, 0, 3, 2 };
            mesh = Finish("Quad", vertices, normals, uvs, triangles);
            cache[key] = mesh;
            return mesh;
        }

        public static Mesh Sphere(float radius, int segments, int rings, bool hemisphere)
        {
            string key = "sphere" + radius.ToString("F3") + "_" + segments + "_" + rings + "_" + hemisphere;
            Mesh mesh;
            if (cache.TryGetValue(key, out mesh) && mesh != null)
            {
                return mesh;
            }
            List<Vector3> vertices = new List<Vector3>();
            List<Vector3> normals = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> triangles = new List<int>();
            float maxLatitude = Mathf.PI;
            if (hemisphere)
            {
                maxLatitude = Mathf.PI * 0.5f;
            }
            for (int ring = 0; ring <= rings; ring++)
            {
                float latitude = (float)ring / rings * maxLatitude;
                for (int segment = 0; segment <= segments; segment++)
                {
                    float longitude = (float)segment / segments * Mathf.PI * 2f;
                    Vector3 normal = new Vector3(Mathf.Sin(latitude) * Mathf.Cos(longitude), Mathf.Cos(latitude), Mathf.Sin(latitude) * Mathf.Sin(longitude));
                    vertices.Add(normal * radius);
                    normals.Add(normal);
                    uvs.Add(new Vector2((float)segment / segments, (float)ring / rings));
                }
            }
            int stride = segments + 1;
            for (int ring = 0; ring < rings; ring++)
            {
                for (int segment = 0; segment < segments; segment++)
                {
                    int a = ring * stride + segment;
                    int b = a + stride;
                    triangles.Add(a);
                    triangles.Add(a + 1);
                    triangles.Add(b);
                    triangles.Add(a + 1);
                    triangles.Add(b + 1);
                    triangles.Add(b);
                }
            }
            if (hemisphere)
            {
                int centreIndex = vertices.Count;
                vertices.Add(Vector3.zero);
                normals.Add(Vector3.down);
                uvs.Add(Vector2.zero);
                for (int segment = 0; segment <= segments; segment++)
                {
                    float longitude = (float)segment / segments * Mathf.PI * 2f;
                    vertices.Add(new Vector3(Mathf.Cos(longitude), 0f, Mathf.Sin(longitude)) * radius);
                    normals.Add(Vector3.down);
                    uvs.Add(Vector2.zero);
                }
                for (int segment = 0; segment < segments; segment++)
                {
                    triangles.Add(centreIndex);
                    triangles.Add(centreIndex + segment + 1);
                    triangles.Add(centreIndex + segment + 2);
                }
            }
            mesh = Finish("Sphere", vertices, normals, uvs, triangles);
            cache[key] = mesh;
            return mesh;
        }

        static Mesh Finish(string name, List<Vector3> vertices, List<Vector3> normals, List<Vector2> uvs, List<int> triangles)
        {
            Mesh mesh = new Mesh();
            mesh.name = name;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static GameObject MeshObject(string name, Transform parent, Mesh mesh, Material material, bool shadows)
        {
            GameObject item = new GameObject(name);
            item.transform.SetParent(parent, false);
            item.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = item.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            if (shadows)
            {
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            else
            {
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return item;
        }
    }
}
