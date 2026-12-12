using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace ShadowArena
{
    public class ArenaBuilder : MonoBehaviour
    {
        public List<Vector3>[] Spawns = new List<Vector3>[] { new List<Vector3>(), new List<Vector3>() };
        public List<float>[] SpawnYaws = new List<float>[] { new List<float>(), new List<float>() };
        public List<Vector3>[] SniperSpots = new List<Vector3>[] { new List<Vector3>(), new List<Vector3>() };
        public List<Vector3> CoverPoints = new List<Vector3>();
        public List<Vector3> Hotspots = new List<Vector3>();
        public List<Vector3> LampPoints = new List<Vector3>();
        public List<Dictionary<string, object>> VehicleSpots = new List<Dictionary<string, object>>();

        NavMeshDataInstance navInstance;
        Transform geometry;

        public void Build()
        {
            TextAsset asset = Resources.Load<TextAsset>("Data/map");
            if (asset == null)
            {
                Debug.LogError("Map data missing");
                return;
            }
            Dictionary<string, object> data = Json.Dict(Json.Parse(asset.text));
            GameObject geometryObject = new GameObject("Geometry");
            geometryObject.transform.SetParent(transform, false);
            geometry = geometryObject.transform;
            foreach (object item in Json.List(data["boxes"]))
            {
                Dictionary<string, object> box = Json.Dict(item);
                Vector3 centre = Vector(box["c"]);
                Vector3 size = Vector(box["s"]);
                GameObject piece = new GameObject(Json.Str(box["n"]));
                piece.transform.SetParent(geometry, false);
                piece.transform.localPosition = centre;
                if (Json.Bool(box["v"], true))
                {
                    piece.AddComponent<MeshFilter>().sharedMesh = MeshKit.WorldBox(size, centre);
                    MeshRenderer renderer = piece.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = Look.Map(Json.Str(box["m"]));
                }
                BoxCollider collider = piece.AddComponent<BoxCollider>();
                collider.size = size;
                piece.AddComponent<SurfaceTag>().Surface = Json.Str(box["surf"]);
                piece.isStatic = true;
            }
            foreach (object item in Json.List(data["ramps"]))
            {
                Dictionary<string, object> ramp = Json.Dict(item);
                Vector3 size = Vector(ramp["s"]);
                GameObject piece = MeshKit.MeshObject(Json.Str(ramp["n"]), geometry, MeshKit.Box(size), Look.Map(Json.Str(ramp["m"])), true);
                piece.transform.localPosition = Vector(ramp["c"]);
                piece.transform.localRotation = Rotation(ramp["q"]);
                BoxCollider collider = piece.AddComponent<BoxCollider>();
                collider.size = size;
                piece.AddComponent<SurfaceTag>().Surface = Json.Str(ramp["surf"]);
                piece.isStatic = true;
            }
            foreach (object item in Json.List(data["cyls"]))
            {
                Dictionary<string, object> cylinder = Json.Dict(item);
                float radius = Json.Float(cylinder["r"]);
                float height = Json.Float(cylinder["h"]);
                Mesh mesh = MeshKit.Cylinder(radius, height, 14);
                GameObject piece = MeshKit.MeshObject(Json.Str(cylinder["n"]), geometry, mesh, Look.Map(Json.Str(cylinder["m"])), true);
                piece.transform.localPosition = Vector(cylinder["c"]);
                MeshCollider collider = piece.AddComponent<MeshCollider>();
                collider.sharedMesh = mesh;
                collider.convex = true;
                piece.AddComponent<SurfaceTag>().Surface = Json.Str(cylinder["surf"]);
                piece.isStatic = true;
            }
            foreach (object item in Json.List(data["decor"]))
            {
                Dictionary<string, object> decor = Json.Dict(item);
                string kind = Json.Str(decor["mesh"]);
                Vector3 size = Vector(decor["s"]);
                Mesh mesh;
                if (kind == "cyl")
                {
                    mesh = MeshKit.Cylinder(size.x, size.y, 14);
                }
                else if (kind == "quad")
                {
                    mesh = MeshKit.Quad(size.x, size.y);
                }
                else if (kind == "dome")
                {
                    mesh = MeshKit.Sphere(size.x, 28, 14, true);
                }
                else
                {
                    mesh = MeshKit.Box(size);
                }
                string materialName = Json.Str(decor["m"]);
                GameObject piece = MeshKit.MeshObject(Json.Str(decor["n"]), geometry, mesh, Look.Map(materialName), kind != "quad");
                piece.transform.localPosition = Vector(decor["c"]);
                piece.transform.localRotation = Rotation(decor["q"]);
                if (kind == "dome" && size.x > 0.01f)
                {
                    piece.transform.localScale = new Vector3(1f, size.y / size.x, 1f);
                }
                piece.isStatic = true;
                if (materialName == "lamp")
                {
                    LampPoints.Add(piece.transform.position);
                }
            }
            List<object> spawnLists = Json.List(data["spawns"]);
            List<object> sniperLists = Json.List(data["snipers"]);
            for (int team = 0; team < 2; team++)
            {
                foreach (object spawn in Json.List(spawnLists[team]))
                {
                    List<object> values = Json.List(spawn);
                    Spawns[team].Add(new Vector3(Json.Float(values[0]), Json.Float(values[1]), Json.Float(values[2])));
                    SpawnYaws[team].Add(Json.Float(values[3]));
                }
                foreach (object spot in Json.List(sniperLists[team]))
                {
                    SniperSpots[team].Add(Vector(spot));
                }
            }
            foreach (object point in Json.List(data["cover"]))
            {
                CoverPoints.Add(Vector(point));
            }
            foreach (object point in Json.List(data["hotspots"]))
            {
                Hotspots.Add(Vector(point));
            }
            if (data.ContainsKey("vehicles"))
            {
                foreach (object spot in Json.List(data["vehicles"]))
                {
                    VehicleSpots.Add(Json.Dict(spot));
                }
            }
            StaticBatchingUtility.Combine(geometryObject);
        }

        public void BakeNavigation()
        {
            List<NavMeshBuildSource> sources = new List<NavMeshBuildSource>();
            Bounds area = new Bounds(new Vector3(0f, 4f, 0f), new Vector3(190f, 20f, 130f));
            NavMeshBuilder.CollectSources(area, Game.MaskWorld, NavMeshCollectGeometry.PhysicsColliders, 0, new List<NavMeshBuildMarkup>(), sources);
            NavMeshBuildSettings settings = NavMesh.GetSettingsByID(0);
            settings.agentRadius = 0.45f;
            settings.agentHeight = 1.75f;
            settings.agentClimb = 0.4f;
            settings.agentSlope = 40f;
            settings.overrideVoxelSize = true;
            settings.voxelSize = 0.2f;
            NavMeshData navData = NavMeshBuilder.BuildNavMeshData(settings, sources, area, Vector3.zero, Quaternion.identity);
            if (navData != null)
            {
                navInstance = NavMesh.AddNavMeshData(navData);
            }
        }

        void OnDestroy()
        {
            if (navInstance.valid)
            {
                navInstance.Remove();
            }
        }

        static Vector3 Vector(object value)
        {
            List<object> values = Json.List(value);
            if (values.Count < 3)
            {
                return Vector3.zero;
            }
            return new Vector3(Json.Float(values[0]), Json.Float(values[1]), Json.Float(values[2]));
        }

        static Quaternion Rotation(object value)
        {
            List<object> values = Json.List(value);
            if (values.Count < 4)
            {
                return Quaternion.identity;
            }
            return new Quaternion(Json.Float(values[0]), Json.Float(values[1]), Json.Float(values[2]), Json.Float(values[3]));
        }
    }
}
