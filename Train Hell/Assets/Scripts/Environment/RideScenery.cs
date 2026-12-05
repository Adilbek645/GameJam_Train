using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Поезд едет: под нижней стеной вагона видны рама и тележки с крутящимися колёсами, под ними
/// уносится назад насыпь со шпалами; в окнах — параллакс (небо, холмы, лес, столбы); на полу — свет из окон,
/// по которому пробегают тени столбов; на стыках рельсов вагон подбрасывает на пиксель.
/// Строится кодом при загрузке вагона (WagonEnvironment), сцены не меняются.
/// </summary>
public class RideScenery : MonoBehaviour
{
    /// <summary>Скорость насыпи под вагоном, юнитов/с (остальные слои — доли от неё).</summary>
    public float speed = 9f;
    public float wagonWidth = 32f;

    class Biome
    {
        public Color sky, hills, trees, ground, light;
        public string track;
        public float trackTint = 1f;
        public string view; // цветной вид из окна из набора: Art/Env/view_{view}_far/near.png
    }

    static Biome For(string biome)
    {
        switch (biome)
        {
            case "winter":
                return new Biome { sky = C("#1d2a4a"), hills = C("#c8e0ea"), trees = C("#2b4a5e"), ground = C("#e8f6ff"), light = C("#bff3ff"), track = "track_snow", view = "snow_forest" };
            case "boiler":
                return new Biome { sky = C("#4a2a52"), hills = C("#2e1d38"), trees = C("#1c1226"), ground = C("#3a2a3e"), light = C("#e8b0e8"), track = "track_dirt", trackTint = 0.9f, view = "night" };
            case "cargo":
                return new Biome { sky = C("#6e9ab8"), hills = C("#5c7a5a"), trees = C("#2e4a34"), ground = C("#6a7a48"), light = C("#e6f0d0"), track = "track_dirt", view = "steppe" };
            case "luxury":
                return new Biome { sky = C("#1a1630"), hills = C("#2e2a4a"), trees = C("#141224"), ground = C("#24203a"), light = C("#c4bcf4"), track = "track_dirt", trackTint = 0.8f, view = "night" };
            default:
                return new Biome { sky = C("#3a3d52"), hills = C("#4a4d63"), trees = C("#24262e"), ground = C("#3b3d45"), light = C("#8ee0f0"), track = "track_dirt", trackTint = 0.85f, view = "night" };
        }
    }

    static Color C(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); return c; }

    Material mat;
    Biome biome;

    // Под вагоном
    SpriteRenderer track;
    readonly List<Transform> bogies = new List<Transform>();
    readonly List<SpriteRenderer> wheels = new List<SpriteRenderer>();
    Sprite[] wheelFrames;
    float trackStartX, bogieY;

    // Окна
    class Layer { public SpriteRenderer sr; public float speed, tile, baseX; }
    readonly List<Layer> layers = new List<Layer>();
    readonly List<Transform> poles = new List<Transform>();
    class WindowLight { public SpriteRenderer sr; public float x0, x1, alpha; }
    readonly List<WindowLight> lights = new List<WindowLight>();

    float time, nextJoint = 0.6f, bump;

    public void Build(string biomeName, Tilemap walls, Material spriteMaterial)
    {
        mat = spriteMaterial;
        biome = For(biomeName);
        BuildUnderframe();
        if (walls != null) BuildWindows(walls);

        // Камера может опуститься ниже вагона — видно колёса и насыпь над нижней панелью HUD
        var follow = FindAnyObjectByType<CameraFollow>();
        if (follow != null) follow.minBounds.y = Mathf.Min(follow.minBounds.y, -3.4f);
    }

    SpriteRenderer NewSprite(string name, Sprite sprite, Vector2 pos, int order, Transform parent = null)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent != null ? parent : transform, false);
        go.transform.position = pos;
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = sprite;
        r.sortingOrder = order;
        if (mat != null) r.sharedMaterial = mat;
        return r;
    }

    static Sprite white;
    static Sprite White()
    {
        if (white != null) return white;
        var tex = Texture2D.whiteTexture;
        return white = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width);
    }

    SpriteRenderer Tiled(string name, Sprite sprite, Vector2 center, float width, int order)
    {
        var r = NewSprite(name, sprite, center, order);
        if (sprite == null) return r;
        r.drawMode = SpriteDrawMode.Tiled;
        r.size = new Vector2(width, sprite.bounds.size.y);
        return r;
    }

    // ================= Под вагоном =================
    void BuildUnderframe()
    {
        float mid = wagonWidth * 0.5f;
        var trackSprite = RunArt.Sprite(biome.track);
        if (trackSprite != null)
        {
            float h = trackSprite.bounds.size.y;
            trackStartX = mid;
            track = Tiled("Track", trackSprite, new Vector2(mid, -0.25f - h * 0.5f), wagonWidth + 10f, -110);
            track.color = new Color(biome.trackTint, biome.trackTint, biome.trackTint);
        }
        var frame = RunArt.Sprite("underframe");
        if (frame != null) Tiled("Underframe", frame, new Vector2(mid, -frame.bounds.size.y * 0.5f), wagonWidth - 0.5f, -48);

        wheelFrames = new[] { RunArt.Sprite("bogie_wheel_0"), RunArt.Sprite("bogie_wheel_1"), RunArt.Sprite("bogie_wheel_2"), RunArt.Sprite("bogie_wheel_3") };
        var bogie = RunArt.Sprite("bogie");
        // Колесо 10 px стоит на рельсе (рельс — 7 px ниже верха насыпи)
        float wheelY = -0.25f - 7f / 16f + 5f / 16f;
        foreach (float bx in new[] { 4.5f, wagonWidth - 4.5f })
        {
            bogieY = wheelY + 1f / 16f;
            var b = NewSprite("Bogie", bogie, new Vector2(bx, bogieY), -46).transform;
            bogies.Add(b);
            foreach (float dx in new[] { -8.5f / 16f, 8.5f / 16f })
                wheels.Add(NewSprite("Wheel", wheelFrames[0], new Vector2(bx + dx, wheelY), -47, b));
        }
    }

    // ================= Окна =================
    void BuildWindows(Tilemap walls)
    {
        var maskSprite = White();
        float glassBottom = 11f, glassTop = 10f;
        var bounds = walls.cellBounds;
        int found = 0;
        for (int y = bounds.yMin; y < bounds.yMax; y++)
            for (int x = bounds.xMin; x < bounds.xMax; x++)
            {
                var cell = new Vector3Int(x, y, 0);
                var s = walls.GetSprite(cell);
                if (s == null || !s.name.Contains("window")) continue;
                bool frost = s.name.Contains("frost");
                Vector3 origin = walls.CellToWorld(cell);

                // Стекло в пикселях тайла: x0..x1, y0..y1 (снизу)
                var rects = new List<RectInt>();
                if (s.name.StartsWith("wall_up_window")) rects.Add(new RectInt(4, 3, 8, 8));       // зимний вагон
                // Вагоны из набора: стекло прозрачное, прямоугольники сняты с тайлов
                else if (s.name == "wp_window_l") rects.Add(new RectInt(4, 3, 11, 7));              // зимний: левая половина окна
                else if (s.name == "wp_window_r") rects.Add(new RectInt(1, 3, 11, 7));              // зимний: правая половина
                else if (s.name.Contains("open")) rects.Add(new RectInt(2, 4, 12, 6));              // открытое окно
                else { rects.Add(new RectInt(2, 4, 6, 6)); rects.Add(new RectInt(9, 4, 5, 6)); }     // окно с переплётом

                if (!frost) // в заиндевевшее окно ничего не видно
                    foreach (var r in rects)
                    {
                        var m = new GameObject("WindowMask").AddComponent<SpriteMask>();
                        m.transform.SetParent(transform, false);
                        m.sprite = maskSprite;
                        m.transform.position = origin + new Vector3((r.x + r.width * 0.5f) / 16f, (r.y + r.height * 0.5f) / 16f, 0f);
                        m.transform.localScale = new Vector3(r.width / 16f, r.height / 16f, 1f);
                        glassBottom = Mathf.Min(glassBottom, origin.y + r.y / 16f);
                        glassTop = Mathf.Max(glassTop, origin.y + (r.y + r.height) / 16f);
                        found++;
                    }

                // Свет из окна на полу (под окном, скошен — солнце светит под углом)
                var light = NewSprite("WindowLight", RunArt.Sprite("window_light"), new Vector2(origin.x + 0.8f, origin.y - 1.55f), -95);
                var lc = biome.light;
                float a = frost ? 0.07f : 0.14f;
                light.color = new Color(lc.r, lc.g, lc.b, a);
                lights.Add(new WindowLight { sr = light, x0 = origin.x + 0.15f, x1 = origin.x + 0.85f, alpha = a });
            }
        if (found == 0) return;

        float mid = wagonWidth * 0.5f;
        float h = glassTop - glassBottom;
        // Небо
        var sky = NewSprite("Sky", White(), new Vector2(mid, glassBottom + h * 0.5f), -49);
        sky.transform.localScale = new Vector3(wagonWidth + 2f, h + 0.2f, 1f);
        sky.color = biome.sky;
        sky.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;

        // Слои: дальние холмы медленно, лес быстрее, земля и столбы — быстрее всего
        float baseY = glassBottom + 1f / 16f;
        // Цветной пейзаж из набора (320×48): дальний слой 25 px/с, ближний 50 px/с. В окно видна полоса
        // вокруг строки y≈22 сверху (так задумано в наборе), поэтому слой центрируется по стеклу.
        var far = biome.view != null ? RunArt.Sprite($"view_{biome.view}_far") : null;
        var near = biome.view != null ? RunArt.Sprite($"view_{biome.view}_near") : null;
        if (far != null && near != null)
        {
            float bottom = glassBottom + h * 0.5f - far.bounds.size.y * 0.5f + 1f / 16f;
            AddLayer("ViewFar", far, bottom, Color.white, 25f / 16f, -48);
            AddLayer("ViewNear", near, bottom, Color.white, 50f / 16f, -47);
        }
        else
        {
            AddLayer("Hills", RunArt.Sprite("view_hills"), baseY + 2f / 16f, biome.hills, speed * 0.05f, -48);
            AddLayer("Trees", RunArt.Sprite("view_trees"), baseY + 1f / 16f, biome.trees, speed * 0.3f, -47);
        }
        var ground = NewSprite("Ground", White(), new Vector2(mid, glassBottom + 1f / 16f), -46);
        ground.enabled = far == null || near == null; // у пейзажа из набора земля своя
        ground.transform.localScale = new Vector3(wagonWidth + 2f, 3f / 16f, 1f);
        ground.color = biome.ground;
        ground.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;

        var poleSprite = RunArt.Sprite("view_pole");
        if (poleSprite != null)
            for (int i = 0; i < 4; i++)
            {
                var p = NewSprite("Pole", poleSprite, new Vector2(i * 9.5f, glassBottom + poleSprite.bounds.size.y * 0.5f - 1f / 16f), -45);
                p.color = Color.Lerp(biome.trees, Color.black, 0.3f);
                p.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
                poles.Add(p.transform);
            }
    }

    void AddLayer(string name, Sprite sprite, float bottomY, Color color, float layerSpeed, int order)
    {
        if (sprite == null) return;
        float mid = wagonWidth * 0.5f;
        float tile = sprite.bounds.size.x;
        var r = Tiled(name, sprite, new Vector2(mid, bottomY + sprite.bounds.size.y * 0.5f), wagonWidth + tile * 2f, order);
        r.color = color;
        r.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
        layers.Add(new Layer { sr = r, speed = layerSpeed, tile = tile, baseX = mid });
    }

    // ================= Анимация =================
    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return; // пауза
        time += dt;

        // Насыпь уносится назад (поезд едет вправо)
        if (track != null)
        {
            float tile = track.sprite.bounds.size.x;
            track.transform.position = new Vector3(Snap(trackStartX - Mathf.Repeat(time * speed, tile)), track.transform.position.y, 0f);
        }
        foreach (var l in layers)
            l.sr.transform.position = new Vector3(Snap(l.baseX - Mathf.Repeat(time * l.speed, l.tile)), l.sr.transform.position.y, 0f);

        // Столбы проносятся мимо окон и отбрасывают тени на свет на полу
        float poleSpeed = speed * 1.3f;
        foreach (var p in poles)
        {
            var pos = p.position;
            pos.x -= poleSpeed * dt;
            if (pos.x < -2f) pos.x += 38f;
            p.position = pos;
        }
        foreach (var w in lights)
        {
            bool shadow = false;
            foreach (var p in poles)
                if (p.position.x > w.x0 - 0.2f && p.position.x < w.x1 + 0.2f) { shadow = true; break; }
            var c = w.sr.color;
            c.a = Mathf.MoveTowards(c.a, shadow ? w.alpha * 0.25f : w.alpha, dt * 2f);
            w.sr.color = c;
        }

        // Колёса крутятся
        int frame = Mathf.FloorToInt(time * 18f) % 4;
        if (wheelFrames[frame] != null) foreach (var w in wheels) w.sprite = wheelFrames[frame];

        // Стыки рельсов: «тук-тук» передней и задней тележки — вагон подбрасывает на пиксель
        nextJoint -= dt;
        if (nextJoint <= 0f)
        {
            nextJoint = 0.85f;
            bump = 0.07f;
            Sfx.Play("clack", 1f, 1f, 0.05f);
            Invoke(nameof(SecondKnock), 0.14f);
        }
        bump -= dt;
        float offset = bump > 0f ? 1f / 16f : 0f;
        CameraFollow.RideOffset = new Vector2(0f, -offset);
        // Тележки на стыке подпрыгивают относительно вагона
        foreach (var bg in bogies)
        {
            var pos = bg.position;
            pos.y = bogieY + (bump > 0f ? 1f / 16f : 0f);
            bg.position = pos;
        }
    }

    void SecondKnock() { bump = 0.06f; Sfx.Play("clack", 0.8f, 0.92f, 0.05f); }

    static float Snap(float v) => Mathf.Round(v * 16f) / 16f;

    void OnDestroy() => CameraFollow.RideOffset = Vector2.zero;
}
