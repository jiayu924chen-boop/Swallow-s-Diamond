using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// A single non-interactive mesh above the grid. Resolve centers after layout.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class SpiritTrailGraphic : MaskableGraphic
{
    readonly List<RectTransform> points = new List<RectTransform>();
    float elapsed, speed, interval, beamLength;
    float size;
    Animation pulse;

    internal void Configure(BoardVisualConfig config)
    {
        speed = config ? Mathf.Max(.5f, config.trailCellsPerSecond) : 4.2f;
        interval = config ? Mathf.Max(.2f, config.trailIntervalSeconds) : 1.1f;
        beamLength = config ? Mathf.Max(.5f, config.trailBeamCells) : 3.2f;
        var clip = config ? config.spiritTrailPulse : null;
        raycastTarget = false;
        var group = gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.alpha = .72f;
        if (!clip) return;
        pulse = gameObject.AddComponent<Animation>();
        pulse.playAutomatically = false;
        pulse.cullingType = AnimationCullingType.AlwaysAnimate;
        pulse.AddClip(clip, clip.name);
        pulse.clip = clip;
        pulse.wrapMode = WrapMode.Loop;
    }

    protected override void OnDisable()
    {
        elapsed = 0;
        if (pulse) pulse.Stop();
        base.OnDisable();
    }

    internal void Begin(float cellSize)
    {
        if (pulse && !pulse.isPlaying) pulse.Play();
        size = cellSize;
        points.Clear();
        SetVerticesDirty();
    }

    internal void Point(RectTransform tile) => points.Add(tile);

    void Update()
    {
        elapsed += Time.deltaTime;
        SetVerticesDirty();
    }

    Vector2 Center(int i)
    {
        var tile = points[i];
        return rectTransform.InverseTransformPoint(tile.TransformPoint(tile.rect.center));
    }

    // Each wave travels in history order, including borrowed cells. No wave
    // exists ahead of the first front when the player picks up a spirit.
    float LightAt(float distance, float length)
    {
        float behind = elapsed * speed - distance;
        if (behind <= 0) return 0;
        float spacing = interval * speed;
        float width = Mathf.Min(beamLength, Mathf.Min(length * 1.15f, spacing * .92f));
        float phase = (behind % spacing) / width;
        return phase < 1 ? 4 * phase * (1 - phase) : 0;
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        int length = points.Count - 1;
        if (length < 1) return;

        // Share cross sections at corners. The summed normals form a miter
        // for the board's right-angle bends without layering alpha at the join.
        Vector2 a = Center(0), b = Center(1);
        Vector2 normal = Vector2.Perpendicular(b - a).normalized;
        Vector2 start = normal;
        for (int i = 0; i < length; i++)
        {
            bool last = i == length - 1;
            Vector2 c = last ? b : Center(i + 2);
            Vector2 next = Vector2.Perpendicular(c - b).normalized;
            Vector2 end = last || Vector2.Dot(normal, next) > .5f ? normal : normal + next;
            const int divisions = 16;
            for (int j = i == 0 ? 0 : 1; j <= divisions; j++)
            {
                float t = j / (float)divisions;
                float d = i + t;
                float fade = Mathf.Clamp01(Mathf.Min(d, length - d) * 5f);
                float light = LightAt(d, length);
                float diamond = Mathf.Max(0, 1 - Mathf.Abs(t - .5f) * 8);
                Vector2 cross = normal + (start - normal) * Mathf.Max(0, 1 - 4 * t)
                    + (end - normal) * Mathf.Max(0, 4 * t - 3);
                Section(mesh, Vector2.Lerp(a, b, t), cross * size, light, fade, diamond);
            }
            a = b;
            b = c;
            start = end;
            normal = next;
        }
    }

    static void Section(VertexHelper mesh, Vector2 center, Vector2 cross, float light, float fade, float diamond)
    {
        // A white-hot spine, honey-gold shoulders and a transparent outer edge.
        float core = .012f + .026f * diamond + .041f * light;
        float halo = core + .028f + .109f * light;
        var edge = new Color(1f, .68f, .16f, 0);
        var gold = new Color(1f, .83f, .32f, fade * (.22f + .58f * light));
        var ivory = new Color(1f, .98f, .83f, fade * (.46f + .54f * light));
        int n = mesh.currentVertCount;
        mesh.AddVert(center - cross * halo, edge, Vector2.zero);
        mesh.AddVert(center - cross * core, gold, Vector2.zero);
        mesh.AddVert(center, ivory, Vector2.zero);
        mesh.AddVert(center + cross * core, gold, Vector2.zero);
        mesh.AddVert(center + cross * halo, edge, Vector2.zero);
        if (n == 0) return;
        for (int k = n; k < n + 4; k++)
        {
            mesh.AddTriangle(k - 5, k - 4, k);
            mesh.AddTriangle(k, k - 4, k + 1);
        }
    }
}
