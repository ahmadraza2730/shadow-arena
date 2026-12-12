using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ShadowArena
{
    public class WeaponVisual : MonoBehaviour
    {
        public Vector3 MuzzleLocal = new Vector3(0f, 0.03f, 0.5f);
        public float SightHeight = 0.075f;

        readonly List<Renderer> renderers = new List<Renderer>();
        Material dark;
        ShadowCastingMode shadowMode = ShadowCastingMode.On;

        public void Build(WeaponData data, bool shadows)
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                Destroy(transform.GetChild(i).gameObject);
            }
            renderers.Clear();
            dark = Look.Plain(new Color(0.07f, 0.07f, 0.08f), 0.6f, 0.6f);
            Bounds bounds;
            GameObject prefab = null;
            if (data.Model != "")
            {
                prefab = Resources.Load<GameObject>("Models/Guns/" + data.Model);
            }
            if (prefab != null)
            {
                GameObject model = Instantiate(prefab, transform);
                model.name = "Model";
                model.transform.localPosition = Vector3.zero;
                foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>())
                {
                    renderers.Add(renderer);
                }
                Restyle(model);
                NormaliseOrientation(model.transform);
                bounds = LocalBounds();
            }
            else
            {
                bounds = BuildBoxGun(data);
            }
            float top = bounds.max.y;
            float back = bounds.min.z;
            float front = bounds.max.z;
            float barrelY = top - 0.045f;
            SightHeight = top + 0.004f;
            string scope = data.AttachmentIn("scope");
            if (scope != "" || data.Category == "sniper")
            {
                bool longScope = scope == "scope_4x" || scope == "scope_8x" || data.Category == "sniper";
                float scopeLength = 0.06f;
                if (longScope)
                {
                    scopeLength = 0.24f;
                }
                float scopeZ = Mathf.Lerp(front, back, 0.56f);
                float tubeY = top + 0.022f;
                Tube(0.010f, scopeLength, new Vector3(0f, tubeY, scopeZ));
                Tube(0.014f, 0.045f, new Vector3(0f, tubeY, scopeZ + scopeLength * 0.5f));
                Tube(0.012f, 0.03f, new Vector3(0f, tubeY, scopeZ - scopeLength * 0.5f));
                Box(new Vector3(0.012f, 0.022f, 0.014f), new Vector3(0f, top + 0.008f, scopeZ + 0.04f), dark, 0f);
                Box(new Vector3(0.012f, 0.022f, 0.014f), new Vector3(0f, top + 0.008f, scopeZ - 0.04f), dark, 0f);
                SightHeight = tubeY;
            }
            string muzzle = data.AttachmentIn("muzzle");
            if (muzzle == "muzzle_suppressor")
            {
                Tube(0.018f, 0.17f, new Vector3(0f, barrelY, front + 0.085f));
                front += 0.17f;
            }
            else if (muzzle != "")
            {
                Box(new Vector3(0.03f, 0.03f, 0.05f), new Vector3(0f, barrelY, front + 0.025f), dark, 0f);
                front += 0.05f;
            }
            MuzzleLocal = new Vector3(0f, barrelY, front);
            if (shadows)
            {
                SetShadowMode(shadowMode);
            }
            else
            {
                SetShadowMode(ShadowCastingMode.Off);
            }
        }

        public Vector3 MuzzleWorld()
        {
            return transform.TransformPoint(MuzzleLocal);
        }

        public void SetShadowMode(ShadowCastingMode mode)
        {
            shadowMode = mode;
            foreach (Renderer renderer in renderers)
            {
                if (renderer != null)
                {
                    renderer.shadowCastingMode = mode;
                }
            }
        }

        public void SetVisible(bool visible)
        {
            foreach (Renderer renderer in renderers)
            {
                if (renderer != null)
                {
                    renderer.enabled = visible;
                }
            }
        }

        void NormaliseOrientation(Transform model)
        {
            Bounds bounds = LocalBounds();
            Vector3 size = bounds.size;
            if (size.x > size.z && size.x > size.y)
            {
                model.localRotation = Quaternion.Euler(0f, -90f, 0f) * model.localRotation;
            }
        }

        void Restyle(GameObject model)
        {
            foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>())
            {
                Material[] source = renderer.sharedMaterials;
                Material[] styled = new Material[source.Length];
                for (int i = 0; i < source.Length; i++)
                {
                    Color color = new Color(0.5f, 0.5f, 0.5f);
                    if (source[i] != null && source[i].HasProperty("_BaseColor"))
                    {
                        color = source[i].GetColor("_BaseColor");
                    }
                    else if (source[i] != null && source[i].HasProperty("_Color"))
                    {
                        color = source[i].GetColor("_Color");
                    }
                    float brightness = color.maxColorComponent;
                    if (brightness < 0.12f)
                    {
                        float shade = 0.09f + brightness * 1.6f;
                        styled[i] = Look.Plain(new Color(shade, shade, shade * 1.05f), 0.75f, 0.55f);
                    }
                    else if (brightness > 0.7f && color.r - color.b < 0.1f)
                    {
                        styled[i] = Look.Plain(new Color(0.22f, 0.22f, 0.21f), 0.2f, 0.35f);
                    }
                    else
                    {
                        styled[i] = Look.Plain(color, 0.45f, 0.5f);
                    }
                }
                renderer.sharedMaterials = styled;
            }
        }

        Bounds LocalBounds()
        {
            Bounds result = new Bounds(Vector3.zero, Vector3.zero);
            bool first = true;
            foreach (Renderer renderer in renderers)
            {
                MeshFilter filter = renderer.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null)
                {
                    continue;
                }
                Bounds meshBounds = filter.sharedMesh.bounds;
                Vector3 extents = meshBounds.extents;
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 offset = new Vector3(extents.x, extents.y, extents.z);
                    if ((corner & 1) != 0)
                    {
                        offset.x = -offset.x;
                    }
                    if ((corner & 2) != 0)
                    {
                        offset.y = -offset.y;
                    }
                    if ((corner & 4) != 0)
                    {
                        offset.z = -offset.z;
                    }
                    Vector3 point = transform.InverseTransformPoint(filter.transform.TransformPoint(meshBounds.center + offset));
                    if (first)
                    {
                        result = new Bounds(point, Vector3.zero);
                        first = false;
                    }
                    else
                    {
                        result.Encapsulate(point);
                    }
                }
            }
            return result;
        }

        void Box(Vector3 size, Vector3 position, Material material, float tiltDegrees)
        {
            GameObject part = MeshKit.MeshObject("Part", transform, MeshKit.Box(size), material, true);
            part.transform.localPosition = position;
            part.transform.localRotation = Quaternion.Euler(tiltDegrees, 0f, 0f);
            renderers.Add(part.GetComponent<Renderer>());
        }

        void Tube(float radius, float length, Vector3 position)
        {
            GameObject part = MeshKit.MeshObject("Tube", transform, MeshKit.Cylinder(radius, length, 12), dark, true);
            part.transform.localPosition = position;
            part.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            renderers.Add(part.GetComponent<Renderer>());
        }

        Bounds BuildBoxGun(WeaponData data)
        {
            Material body = Look.Plain(data.ModelColor, 0.5f, 0.55f);
            float length = data.ModelLength;
            bool isPistol = data.Category == "pistol";
            float bodyLength = length * 0.45f;
            if (isPistol)
            {
                bodyLength = length * 0.9f;
            }
            Box(new Vector3(0.045f, 0.07f, bodyLength), new Vector3(0f, 0.03f, bodyLength * 0.5f - 0.04f), body, 0f);
            Box(new Vector3(0.036f, 0.11f, 0.04f), new Vector3(0f, -0.04f, -0.02f), dark, -17f);
            float front = bodyLength - 0.04f;
            if (!isPistol)
            {
                float barrelLength = length * 0.42f;
                Box(new Vector3(0.022f, 0.022f, barrelLength), new Vector3(0f, 0.035f, front + barrelLength * 0.5f), dark, 0f);
                front += barrelLength;
                Box(new Vector3(0.04f, 0.06f, length * 0.26f), new Vector3(0f, 0.02f, -0.04f - length * 0.13f), body, 0f);
                Box(new Vector3(0.035f, 0.12f, 0.045f), new Vector3(0f, -0.06f, bodyLength * 0.45f), dark, -3f);
            }
            float back = -0.04f - length * 0.26f;
            Bounds bounds = new Bounds();
            bounds.SetMinMax(new Vector3(-0.025f, -0.1f, back), new Vector3(0.025f, 0.08f, front));
            return bounds;
        }
    }
}
