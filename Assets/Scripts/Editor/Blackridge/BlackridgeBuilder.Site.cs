using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using MB = CellBlockBuilder.MB;

public static partial class BlackridgeBuilder
{
    const float SiteW = 220f, SiteD = 170f, PerimT = 2.5f, PerimH = 7f;
    const float SearchBeamLen = 110f, SearchBeamR0 = 0.35f, SearchBeamR1 = 7.1f;

    static void BuildSite(Transform parent)
    {
        BuildGround(Child(parent, "GroundAndRoads"));
        BuildPerimeter(Child(parent, "PerimeterWall"));
        foreach (var (cx, cz, name, target, phase) in new[]
        {
            (2.5f, 2.5f, "SW", new Vector3(42, 0, 92), 0.0f),
            (217.5f, 2.5f, "SE", new Vector3(170, 0, 80), 0.3f),
            (2.5f, 167.5f, "NW", new Vector3(30, 0, 132), 0.55f),
            (217.5f, 167.5f, "NE", new Vector3(165, 0, 128), 0.8f),
        })
            BuildTower(Child(parent, "GuardTower_" + name), cx, cz, target, phase);
        BuildSallyPort(Child(parent, "SallyPort"));
        BuildFencesAndYards(Child(parent, "YardsAndFences"));
        BuildWaterTower(Child(parent, "WaterTower"), new Vector3(162, 0, 101));
        BuildFloodlights(Child(parent, "Floodlights"));
        BuildExteriorCover();
    }

    // ------------------------------------------------------------------ ground, roads, paths

    static void BuildGround(Transform parent)
    {
        var k = new Kit(parent, false);
        Slab(k[mGrass], -40, -40, 260, 210, 0f, 0.3f, TunnelHoles());

        // Service roads (wet tarmac) with painted walkway lines.
        var roads = new[]
        {
            new Rect(195, -40, 6, 200),    // east road: outside approach, sally port, up to the workshops
            new Rect(10, 59, 191, 6),      // south road, past the admin entrance
            new Rect(10, 122, 191, 6),     // north road
            new Rect(140, 65, 6, 57),      // centre road
            new Rect(76, 65, 6, 57),       // west road, between yard and dining hall
        };
        foreach (var r in roads)
        {
            k[mTarmac].Box(new Vector3(r.center.x, 0.02f, r.center.y), new Vector3(r.width, 0.04f, r.height));
            bool alongX = r.width > r.height;
            float len = alongX ? r.width : r.height;
            foreach (float off in new[] { 1.2f, -1.2f })
            {
                var c = alongX ? new Vector3(r.center.x, 0.045f, (off > 0 ? r.yMin : r.yMax) + off)
                               : new Vector3((off > 0 ? r.xMin : r.xMax) + off, 0.045f, r.center.y);
                k[mLineYellow].Box(c, alongX ? new Vector3(len, 0.01f, 0.1f) : new Vector3(0.1f, 0.01f, len));
            }
            for (float s = 1.5f; s < len - 1.5f; s += 6f)
            {
                var c = alongX ? new Vector3(r.xMin + s + 1.5f, 0.045f, r.center.y) : new Vector3(r.center.x, 0.045f, r.yMin + s + 1.5f);
                k[mLineWhite].Box(c, alongX ? new Vector3(3f, 0.01f, 0.12f) : new Vector3(0.12f, 0.01f, 3f));
            }
        }
        k[mTarmac].Box(new Vector3(118, 0.02f, 118), new Vector3(6, 0.04f, 8));       // loading bay driveway

        // Paved paths from roads to doors.
        var paths = new[]
        {
            new Rect(100, 55, 20, 4), new Rect(178.5f, 14, 3, 45), new Rect(56, 35, 2.4f, 24), new Rect(84, 55, 2.4f, 4),
            new Rect(170, 30, 8.5f, 2.4f), new Rect(95, 65, 2.4f, 10), new Rect(103, 65, 2.4f, 10), new Rect(58, 65, 4, 2),
            new Rect(72, 90, 4, 4), new Rect(168, 65, 4, 3), new Rect(144, 128, 2.4f, 7), new Rect(104, 128, 2.4f, 7),
            new Rect(71.3f, 128, 2.4f, 7), new Rect(185, 108, 10, 2.4f), new Rect(38.5f, 128, 3, 16),
        };
        foreach (var r in paths) k[mPaving].Box(new Vector3(r.center.x, 0.03f, r.center.y), new Vector3(r.width, 0.06f, r.height));
        k.Flush();
    }

    // ------------------------------------------------------------------ perimeter wall, razor wire, wall stairs

    static void BuildPerimeter(Transform parent)
    {
        var k = new Kit(parent, false);
        var c = k[mConcrete];
        // 7 m wall, 2.5 m thick: the top is the walkway. Vehicle gate and pedestrian gate in the south side.
        Wall(c, null, 0, PerimT / 2, SiteW, PerimT / 2, 0, PerimH, PerimT, Ops(Op.Door(198, 6.2f, 5.2f), Op.Door(180, 1.2f, 2.4f)));
        Wall(c, null, 0, SiteD - PerimT / 2, SiteW, SiteD - PerimT / 2, 0, PerimH, PerimT);
        Wall(c, null, PerimT / 2, PerimT, PerimT / 2, SiteD - PerimT, 0, PerimH, PerimT);
        Wall(c, null, SiteW - PerimT / 2, PerimT, SiteW - PerimT / 2, SiteD - PerimT, 0, PerimH, PerimT);

        // Outer parapet with razor wire coils; steel rail on the inner edge of the walkway.
        float py = PerimH + 0.55f;
        c.Box(new Vector3(SiteW / 2, py, 0.15f), new Vector3(SiteW, 1.1f, 0.3f));
        c.Box(new Vector3(SiteW / 2, py, SiteD - 0.15f), new Vector3(SiteW, 1.1f, 0.3f));
        c.Box(new Vector3(0.15f, py, SiteD / 2), new Vector3(0.3f, 1.1f, SiteD));
        c.Box(new Vector3(SiteW - 0.15f, py, SiteD / 2), new Vector3(0.3f, 1.1f, SiteD));
        var wire = k[mRazor];
        void Coils(Vector3 a, Vector3 b)
        {
            var d = (b - a).normalized;
            var q = Quaternion.LookRotation(d) * Quaternion.Euler(0, 90, 0);
            float len = Vector3.Distance(a, b);
            for (float s = 0.2f; s < len; s += 0.7f) wire.Link(a + d * s, q, 0.34f, 0.012f, 0f, 8, 3);
        }
        float wy = PerimH + 1.45f;
        Coils(new Vector3(0, wy, 0.15f), new Vector3(SiteW, wy, 0.15f));
        Coils(new Vector3(0, wy, SiteD - 0.15f), new Vector3(SiteW, wy, SiteD - 0.15f));
        Coils(new Vector3(0.15f, wy, 0), new Vector3(0.15f, wy, SiteD));
        Coils(new Vector3(SiteW - 0.15f, wy, 0), new Vector3(SiteW - 0.15f, wy, SiteD));
        // Stairs below: (start x, lane z, +1 on the south wall / -1 on the north). The walkway rail opens at each head landing.
        var stairs = new[] { (148f, PerimT + 0.7f, 1f), (60f, SiteD - PerimT - 0.7f, -1f) };
        const float StairLand = 1.2f;
        var rail = k[mSteelGrey];
        RailRun(rail, new Vector3(5, PerimH, PerimT - 0.05f), new Vector3(SiteW - 5, PerimH, PerimT - 0.05f), new Vector2(stairs[0].Item1 + 12f, stairs[0].Item1 + 12f + StairLand));
        RailRun(rail, new Vector3(5, PerimH, SiteD - PerimT + 0.05f), new Vector3(SiteW - 5, PerimH, SiteD - PerimT + 0.05f), new Vector2(stairs[1].Item1 + 12f, stairs[1].Item1 + 12f + StairLand));
        Railing(rail, new Vector3(PerimT - 0.05f, PerimH, 5), new Vector3(PerimT - 0.05f, PerimH, SiteD - 5));
        Railing(rail, new Vector3(SiteW - PerimT + 0.05f, PerimH, 5), new Vector3(SiteW - PerimT + 0.05f, PerimH, SiteD - 5));

        // Two steel stairs up to the walkway: exposed vertical routes along the brightest strip.
        // Each runs up beside the wall face and ends on a head landing that bridges onto the walkway.
        var steps = k[mSteelYellow];
        foreach (var (x0, z, dirZ) in stairs)
        {
            Flight(k, mSteelYellow, new Vector3(x0, 0, z), Vector3.right, 1.2f, 3.5f, 20, 0.27f, false, stringers: true, leftOffset: 0.62f, rightOffset: 0.62f);
            steps.Box(new Vector3(x0 + 5.4f + 0.6f, 3.4f, z), new Vector3(1.2f, 0.2f, 1.2f));
            Flight(k, mSteelYellow, new Vector3(x0 + 6.6f, 3.5f, z), Vector3.right, 1.2f, 3.5f, 20, 0.27f, false, stringers: true, leftOffset: 0.62f, rightOffset: 0.62f);
            float ro = z + dirZ * 0.62f, wallFace = z - dirZ * 0.7f, hx = x0 + 12f;
            Railing(steps, new Vector3(x0, 0, ro), new Vector3(x0 + 5.4f, 3.5f, ro));
            Railing(steps, new Vector3(x0 + 5.4f, 3.5f, ro), new Vector3(x0 + 6.6f, 3.5f, ro));   // half landing
            Railing(steps, new Vector3(x0 + 6.6f, 3.5f, ro), new Vector3(hx, 7f, ro));
            steps.Box(new Vector3(x0 + 6f, 1.7f, z), new Vector3(0.2f, 3.4f, 0.2f));
            steps.Box(new Vector3(hx + StairLand / 2, PerimH - 0.1f, (wallFace + z + dirZ * 0.6f) / 2), new Vector3(StairLand, 0.2f, 1.3f));
            Railing(steps, new Vector3(hx, PerimH, ro), new Vector3(hx + StairLand, PerimH, ro));
            Railing(steps, new Vector3(hx + StairLand, PerimH, wallFace), new Vector3(hx + StairLand, PerimH, ro));
        }

        // Perimeter lights on the walkway edge pointing down the inside face: the sterile strip at the
        // foot of the wall is the brightest ground in the compound.
        var lights = Child(parent, "WallBaseLights");
        void WallLight(Vector3 p, Vector3 inward)
        {
            k[mSteelGrey].Box(p + Vector3.up * 0.1f, new Vector3(0.4f, 0.25f, 0.4f));
            k[mLens].Box(p - Vector3.up * 0.04f, new Vector3(0.3f, 0.02f, 0.3f));
            var l = MakeLight(lights, "WallFlood", LightType.Spot, p, Quaternion.LookRotation((inward * 0.45f + Vector3.down).normalized), 300f, 15f, ExteriorLayer, 4300f);
            l.spotAngle = 125f; l.innerSpotAngle = 70f;
        }
        float ly = PerimH - 0.25f;
        for (float x = 12; x < SiteW - 5; x += 20) { WallLight(new Vector3(x, ly, PerimT + 0.25f), Vector3.forward); WallLight(new Vector3(x, ly, SiteD - PerimT - 0.25f), Vector3.back); }
        for (float z = 22; z < SiteD - 10; z += 20) { WallLight(new Vector3(PerimT + 0.25f, ly, z), Vector3.right); WallLight(new Vector3(SiteW - PerimT - 0.25f, ly, z), Vector3.left); }
        k.Flush();
    }

    // ------------------------------------------------------------------ guard towers and searchlights

    static void BuildTower(Transform parent, float cx, float cz, Vector3 target, float phase)
    {
        var k = new Kit(parent, false);
        var cc = new Vector3(cx, 0, cz);
        k[mConcrete].Box(cc + Vector3.up * 4.5f, new Vector3(4.4f, 9f, 4.4f));
        k[mConcrete].Box(cc + Vector3.up * 9.1f, new Vector3(6f, 0.2f, 6f));
        foreach (var (o, s) in new[] { (Vector3.forward, new Vector3(6, 1, 0.15f)), (Vector3.back, new Vector3(6, 1, 0.15f)), (Vector3.left, new Vector3(0.15f, 1, 6)), (Vector3.right, new Vector3(0.15f, 1, 6)) })
        {
            k[mConcrete].Box(cc + o * 2.93f + Vector3.up * 9.7f, s);
            k[mGlass].Box(cc + o * 2.93f + Vector3.up * 10.85f, new Vector3(s.x > 1 ? 5.8f : 0.04f, 1.3f, s.z > 1 ? 5.8f : 0.04f));
        }
        foreach (var sx in new[] { -2.93f, 2.93f })
            foreach (var sz in new[] { -2.93f, 2.93f })
                k[mSteelGrey].Box(cc + new Vector3(sx, 10.4f, sz), new Vector3(0.14f, 2.4f, 0.14f));
        k[mRoof].Box(cc + Vector3.up * 11.75f, new Vector3(6.8f, 0.3f, 6.8f));
        float sz2 = cz < SiteD / 2 ? 1 : -1;
        k[mDoorGreen].Box(cc + new Vector3(0, 1.1f, sz2 * 2.22f), new Vector3(1f, 2.2f, 0.05f));

        var inward = new Vector3(SiteW / 2 - cx, 0, SiteD / 2 - cz).normalized;
        var pos = cc + inward * 2.6f + Vector3.up * 12.35f;
        var go = new GameObject("Searchlight");
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(target - pos));
        var housing = new MB(); housing.Cyl(new Vector3(0, 0, -0.5f), new Vector3(0, 0, 0.3f), 0.4f, 14);
        var lens = new MB(); lens.Cyl(new Vector3(0, 0, 0.3f), new Vector3(0, 0, 0.33f), 0.34f, 14);
        MeshChild(go.transform, "Housing", mSteelGrey, housing, ExteriorLayer, true);
        MeshChild(go.transform, "Lens", mLens, lens, ExteriorLayer, false);
        var cone = new MB(); cone.Cone(SearchBeamR0, SearchBeamR1, SearchBeamLen, 24);
        var beam = MeshChild(go.transform, "Beam", mSearchBeam, cone, ExteriorLayer, false);
        beam.transform.localRotation = Quaternion.Euler(-90, 0, 0);
        beam.layer = 1;
        var l = go.AddComponent<Light>();
        l.type = LightType.Spot;
        l.useColorTemperature = true; l.colorTemperature = 6200f;
        l.intensity = 26000f; l.range = 160f; l.spotAngle = 7f; l.innerSpotAngle = 4f;
        l.GetUniversalAdditionalLightData().renderingLayers = ExteriorLayer;
        lightCount++;
        Shadowed(l, LightShadows.Hard, LightShadowResolution.Medium);
        var sweep = go.AddComponent<SearchlightSweep>();
        sweep.sweepDegrees = 70f; sweep.period = 22f + phase * 8f; sweep.phase = phase;
        k.Flush();
    }

    static GameObject MeshChild(Transform parent, string name, Material mat, MB mb, uint layer, bool shadows)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var mesh = mb.ToMesh(parent.name + "_" + name);
        meshes.Add(mesh);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.renderingLayerMask = layer;
        mr.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        if (!shadows) mr.receiveShadows = false;
        return go;
    }

    // ------------------------------------------------------------------ sally port

    static void BuildSallyPort(Transform parent)
    {
        var k = new Kit(parent, false);
        var c = k[mConcrete];
        c.Box(new Vector3(188.3f, 3f, 12.25f), new Vector3(0.6f, 6f, 19.5f));
        c.Box(new Vector3(207.7f, 3f, 12.25f), new Vector3(0.6f, 6f, 19.5f));
        c.Box(new Vector3(191.8f, 3f, 22f), new Vector3(6.4f, 6f, 0.6f));
        c.Box(new Vector3(204.2f, 3f, 22f), new Vector3(6.4f, 6f, 0.6f));
        // Outer gate (closed, in the perimeter wall) and inner gate (open, swung back against the walls).
        GateLeaf(k, new Vector3(196.5f, 0, 1.25f), 3f, 5.1f, 0f);
        GateLeaf(k, new Vector3(199.5f, 0, 1.25f), 3f, 5.1f, 0f);
        GateLeaf(k, new Vector3(195.1f, 0, 20.5f), 3f, 5f, 90f);
        GateLeaf(k, new Vector3(200.9f, 0, 20.5f), 3f, 5f, 90f);
        c.Box(new Vector3(194.8f, 3f, 22f), new Vector3(0.5f, 6f, 0.5f));
        c.Box(new Vector3(201.2f, 3f, 22f), new Vector3(0.5f, 6f, 0.5f));
        k.Flush();
        DarkPocket("SallyPortCorner", new Vector3(189.8f, 1.2f, 20.3f), new Vector3(2.4f, 2.4f, 2.4f), 0.25f);
    }

    /// <summary>Steel bar gate leaf, centred at bottomCentre, rotated yaw degrees.</summary>
    static void GateLeaf(Kit k, Vector3 bottomCentre, float w, float h, float yaw)
    {
        var mb = k[mSteelGrey];
        var q = Quaternion.Euler(0, yaw, 0);
        Vector3 P(float x, float y) => bottomCentre + q * new Vector3(x, y, 0);
        mb.Box(P(0, 0.1f), new Vector3(w, 0.14f, 0.1f), q);
        mb.Box(P(0, h - 0.07f), new Vector3(w, 0.14f, 0.1f), q);
        mb.Box(P(0, h * 0.5f), new Vector3(w, 0.1f, 0.08f), q);
        mb.Box(P(-w / 2 + 0.06f, h / 2), new Vector3(0.12f, h, 0.1f), q);
        mb.Box(P(w / 2 - 0.06f, h / 2), new Vector3(0.12f, h, 0.1f), q);
        for (float x = -w / 2 + 0.2f; x < w / 2 - 0.1f; x += 0.16f) mb.Cyl(P(x, 0.15f), P(x, h - 0.1f), 0.022f, 6, false);
    }

    // ------------------------------------------------------------------ yards and fences

    static void BuildFencesAndYards(Transform parent)
    {
        var k = new Kit(parent, false);
        // Exercise yard: worn grass and dirt, running track round the edge, 3 m chain-link fence.
        k[mYard].Box(new Vector3(42, 0.015f, 92), new Vector3(60, 0.03f, 50));
        k[mTrack].Box(new Vector3(42, 0.035f, 68.6f), new Vector3(60, 0.012f, 3.2f));
        k[mTrack].Box(new Vector3(42, 0.035f, 115.4f), new Vector3(60, 0.012f, 3.2f));
        k[mTrack].Box(new Vector3(13.6f, 0.035f, 92), new Vector3(3.2f, 0.012f, 43.6f));
        k[mTrack].Box(new Vector3(70.4f, 0.035f, 92), new Vector3(3.2f, 0.012f, 43.6f));
        Fence(k, new Vector3(12, 0, 67), new Vector3(72, 0, 67), 3f, true, new Vector2(58, 62));
        Fence(k, new Vector3(12, 0, 117), new Vector3(72, 0, 117), 3f, true);
        Fence(k, new Vector3(12, 0, 67), new Vector3(12, 0, 117), 3f, true);
        Fence(k, new Vector3(72, 0, 67), new Vector3(72, 0, 117), 3f, true, new Vector2(90, 94));

        // Tarmac yard with a basketball court.
        k[mTarmac].Box(new Vector3(170, 0.025f, 80.5f), new Vector3(40, 0.05f, 25));
        var line = k[mLineWhite];
        void Line(float x0, float z0, float x1, float z1) => line.Box(new Vector3((x0 + x1) / 2, 0.055f, (z0 + z1) / 2), new Vector3(Mathf.Max(x1 - x0, 0.08f), 0.01f, Mathf.Max(z1 - z0, 0.08f)));
        Line(156, 73, 184, 73); Line(156, 88, 184, 88); Line(156, 73, 156, 88); Line(184, 73, 184, 88); Line(170, 73, 170, 88);
        Line(156, 78, 161.8f, 78); Line(156, 83, 161.8f, 83); Line(161.8f, 78, 161.8f, 83);
        Line(178.2f, 78, 184, 78); Line(178.2f, 83, 184, 83); Line(178.2f, 78, 178.2f, 83);
        Fence(k, new Vector3(150, 0, 68), new Vector3(190, 0, 68), 3f, true, new Vector2(168, 172));
        Fence(k, new Vector3(150, 0, 93), new Vector3(190, 0, 93), 3f, true, new Vector2(168, 172));
        Fence(k, new Vector3(150, 0, 68), new Vector3(150, 0, 93), 3f, true, new Vector2(78, 82));
        Fence(k, new Vector3(190, 0, 68), new Vector3(190, 0, 93), 3f, true);

        // Sterile strip: low fence 5 m inside the wall all round (gap for the gatehouse and sally port).
        Fence(k, new Vector3(7.5f, 0, 7.5f), new Vector3(212.5f, 0, 7.5f), 1.2f, false, new Vector2(174, 209.5f));
        Fence(k, new Vector3(7.5f, 0, 162.5f), new Vector3(212.5f, 0, 162.5f), 1.2f, false, new Vector2(10, 40));
        Fence(k, new Vector3(7.5f, 0, 7.5f), new Vector3(7.5f, 0, 162.5f), 1.2f, false);
        Fence(k, new Vector3(212.5f, 0, 7.5f), new Vector3(212.5f, 0, 162.5f), 1.2f, false);

        // Segregation compound: its own 4 m fence.
        Fence(k, new Vector3(7.5f, 0, 144), new Vector3(44, 0, 144), 4f, true, new Vector2(38, 41.5f));
        Fence(k, new Vector3(44, 0, 144), new Vector3(44, 0, 162.5f), 4f, true);
        Fence(k, new Vector3(7.5f, 0, 144), new Vector3(7.5f, 0, 162.5f), 4f, true);

        // Low post-and-rail fences separating lawns from roads.
        Fence(k, new Vector3(10, 0, 58.6f), new Vector3(55, 0, 58.6f), 1.1f, false);
        Fence(k, new Vector3(10, 0, 128.4f), new Vector3(37, 0, 128.4f), 1.1f, false);
        Fence(k, new Vector3(150, 0, 96), new Vector3(190, 0, 96), 1.1f, false, new Vector2(158, 166));
        k.Flush();
    }

    static void BuildWaterTower(Transform parent, Vector3 c)
    {
        var k = new Kit(parent, false);
        var s = k[mSteelGrey];
        var legs = new Vector3[4];
        int i = 0;
        foreach (var sx in new[] { -1f, 1f })
            foreach (var sz in new[] { -1f, 1f })
            {
                legs[i] = new Vector3(sx, 0, sz);
                s.Cyl(c + new Vector3(sx * 3.2f, 0, sz * 3.2f), c + new Vector3(sx * 2.4f, 15f, sz * 2.4f), 0.22f, 8);
                i++;
            }
        foreach (float y in new[] { 5f, 10f })
        {
            float r0 = Mathf.Lerp(3.2f, 2.4f, y / 15f), r1 = Mathf.Lerp(3.2f, 2.4f, (y + 5) / 15f);
            for (int a = 0; a < 4; a++)
            {
                var p = legs[a]; var q = legs[(a == 0) ? 1 : (a == 1) ? 3 : (a == 3) ? 2 : 0];
                s.Strut(c + new Vector3(p.x * r0, y - 5 + 0.5f, p.z * r0), c + new Vector3(q.x * r1, y, q.z * r1), 0.08f);
                s.Strut(c + new Vector3(p.x * r0, y, p.z * r0), c + new Vector3(q.x * r0, y, q.z * r0), 0.1f);
            }
        }
        s.Cyl(c + Vector3.up * 15f, c + Vector3.up * 19.2f, 3.7f, 24);
        s.Cyl(c + Vector3.up * 19.2f, c + Vector3.up * 20f, 2.2f, 24);
        s.Box(c + Vector3.up * 15f, new Vector3(9f, 0.12f, 9f));
        Railing(s, c + new Vector3(-4.5f, 15f, -4.5f), c + new Vector3(4.5f, 15f, -4.5f));
        Railing(s, c + new Vector3(-4.5f, 15f, 4.5f), c + new Vector3(4.5f, 15f, 4.5f));
        Ladder(s, c + new Vector3(0, 0, -3.1f), Vector3.back, 14.5f);
        k.Flush();
        DarkPocket("UnderWaterTower", c + Vector3.up * 1.2f, new Vector3(5f, 2.4f, 5f), 0.3f);
    }

    // ------------------------------------------------------------------ floodlight poles

    static void BuildFloodlights(Transform parent)
    {
        var k = new Kit(parent, false);
        var poles = new (Vector2 p, Vector2 aim)[]
        {
            (new Vector2(14, 69), new Vector2(38, 92)), (new Vector2(70, 69), new Vector2(46, 92)),
            (new Vector2(14, 115), new Vector2(38, 94)), (new Vector2(70, 115), new Vector2(46, 94)),
            (new Vector2(84, 57), new Vector2(98, 68)), (new Vector2(147.5f, 57), new Vector2(128, 66)),
            (new Vector2(148, 95), new Vector2(170, 82)), (new Vector2(192, 96), new Vector2(172, 82)),
            (new Vector2(86, 120), new Vector2(104, 108)), (new Vector2(133, 130), new Vector2(112, 126)),
            (new Vector2(190, 130), new Vector2(168, 126)), (new Vector2(47, 130), new Vector2(30, 138)),
        };
        int n = 0;
        foreach (var (p, aim) in poles)
        {
            var b = new Vector3(p.x, 0, p.y);
            k[mConcrete].Box(b + Vector3.up * 0.3f, new Vector3(0.8f, 0.6f, 0.8f));
            k[mSteelGrey].Cyl(b, b + Vector3.up * 15f, 0.18f, 10);
            var target = new Vector3(aim.x, 0, aim.y);
            var lp = b + Vector3.up * 14.6f + (target - b).normalized * 0.5f;
            var rot = Quaternion.LookRotation(target - lp);
            k[mSteelGrey].Box(lp + rot * new Vector3(0, 0, -0.15f), new Vector3(0.9f, 0.6f, 0.35f), rot);
            k[mLens].Box(lp + rot * new Vector3(0, 0, 0.04f), new Vector3(0.75f, 0.45f, 0.02f), rot);
            var l = MakeLight(parent, $"Floodlight_{n++:00}", LightType.Spot, lp, rot, 1700f, 80f, ExteriorLayer, 4400f);
            l.spotAngle = 82f; l.innerSpotAngle = 45f;
            Shadowed(l, LightShadows.Hard, LightShadowResolution.Low);
        }
        k.Flush();
    }

    // ------------------------------------------------------------------ exterior cover and dark pockets

    static MB Bench(float len)
    {
        var mb = new MB();
        mb.Box(new Vector3(0, 0.45f, 0), new Vector3(len, 0.1f, 0.45f));
        mb.Box(new Vector3(-len / 2 + 0.3f, 0.2f, 0), new Vector3(0.3f, 0.4f, 0.4f));
        mb.Box(new Vector3(len / 2 - 0.3f, 0.2f, 0), new Vector3(0.3f, 0.4f, 0.4f));
        return mb;
    }

    static void Vehicle(string zone, string kind, Vector3 pos, float yaw, float len, float wid, float h, bool box = false)
    {
        var body = new MB(); var wheels = new MB(); var glass = new MB();
        float cab = box ? 2.2f : len * 0.35f;
        if (box)
        {
            body.Box(new Vector3(0, 0.55f + (h - 0.55f) / 2, -cab / 2), new Vector3(wid, h - 0.55f, len - cab));
            body.Box(new Vector3(0, 0.5f + 1.1f, len / 2 - cab / 2), new Vector3(wid, 2.2f, cab));
            glass.Box(new Vector3(0, 2.2f, len / 2 + 0.01f), new Vector3(wid - 0.3f, 0.7f, 0.02f));
        }
        else
        {
            body.Box(new Vector3(0, 0.45f + (h - 0.45f) / 2, 0), new Vector3(wid, h - 0.45f, len));
            glass.Box(new Vector3(0, h - 0.55f, len / 2 + 0.01f), new Vector3(wid - 0.25f, 0.6f, 0.02f));
        }
        foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -0.32f, 0.32f })
                wheels.Cyl(new Vector3(sx * wid / 2 - sx * 0.12f, 0.38f, sz * len), new Vector3(sx * wid / 2 + sx * 0.05f, 0.38f, sz * len), 0.38f, 12);
        CoverParts(zone, kind, pos, yaw, false, new Vector3(wid, h, len), (mVanWhite, body), (mRubber, wheels), (mBlack, glass));
    }

    static MB Crate(float s)
    {
        var mb = new MB();
        mb.Box(Vector3.up * s / 2, Vector3.one * s);
        return mb;
    }

    static void BuildExteriorCover()
    {
        // Exercise yard: benches, pull-up frames, a shelter, bins and concrete blocks.
        foreach (var (p, yaw) in new[] { (new Vector3(22, 0, 74), 0f), (new Vector3(62, 0, 74), 0f), (new Vector3(22, 0, 110), 0f), (new Vector3(62, 0, 110), 0f) })
            CoverParts("ExerciseYard", "ConcreteBench", p, yaw, false, new Vector3(2.4f, 0.55f, 0.5f), (mConcrete, Bench(2.4f)));
        foreach (var p in new[] { new Vector3(30, 0, 92), new Vector3(54, 0, 92) })
        {
            var frame = new MB();
            frame.Box(new Vector3(-1.2f, 1.2f, 0), new Vector3(0.12f, 2.4f, 0.12f));
            frame.Box(new Vector3(1.2f, 1.2f, 0), new Vector3(0.12f, 2.4f, 0.12f));
            frame.Box(new Vector3(0, 2.35f, 0), new Vector3(2.5f, 0.08f, 0.08f));
            frame.Box(new Vector3(0, 0.6f, 0), new Vector3(2.5f, 0.12f, 0.6f));
            CoverParts("ExerciseYard", "PullUpFrame", p, 0, false, new Vector3(2.5f, 1.2f, 0.6f), (mSteelYellow, frame));
        }
        var shelter = new MB();
        shelter.Box(new Vector3(0, 1.3f, -0.9f), new Vector3(6f, 2.6f, 0.15f));
        shelter.Box(new Vector3(-2.95f, 1.3f, 0), new Vector3(0.12f, 2.6f, 1.9f));
        shelter.Box(new Vector3(2.95f, 1.3f, 0), new Vector3(0.12f, 2.6f, 1.9f));
        shelter.Box(new Vector3(0, 2.65f, 0), new Vector3(6.3f, 0.12f, 2.2f));
        var shelterBench = Bench(5.5f);
        CoverParts("ExerciseYard", "Shelter", new Vector3(42, 0, 113.8f), 0, false, new Vector3(6f, 2.7f, 2f), (mSteelGrey, shelter), (mConcrete, shelterBench));
        DarkPocket("YardShelter", new Vector3(42, 1.1f, 113.4f), new Vector3(5.6f, 2.2f, 1.2f), 0.3f);
        foreach (var p in new[] { new Vector3(16, 0, 100), new Vector3(68, 0, 84), new Vector3(42, 0, 70) })
            CoverBox("ExerciseYard", "ConcreteBlock", mConcrete, p, new Vector3(2f, 0.9f, 1f), 0, false);
        foreach (var p in new[] { new Vector3(13.5f, 0, 80), new Vector3(70.5f, 0, 104) })
            CoverBox("ExerciseYard", "Bin", mBinGreen, p, new Vector3(0.7f, 1.1f, 0.8f), 0, false);

        // Tarmac yard: hoops, benches, planters.
        foreach (var (x, dir) in new[] { (155.2f, 1f), (184.8f, -1f) })
        {
            var hoop = new MB();
            hoop.Cyl(new Vector3(0, 0, 0), new Vector3(0, 3.6f, 0), 0.08f, 8);
            hoop.Box(new Vector3(dir * 0.6f, 3.4f, 0), new Vector3(0.05f, 1.05f, 1.8f));
            hoop.Box(new Vector3(dir * 0.9f, 3.05f, 0), new Vector3(0.45f, 0.03f, 0.45f));
            CoverParts("TarmacYard", "BasketballHoop", new Vector3(x - dir * 1f, 0, 80.5f), 0, false, new Vector3(0.3f, 3.6f, 0.3f), (mSteelGrey, hoop));
        }
        foreach (var p in new[] { new Vector3(160, 0, 70.5f), new Vector3(180, 0, 70.5f), new Vector3(170, 0, 91) })
            CoverParts("TarmacYard", "ConcreteBench", p, 0, false, new Vector3(2.4f, 0.55f, 0.5f), (mConcrete, Bench(2.4f)));
        foreach (var p in new[] { new Vector3(152.5f, 0, 90), new Vector3(187.5f, 0, 71) })
            CoverBox("TarmacYard", "Planter", mConcrete, p, new Vector3(1.6f, 0.8f, 1.6f), 0, false);

        // Vehicles.
        Vehicle("Roads", "Van_AdminFront", new Vector3(106, 0, 61.5f), 90, 5.2f, 2.0f, 2.4f);
        Vehicle("Roads", "Van_SallyPort", new Vector3(198, 0, 12), 0, 5.2f, 2.0f, 2.4f);
        Vehicle("Roads", "Van_Workshops", new Vector3(191.5f, 0, 150), 0, 5.2f, 2.0f, 2.4f);
        Vehicle("Roads", "Car_Gatehouse", new Vector3(186.5f, 0, 50), 0, 4.4f, 1.8f, 1.5f);
        Vehicle("LoadingBay", "Truck", new Vector3(122, 0, 108.5f), 180, 8.5f, 2.5f, 3.6f, box: true);
        DarkPocket("BehindTruck", new Vector3(118.4f, 1.2f, 108.5f), new Vector3(1.6f, 2.4f, 6f), 0.25f);

        // Around buildings: bins, crates, pallets, cable drums, a generator, utility cabinets.
        foreach (var (zone, p, s, m) in new[]
        {
            ("CellHouseNorth", new Vector3(70, 0, 37), new Vector3(2.4f, 1.6f, 1.2f), mSteelGrey),     // generator
            ("CellHouseNorth", new Vector3(88, 0, 38), new Vector3(0.7f, 1.1f, 0.8f), mBinGreen),
            ("CellHouseNorth", new Vector3(89, 0, 38), new Vector3(0.7f, 1.1f, 0.8f), mBinGreen),
            ("CellHouseNorth", new Vector3(135, 0, 37), new Vector3(1.2f, 1.8f, 0.5f), mSteelGrey),    // utility cabinet
            ("CellHouseNorth", new Vector3(150, 0, 38), new Vector3(1.2f, 1.2f, 1.2f), mCrate),
            ("CellHouseNorth", new Vector3(151.4f, 0, 38), new Vector3(1f, 1f, 1f), mCrate),
            ("Workshops", new Vector3(188, 0, 138), new Vector3(1.2f, 0.9f, 1.0f), mCrate),
            ("Workshops", new Vector3(188, 0, 139.3f), new Vector3(1.2f, 1.4f, 1.0f), mCrate),
            ("Workshops", new Vector3(132, 0, 140), new Vector3(1.2f, 1.2f, 1.2f), mCrate),
            ("Workshops", new Vector3(140, 0, 157.5f), new Vector3(2.4f, 1.0f, 1.2f), mCrate),
            ("Laundry", new Vector3(93, 0, 140), new Vector3(0.7f, 1.1f, 0.8f), mBinGrey),
            ("Laundry", new Vector3(93, 0, 141), new Vector3(0.7f, 1.1f, 0.8f), mBinGrey),
            ("Chapel", new Vector3(163, 0, 113), new Vector3(1.6f, 0.8f, 1.6f), mConcrete),
            ("Infirmary", new Vector3(77, 0, 142), new Vector3(1.2f, 1.8f, 0.5f), mSteelGrey),
            ("NorthRoad", new Vector3(60, 0, 130), new Vector3(2f, 0.9f, 1f), mConcrete),
            ("NorthRoad", new Vector3(132, 0, 120), new Vector3(2f, 0.9f, 1f), mConcrete),
            ("SouthRoad", new Vector3(140, 0, 57), new Vector3(2f, 0.9f, 1f), mConcrete),
            ("Gate", new Vector3(186, 0, 26), new Vector3(2f, 0.9f, 1f), mConcrete),
            ("Gate", new Vector3(186, 0, 29), new Vector3(2f, 0.9f, 1f), mConcrete),
        })
            CoverBox(zone, m == mCrate ? "Crate" : m == mConcrete ? "ConcreteBlock" : m == mSteelGrey ? "Cabinet" : "Bin", m, p, s, 0, false);
        foreach (var p in new[] { new Vector3(112, 0, 132), new Vector3(114, 0, 132) })
            LaundryCart("Laundry", p, 0, false);

        // Storage sheds in the north strip: cover plus a low roof to climb onto.
        foreach (var (p, name) in new[] { (new Vector3(87, 0, 156), "Shed_North"), (new Vector3(195, 0, 104), "Shed_East") })
        {
            var shed = new MB();
            shed.Box(new Vector3(0, 1.4f, 0), new Vector3(5f, 2.8f, 3.5f));
            var roof = new MB();
            roof.Box(new Vector3(0, 2.9f, 0), new Vector3(5.4f, 0.2f, 3.9f));
            CoverParts("Sheds", name, p, 0, false, new Vector3(5f, 2.8f, 3.5f), (mBrick, shed), (mRoof, roof));
        }
        DarkPocket("ShedNorth", new Vector3(87, 1.2f, 159), new Vector3(5f, 2.4f, 2f), 0.2f);

        // Exterior dark pockets: the shaded sides of buildings, away from floods and searchlight paths.
        DarkPocket("AnnexSouth", new Vector3(90, 1.2f, 44.5f), new Vector3(16f, 2.4f, 3f), 0.2f);
        DarkPocket("CellHouseNorth_Generator", new Vector3(70, 1.2f, 39.2f), new Vector3(3f, 2.4f, 2.4f), 0.25f);
        DarkPocket("ChapelNorth", new Vector3(175, 1.2f, 116.5f), new Vector3(18f, 2.4f, 2.4f), 0.2f);
        DarkPocket("WorkshopChimney", new Vector3(188.5f, 1.2f, 148.5f), new Vector3(3f, 2.4f, 3f), 0.2f);
        DarkPocket("LaundryVents", new Vector3(110, 1.2f, 151.5f), new Vector3(28f, 2.4f, 2.5f), 0.2f);
        DarkPocket("InfirmaryRear", new Vector3(62.5f, 1.2f, 152), new Vector3(23f, 2.4f, 3f), 0.2f);
    }

    static void LaundryCart(string zone, Vector3 pos, float yaw, bool interior)
    {
        var cart = new MB();
        cart.Box(new Vector3(0, 0.25f, 0), new Vector3(1.0f, 0.06f, 0.7f));
        cart.Box(new Vector3(0, 0.6f, -0.33f), new Vector3(1.0f, 0.7f, 0.04f));
        cart.Box(new Vector3(0, 0.6f, 0.33f), new Vector3(1.0f, 0.7f, 0.04f));
        cart.Box(new Vector3(-0.48f, 0.6f, 0), new Vector3(0.04f, 0.7f, 0.7f));
        cart.Box(new Vector3(0.48f, 0.6f, 0), new Vector3(0.04f, 0.7f, 0.7f));
        var wheels = new MB();
        foreach (float sx in new[] { -0.4f, 0.4f })
            foreach (float sz in new[] { -0.28f, 0.28f })
                wheels.Box(new Vector3(sx, 0.1f, sz), new Vector3(0.06f, 0.2f, 0.12f));
        CoverParts(zone, "LaundryCart", pos, yaw, interior, new Vector3(1f, 0.95f, 0.7f), (mFabric, cart), (mRubber, wheels));
    }
}
