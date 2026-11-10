using UnityEngine;
using MB = CellBlockBuilder.MB;

public static partial class BlackridgeBuilder
{
    // Network beneath the compound, floor at y = -6. A north-south spine at x = 122 runs from under the
    // cell house to the laundry; a west branch reaches the records annex and an east stub the kitchen.
    // Each end rises to its building by a straight stair (33 risers, 9.9 m run) through a floor hole.
    const float TunX = 122f, TunFloor = -6f, TunHalfW = 1.5f, TunSpring = 2f, TunJunctionZ = 48.6f, KitchenBranchZ = 79f;
    const float StairRise = 6f, StairRunT = 9.9f;
    const int StairRisers = 33;

    // Cell house: long enough to reach the sloped shaft ceiling (z 17.9), or the slab cuts headroom to 1.8 m.
    static readonly Rect TunnelHoleCellHouse = new Rect(120.8f, 13.1f, 2.4f, 4.8f);
    static readonly Rect TunnelHoleAnnex = new Rect(88.1f, 47.4f, 4.2f, 2.4f);
    static readonly Rect TunnelHoleKitchen = new Rect(124.8f, 87.2f, 2.4f, 4.2f);   // the flight starts 1 m in (see BuildTunnels)
    static readonly Rect TunnelHoleLaundry = new Rect(120.8f, 136.7f, 2.4f, 4.2f);

    /// <summary>Holes in the site ground slab: the full stair footprints, but only inside building footprints.</summary>
    static Rect[] TunnelHoles() => new[]
    {
        new Rect(120.8f, 13.1f, 2.4f, 9.9f), new Rect(88.1f, 47.4f, 9.9f, 2.4f),
        new Rect(124.8f, 80.5f, 2.4f, 10.9f), new Rect(120.8f, 135.3f, 2.4f, 5.6f),
    };

    static void BuildTunnels(Transform parent)
    {
        var k = new Kit(Child(parent, "Structure"), true);
        var lights = Child(parent, "Lights");
        var signs = Child(parent, "Signs");

        // Spine: open ends lead into the cell house stair (south) and the laundry stair (north).
        TunnelRun(k, new Vector3(TunX, 0, 23f), new Vector3(TunX, 0, 131f), true, true,
            (TunJunctionZ, -1), (KitchenBranchZ, 1));
        // West branch to the records annex stair; east stub to the kitchen stair.
        TunnelRun(k, new Vector3(98f, 0, TunJunctionZ), new Vector3(TunX - TunHalfW - 0.4f, 0, TunJunctionZ), true, true);
        TunnelRun(k, new Vector3(TunX + TunHalfW + 0.4f, 0, KitchenBranchZ), new Vector3(127.6f, 0, KitchenBranchZ), true, false, (126f, 1));

        StairShaft(k, new Vector3(TunX, TunFloor, 23f), Vector3.back, 0f, 1.2f);      // up into the cell house; left sideways at the head
        StairShaft(k, new Vector3(98f, TunFloor, TunJunctionZ), Vector3.left);         // up into the records annex
        // Up into the kitchen. This one leaves through the side of the branch tunnel, so a flat 1 m approach takes
        // the flight clear of the arch (starting under the arch's springing left 1.9 m of headroom on the first steps).
        StairShaft(k, new Vector3(126f, TunFloor, KitchenBranchZ + TunHalfW), Vector3.forward, 1.0f);
        StairShaft(k, new Vector3(TunX, TunFloor, 131f), Vector3.forward);             // up into the laundry

        // Caged bulbs every 15 m: dim pools with long dark stretches between.
        float y = TunFloor + 2.9f;
        for (float z = 30; z <= 120; z += 15) CagedBulb(k, lights, new Vector3(TunX + 0.9f, y, z), 6.5f, 2.0f);
        CagedBulb(k, lights, new Vector3(110f, y, TunJunctionZ + 0.9f), 6.5f, 2.0f);
        foreach (var p in new[] { new Vector3(TunX - 0.9f, y, 24f), new Vector3(99f, y, TunJunctionZ - 0.9f), new Vector3(126f, y, KitchenBranchZ - 0.9f), new Vector3(TunX - 0.9f, y, 130f) })
            CagedBulb(k, lights, p, 5f, 1.1f);

        Sign(k, signs, "CELL HOUSE", new Vector3(TunX - 1.48f, TunFloor + 2.2f, 26f), Vector3.right, 0.12f, mSignYellow, Ink);
        Sign(k, signs, "RECORDS", new Vector3(TunX - 1.48f, TunFloor + 2.2f, TunJunctionZ - 2.6f), Vector3.right, 0.12f, mSignYellow, Ink);
        Sign(k, signs, "KITCHEN", new Vector3(TunX + 1.48f, TunFloor + 2.2f, KitchenBranchZ - 2.6f), Vector3.left, 0.12f, mSignYellow, Ink);
        Sign(k, signs, "LAUNDRY", new Vector3(TunX + 1.48f, TunFloor + 2.2f, 127f), Vector3.left, 0.12f, mSignYellow, Ink);
        k.Flush();

        foreach (var (a, b) in new[] { (23f, 60f), (60f, 95f), (95f, 131f) })
            Probe($"Tunnel_{a:0}", new Vector3(TunX, TunFloor + 1.6f, (a + b) / 2), new Vector3(TunX, TunFloor + 1.75f, (a + b) / 2), new Vector3(3.4f, 3.6f, b - a));
        Probe("Tunnel_Records", new Vector3(109, TunFloor + 1.6f, TunJunctionZ), new Vector3(109.6f, TunFloor + 1.75f, TunJunctionZ), new Vector3(23f, 3.6f, 3.4f));

        // Dark stretches halfway between bulbs: the safe routes.
        foreach (float z in new[] { 37.5f, 67.5f, 82.5f, 97.5f, 112.5f })
            DarkPocket($"Tunnel_Spine_z{z:0}", new Vector3(TunX, TunFloor + 1.1f, z), new Vector3(2.6f, 2.2f, 6f), 0.08f);
        DarkPocket("Tunnel_RecordsBranch", new Vector3(103.5f, TunFloor + 1.1f, TunJunctionZ), new Vector3(6f, 2.2f, 2.6f), 0.08f);
    }

    /// <summary>
    /// A straight tunnel from a to b (x or z axis). Built in a local frame (axis along local z, centred on x = 0)
    /// and transformed into place. Openings are (position along the axis, side -1 = left/west/south, +1 = right).
    /// </summary>
    static void TunnelRun(Kit k, Vector3 a, Vector3 b, bool openStart, bool openEnd, params (float s, int side)[] openings)
    {
        bool alongX = Mathf.Abs(b.x - a.x) > Mathf.Abs(b.z - a.z);
        float s0 = alongX ? Mathf.Min(a.x, b.x) : Mathf.Min(a.z, b.z), s1 = alongX ? Mathf.Max(a.x, b.x) : Mathf.Max(a.z, b.z);
        // Local frame: z = position along the axis, x = across. For x-runs, local +z -> world +x, local +x -> world -z.
        var xf = alongX ? Matrix4x4.TRS(new Vector3(0, 0, a.z), Quaternion.Euler(0, 90, 0), Vector3.one)
                        : Matrix4x4.TRS(new Vector3(a.x, 0, 0), Quaternion.identity, Vector3.one);
        var parts = new[] { k[mBrick], k[mConcrete], k[mFloor], k[mSteelGrey], k[mPipe], k[mBlack] };
        foreach (var p in parts) p.Xf = xf;

        float F = TunFloor, len = s1 - s0, mid = (s0 + s1) / 2;
        k[mFloor].Box(new Vector3(-0.85f, F - 0.15f, mid), new Vector3(1.3f, 0.3f, len));
        k[mFloor].Box(new Vector3(0.85f, F - 0.15f, mid), new Vector3(1.3f, 0.3f, len));
        k[mBlack].Box(new Vector3(0, F - 0.35f, mid), new Vector3(0.4f, 0.1f, len));
        var g = k[mSteelGrey];
        g.Box(new Vector3(-0.215f, F - 0.015f, mid), new Vector3(0.03f, 0.03f, len));
        g.Box(new Vector3(0.215f, F - 0.015f, mid), new Vector3(0.03f, 0.03f, len));
        for (float s = s0 + 0.1f; s < s1; s += 0.2f) g.Box(new Vector3(0, F - 0.012f, s), new Vector3(0.4f, 0.024f, 0.04f));

        // Walls: left is local -x. Map world "side" to local: for z-runs world west (-x) is local -x;
        // for x-runs world south (-z) is local +x (because local +x -> world -z).
        var left = Ops(); var right = Ops();
        foreach (var (s, side) in openings)
        {
            int local = alongX ? -side : side;
            (local < 0 ? left : right).Add(Op.Door(s, 2 * TunHalfW, TunSpring));
        }
        Wall(k[mBrick], null, -TunHalfW - 0.2f, s0, -TunHalfW - 0.2f, s1, F, TunSpring, 0.4f, left);
        Wall(k[mBrick], null, TunHalfW + 0.2f, s0, TunHalfW + 0.2f, s1, F, TunSpring, 0.4f, right);
        k[mBrick].Shell(F + TunSpring, TunHalfW, 0.4f, -90f, 90f, s0, s1, 20);
        if (!openStart) EndWall(k[mBrick], s0);
        if (!openEnd) EndWall(k[mBrick], s1);

        // Pipes along the ceiling with hangers.
        var pipes = k[mPipe];
        foreach (var (px, py, r) in new[] { (-0.55f, 3.12f, 0.12f), (0.35f, 3.22f, 0.08f), (0.8f, 2.95f, 0.06f) })
        {
            pipes.Cyl(new Vector3(px, F + py, s0), new Vector3(px, F + py, s1), r, 10, false);
            float ceil = TunSpring + Mathf.Sqrt(TunHalfW * TunHalfW - px * px);
            for (float s = s0 + 1.5f; s < s1; s += 3f) g.Cyl(new Vector3(px, F + py, s), new Vector3(px, F + ceil + 0.05f, s), 0.012f, 4, false);
        }
        foreach (var p in parts) p.Xf = Matrix4x4.identity;
    }

    static void EndWall(MB mb, float s) => mb.Box(new Vector3(0, TunFloor + 1.95f, s), new Vector3(2 * TunHalfW + 0.8f, 3.9f, 0.4f));

    /// <summary>
    /// Stair from the tunnel floor up to ground level, leaving the tunnel at bottom along dir. The flight rises from
    /// bottom + dir * approach; the approach is a flat passage (floor, walls, ceiling) out of a side opening.
    /// </summary>
    static void StairShaft(Kit k, Vector3 entry, Vector3 dir, float approach = 0f, float sideExit = 0f)
    {
        const float w = 2.4f;
        var side = Vector3.Cross(Vector3.up, dir).normalized;
        var bottom = entry + dir * approach;
        if (approach > 0f)
        {
            bool alongX = Mathf.Abs(dir.x) > 0.5f;
            Vector3 Sz(float along, float h, float across) => alongX ? new Vector3(along, h, across) : new Vector3(across, h, along);
            var mid = entry + dir * (approach / 2);
            k[mFloor].Box(mid + Vector3.down * 0.15f, Sz(approach, 0.3f, w + 0.6f));
            k[mBrick].Box(mid + Vector3.up * (2.75f + 0.125f), Sz(approach, 0.25f, w + 0.6f));
            foreach (float s in new[] { -1f, 1f })
                k[mBrick].Box(mid + side * s * (w / 2 + 0.15f) + Vector3.up * 1.45f, Sz(approach, 2.9f, 0.3f));
        }
        Flight(k, mConcrete, bottom, dir, w, StairRise, StairRisers, StairRunT / StairRisers, true, leftOffset: w / 2 - 0.05f, rightOffset: w / 2 - 0.05f, guideStopShort: sideExit);   // guides along the handrails
        foreach (float s in new[] { -1f, 1f })
        {
            var c = bottom + dir * (StairRunT / 2) + side * s * (w / 2 + 0.15f) + Vector3.up * ((-0.15f - bottom.y) / 2);
            var size = Mathf.Abs(dir.x) > 0.5f ? new Vector3(StairRunT, -0.15f - bottom.y, 0.3f) : new Vector3(0.3f, -0.15f - bottom.y, StairRunT);
            k[mBrick].Box(c, size);
            k[mSteelGrey].Strut(bottom + side * s * (w / 2 - 0.05f) + Vector3.up * 0.95f,
                                bottom + dir * (StairRunT - sideExit) + side * s * (w / 2 - 0.05f) + Vector3.up * (StairRise * (1f - sideExit / StairRunT) + 0.95f), 0.04f);
        }
        // Sloped ceiling over the buried part of the flight; the building floor slab closes the rest.
        float sEnd = StairRunT * (-0.3f - 2.6f - bottom.y) / StairRise;
        var a = bottom + Vector3.up * 2.75f;
        var b = bottom + dir * sEnd + Vector3.up * (2.75f + StairRise * sEnd / StairRunT);
        var q = Quaternion.LookRotation((b - a).normalized, Vector3.up);
        k[mBrick].Box((a + b) / 2, new Vector3(w + 0.6f, 0.25f, Vector3.Distance(a, b)), q);
        k[mBrick].Box(entry - dir * 0.2f + Vector3.up * 3.3f, Mathf.Abs(dir.x) > 0.5f ? new Vector3(0.4f, 1.2f, w + 0.6f) : new Vector3(w + 0.6f, 1.2f, 0.4f));
    }

    // ------------------------------------------------------------------ designed routes

    static void BuildRoutes()
    {
        const StealthRoute.Exposure Fast = StealthRoute.Exposure.FastExposed, Slow = StealthRoute.Exposure.SlowCovered;
        float y = 1f, t = TunFloor + 1f;
        Vector3 V(float x, float yy, float z) => new Vector3(x, yy, z);

        Route("CellHouse", "DiningHall", Fast, V(110, y, 22.5f), V(110, y, 31), V(110, y, 52), V(110, y, 62), V(96, y, 62), V(96, y, 77));
        Route("CellHouse", "DiningHall", Slow, V(122.5f, y, 14), V(TunX, t, 24), V(TunX, t, KitchenBranchZ), V(126, t, KitchenBranchZ), V(126, y, 91));
        Route("CellHouse", "Laundry", Fast, V(110, y, 52), V(110, y, 62), V(143, y, 62), V(143, y, 125), V(105, y, 125), V(105, y, 136));
        Route("CellHouse", "Laundry", Slow, V(122.5f, y, 14), V(TunX, t, 24), V(TunX, t, 131), V(TunX, y, 141.5f));
        Route("CellHouse", "RecordsAnnex", Fast, V(110, y, 31), V(110, y, 51), V(100, y, 51), V(90, y, 52));
        Route("CellHouse", "RecordsAnnex", Slow, V(122.5f, y, 14), V(TunX, t, TunJunctionZ), V(98, t, TunJunctionZ), V(87.5f, y, 48.6f));
        Route("CellHouse", "ExerciseYard", Fast, V(57, y, 22.5f), V(57, y, 36), V(57, y, 62), V(60, y, 68));
        Route("CellHouse", "ExerciseYard", Slow, V(57, y, 36), V(70, y, 39), V(88, y, 40), V(86, y, 57), V(78, y, 60), V(72.5f, y, 92));
        Route("DiningHall", "Workshops", Fast, V(104, y, 74), V(104, y, 62), V(143, y, 62), V(143, y, 125), V(145, y, 134));
        Route("DiningHall", "Workshops", Slow, V(121, y, 101), V(118.4f, y, 108), V(160, y, 101), V(175, y, 116.5f), V(187, y, 148), V(185.5f, y, 141));
        Route("ExerciseYard", "Segregation", Fast, V(60, y, 116), V(60, y, 125), V(40, y, 125), V(40, y, 143), V(41, y, 155.5f));
        Route("ExerciseYard", "Segregation", Slow, V(42, y, 113.5f), V(13.5f, y, 116), V(9, y, 125), V(9, y, 140), V(39.7f, y, 143.5f));
        Route("Workshops", "SallyPort", Fast, V(185.5f, y, 141), V(198, y, 141), V(198, y, 25));
        Route("Workshops", "SallyPort", Slow, V(185.5f, y, 141), V(188.5f, y, 148.5f), V(195, y, 104), V(175, y, 116.5f), V(160, y, 101), V(152.5f, y, 90), V(186, y, 27), V(189.8f, y, 20.3f));
        Route("Infirmary", "Laundry", Fast, V(72.5f, y, 134), V(72.5f, y, 125), V(105, y, 125), V(105, y, 134));
        Route("Infirmary", "Laundry", Slow, V(62.5f, y, 152), V(87, y, 159), V(93, y, 141), V(95.5f, y, 145));
    }
}
