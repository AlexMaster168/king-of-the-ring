using System.Collections.Generic;
using UnityEngine;

public class CrowdAnim : MonoBehaviour
{
    public readonly List<Transform> people = new List<Transform>();
    public readonly List<float> baseY = new List<float>();
    public readonly List<float> phases = new List<float>();
    public float excite;

    void Update()
    {
        excite = Mathf.MoveTowards(excite, 0f, Time.deltaTime * 0.35f);
        float t = Time.time;
        for (int i = 0; i < people.Count; i++)
        {
            var p = people[i].localPosition;
            p.y = baseY[i] + Mathf.Abs(Mathf.Sin(t * (3f + excite * 6f) + phases[i])) * (0.03f + excite * 0.3f);
            people[i].localPosition = p;
        }
    }
}

public static class RingBuilder
{
    static readonly List<Material> created = new List<Material>();

    static Material Mat(Color c)
    {
        var m = Mats.New(c);
        created.Add(m);
        return m;
    }

    static Transform Prim(PrimitiveType t, Transform parent, Vector3 pos, Vector3 scale, Material m)
    {
        var go = GameObject.CreatePrimitive(t);
        Object.Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = m;
        return go.transform;
    }

    public static GameObject Build(RingDef def, out CrowdAnim crowd)
    {
        foreach (var m in created) Object.Destroy(m);
        created.Clear();

        var root = new GameObject("Ring_" + def.name);
        var tr = root.transform;

        // Пол арены и ринг
        Prim(PrimitiveType.Cube, tr, new Vector3(0, -1.35f, 0), new Vector3(70, 0.1f, 70), Mat(def.fog * 1.6f));
        Prim(PrimitiveType.Cube, tr, new Vector3(0, -0.8f, 0), new Vector3(11f, 1.0f, 11f), Mat(def.apron));
        Prim(PrimitiveType.Cube, tr, new Vector3(0, -0.25f, 0), new Vector3(10f, 0.5f, 10f), Mat(def.floor));
        Prim(PrimitiveType.Cylinder, tr, new Vector3(0, 0.005f, 0), new Vector3(3f, 0.01f, 3f), Mat(def.accent));

        // Стойки и угловые подушки (красный угол — игрок, синий — соперник)
        var postM = Mat(def.posts);
        var red = Mat(new Color(0.8f, 0.1f, 0.1f));
        var blue = Mat(new Color(0.1f, 0.25f, 0.8f));
        var white = Mat(new Color(0.9f, 0.9f, 0.9f));
        for (int sx = -1; sx <= 1; sx += 2)
        for (int sz = -1; sz <= 1; sz += 2)
        {
            var pos = new Vector3(sx * 4.9f, 0.8f, sz * 4.9f);
            Prim(PrimitiveType.Cylinder, tr, pos, new Vector3(0.18f, 0.8f, 0.18f), postM);
            var pad = sx < 0 && sz < 0 ? red : sx > 0 && sz > 0 ? blue : white;
            Prim(PrimitiveType.Cube, tr, pos + Vector3.up * 0.1f, new Vector3(0.3f, 1.1f, 0.3f), pad);
        }

        // Канаты
        var ropeM = Mat(def.ropes);
        foreach (float y in new[] { 0.5f, 0.9f, 1.3f })
        {
            Prim(PrimitiveType.Cube, tr, new Vector3(0, y, 4.9f), new Vector3(9.8f, 0.06f, 0.06f), ropeM);
            Prim(PrimitiveType.Cube, tr, new Vector3(0, y, -4.9f), new Vector3(9.8f, 0.06f, 0.06f), ropeM);
            Prim(PrimitiveType.Cube, tr, new Vector3(4.9f, y, 0), new Vector3(0.06f, 0.06f, 9.8f), ropeM);
            Prim(PrimitiveType.Cube, tr, new Vector3(-4.9f, y, 0), new Vector3(0.06f, 0.06f, 9.8f), ropeM);
        }

        // Световая ферма над рингом
        Prim(PrimitiveType.Cube, tr, new Vector3(0, 8.5f, 0), new Vector3(4f, 0.25f, 4f), Mat(new Color(0.08f, 0.08f, 0.08f)));

        // Трибуны и зрители
        var crowdGo = new GameObject("Crowd");
        crowdGo.transform.SetParent(tr, false);
        crowd = crowdGo.AddComponent<CrowdAnim>();
        var seatM = Mat(def.apron * 0.7f);
        var palette = new List<Material>();
        Color[] shirts =
        {
            new Color(0.8f, 0.2f, 0.2f), new Color(0.2f, 0.4f, 0.8f), new Color(0.9f, 0.9f, 0.9f), new Color(0.15f, 0.15f, 0.15f),
            new Color(0.9f, 0.75f, 0.2f), new Color(0.25f, 0.6f, 0.3f), new Color(0.5f, 0.3f, 0.6f), def.accent
        };
        foreach (var c in shirts) palette.Add(Mat(Color.Lerp(c, def.light, 0.15f)));
        Color[] skins = { new Color(0.95f, 0.8f, 0.68f), new Color(0.78f, 0.56f, 0.4f), new Color(0.5f, 0.33f, 0.2f) };
        var skinM = new List<Material>();
        foreach (var c in skins) skinM.Add(Mat(c));

        for (int r = 0; r < def.rows; r++)
        {
            float h = 8f + r * 1.2f;
            float top = -1.3f + 0.55f * (r + 1);
            float height = top + 1.3f;
            float cy = -1.3f + height * 0.5f;
            Prim(PrimitiveType.Cube, tr, new Vector3(0, cy, h), new Vector3(2 * h + 1.2f, height, 1.2f), seatM);
            Prim(PrimitiveType.Cube, tr, new Vector3(0, cy, -h), new Vector3(2 * h + 1.2f, height, 1.2f), seatM);
            Prim(PrimitiveType.Cube, tr, new Vector3(h, cy, 0), new Vector3(1.2f, height, 2 * h + 1.2f), seatM);
            Prim(PrimitiveType.Cube, tr, new Vector3(-h, cy, 0), new Vector3(1.2f, height, 2 * h + 1.2f), seatM);

            for (float s = -h; s <= h; s += 0.85f)
            {
                AddPerson(crowd, def, palette, skinM, new Vector3(s, top, h));
                AddPerson(crowd, def, palette, skinM, new Vector3(s, top, -h));
                if (Mathf.Abs(s) < h - 0.5f)
                {
                    AddPerson(crowd, def, palette, skinM, new Vector3(h, top, s));
                    AddPerson(crowd, def, palette, skinM, new Vector3(-h, top, s));
                }
            }
        }

        // Большие экраны над трибунами
        var screenM = Mat(def.accent);
        float sh = 8f + def.rows * 1.2f + 1f;
        Prim(PrimitiveType.Cube, tr, new Vector3(0, 6f, sh), new Vector3(8f, 3f, 0.3f), screenM);
        Prim(PrimitiveType.Cube, tr, new Vector3(0, 6f, -sh), new Vector3(8f, 3f, 0.3f), screenM);
        Prim(PrimitiveType.Cube, tr, new Vector3(sh, 6f, 0), new Vector3(0.3f, 3f, 8f), screenM);
        Prim(PrimitiveType.Cube, tr, new Vector3(-sh, 6f, 0), new Vector3(0.3f, 3f, 8f), screenM);

        // Свет
        var spot = new GameObject("RingSpot").AddComponent<Light>();
        spot.transform.SetParent(tr, false);
        spot.type = LightType.Spot;
        spot.transform.localPosition = new Vector3(0, 9f, 0);
        spot.transform.localRotation = Quaternion.Euler(90, 0, 0);
        spot.spotAngle = 75f;
        spot.range = 25f;
        spot.intensity = 4f;
        spot.color = def.light;
        spot.shadows = LightShadows.Soft;

        var dir = new GameObject("Fill").AddComponent<Light>();
        dir.transform.SetParent(tr, false);
        dir.type = LightType.Directional;
        dir.transform.localRotation = Quaternion.Euler(50, 30, 0);
        dir.intensity = 0.55f;
        dir.color = Color.Lerp(def.light, Color.white, 0.5f);

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = def.ambient;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = def.fog;
        RenderSettings.fogStartDistance = 14f;
        RenderSettings.fogEndDistance = 40f;
        return root;
    }

    static void AddPerson(CrowdAnim crowd, RingDef def, List<Material> palette, List<Material> skins, Vector3 pos)
    {
        if (Random.value > def.crowdFill) return;
        var p = new GameObject("Fan").transform;
        p.SetParent(crowd.transform, false);
        p.localPosition = pos;
        Prim(PrimitiveType.Capsule, p, new Vector3(0, 0.5f, 0), new Vector3(0.45f, 0.5f, 0.45f), palette[Random.Range(0, palette.Count)]);
        Prim(PrimitiveType.Sphere, p, new Vector3(0, 1.2f, 0), Vector3.one * 0.32f, skins[Random.Range(0, skins.Count)]);
        crowd.people.Add(p);
        crowd.baseY.Add(pos.y);
        crowd.phases.Add(Random.value * 10f);
    }
}
