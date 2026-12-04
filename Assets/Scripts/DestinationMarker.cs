using UnityEngine;
using UnityEngine.Rendering;
using TMPro;

public class DestinationMarker : MonoBehaviour
{
    Transform panel;
    Transform[] discs = new Transform[3];
    Vector3 baseScale;
    float start;

    void Awake()
    {
        baseScale = transform.localScale;
        Material green = Lit(new Color(0.1f, 0.75f, 0.2f));
        Material white = Lit(new Color(0.96f, 0.96f, 0.96f));
        Color dark = new Color(0.1f, 0.12f, 0.15f);

        panel = new GameObject("Panel").transform;
        panel.SetParent(transform, false);

        // pill border + white face
        Pill(2.2f, 0.8f, 0.1f, 0, green);
        Pill(2.04f, 0.64f, 0.1f, -0.02f, white);

        // pointer tail (diamond, top half hidden inside panel)
        P(PrimitiveType.Cube, panel, new Vector3(0, -0.4f, 0), new Vector3(0.34f, 0.34f, 0.06f), new Vector3(0, 0, 45), green);

        // pin icon
        P(PrimitiveType.Sphere, panel, new Vector3(-0.75f, 0.05f, -0.075f), new Vector3(0.32f, 0.32f, 0.08f), Vector3.zero, green);
        P(PrimitiveType.Cube, panel, new Vector3(-0.75f, -0.02f, -0.075f), new Vector3(0.2f, 0.2f, 0.08f), new Vector3(0, 0, 45), green);
        // check mark
        P(PrimitiveType.Cube, panel, new Vector3(-0.782f, 0.022f, -0.125f), new Vector3(0.09f, 0.035f, 0.02f), new Vector3(0, 0, -45), white);
        P(PrimitiveType.Cube, panel, new Vector3(-0.69f, 0.05f, -0.125f), new Vector3(0.17f, 0.035f, 0.02f), new Vector3(0, 0, 45), white);

        // text
        Txt("Destination", 0.12f, dark);
        Txt("Reached!", -0.12f, new Color(0.1f, 0.75f, 0.2f));

        // ground discs
        float[] sizes = { 1.8f, 1.3f, 0.8f };
        for (int i = 0; i < 3; i++)
            discs[i] = P(PrimitiveType.Cylinder, transform, new Vector3(0, i * 0.005f, 0),
                new Vector3(sizes[i], 0.005f, sizes[i]), Vector3.zero, Glow(new Color(0.2f, 1f, 0.3f, 0.3f)));

        // beam
        P(PrimitiveType.Cylinder, transform, new Vector3(0, 0.2f, 0), new Vector3(0.7f, 0.2f, 0.7f), Vector3.zero, Glow(new Color(0.2f, 1f, 0.3f, 0.25f)));

        // sparkles
        GameObject go = new GameObject("Sparkles");
        go.transform.SetParent(transform, false);
        go.transform.localRotation = Quaternion.Euler(-90, 0, 0);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.startLifetime = 2.5f;
        main.startSpeed = 0.3f;
        main.startSize = 0.04f;
        main.startColor = new Color(0.5f, 1f, 0.5f);
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 0;
        shape.radius = 0.6f;
        var em = ps.emission;
        em.rateOverTime = 12;
        go.GetComponent<ParticleSystemRenderer>().material = Glow(Color.white);
    }

    void OnEnable() { start = Time.time; }

    void Update()
    {
        // pop-in, ease out
        float k = Mathf.Clamp01((Time.time - start) / 0.5f);
        transform.localScale = baseScale * (1 - Mathf.Pow(1 - k, 3));

        // float bob
        panel.localPosition = new Vector3(0, 1f + Mathf.Sin(Time.time * 2f) * 0.04f, 0);

        // pulsing discs
        for (int i = 0; i < 3; i++)
        {
            float s = 1 + 0.05f * Mathf.Sin(Time.time * 3f - i);
            float b = new float[] { 1.8f, 1.3f, 0.8f }[i];
            discs[i].localScale = new Vector3(b * s, 0.005f, b * s);
        }
    }

    void LateUpdate()
    {
        // billboard on Y only
        if (Camera.main == null) return;
        Vector3 d = Camera.main.transform.position - transform.position;
        d.y = 0;
        if (d != Vector3.zero) transform.rotation = Quaternion.LookRotation(-d);
    }

    void Pill(float w, float h, float d, float z, Material m)
    {
        P(PrimitiveType.Cube, panel, new Vector3(0, 0, z), new Vector3(w - h, h, d), Vector3.zero, m);
        for (int s = -1; s <= 1; s += 2)
            P(PrimitiveType.Cylinder, panel, new Vector3(s * (w - h) / 2, 0, z), new Vector3(h, d / 2, h), new Vector3(90, 0, 0), m);
    }

    Transform P(PrimitiveType t, Transform parent, Vector3 pos, Vector3 scale, Vector3 rot, Material m)
    {
        GameObject o = GameObject.CreatePrimitive(t);
        Destroy(o.GetComponent<Collider>());
        o.transform.SetParent(parent, false);
        o.transform.localPosition = pos;
        o.transform.localScale = scale;
        o.transform.localEulerAngles = rot;
        o.GetComponent<Renderer>().material = m;
        return o.transform;
    }

    void Txt(string s, float y, Color c)
    {
        GameObject o = new GameObject(s);
        o.transform.SetParent(panel, false);
        o.transform.localPosition = new Vector3(0.3f, y, -0.08f);
        TextMeshPro t = o.AddComponent<TextMeshPro>();
        t.text = s;
        t.fontSize = 2.4f;
        t.fontStyle = FontStyles.Bold;
        t.color = c;
        t.alignment = TextAlignmentOptions.Center;
        t.rectTransform.sizeDelta = new Vector2(1.5f, 0.4f);
    }

    Material Lit(Color c)
    {
        Material m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Smoothness", 0.4f);
        return m;
    }

    Material Glow(Color c)
    {
        Material m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Surface", 1);
        m.SetFloat("_Blend", 2);
        m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        m.SetInt("_DstBlend", (int)BlendMode.One);
        m.SetInt("_ZWrite", 0);
        m.SetOverrideTag("RenderType", "Transparent");
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent;
        return m;
    }
}