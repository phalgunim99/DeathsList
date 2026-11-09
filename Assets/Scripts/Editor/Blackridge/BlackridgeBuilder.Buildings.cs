using UnityEngine;
using MB = CellBlockBuilder.MB;

public static partial class BlackridgeBuilder
{
    /// <summary>Triangular prism between x = xa and x = xb; points are (z, y). Used for gables.</summary>
    static void TriPrism(MB mb, float xa, float xb, Vector2 p0, Vector2 p1, Vector2 p2)
    {
        Vector3 A(Vector2 p, float x) => new Vector3(x, p.y, p.x);
        Vector2 U(Vector2 p) => new Vector2(p.x, p.y);
        mb.Tri(A(p0, xa), A(p1, xa), A(p2, xa), Vector3.left, Vector3.left, Vector3.left, U(p0), U(p1), U(p2), Vector3.left);
        mb.Tri(A(p0, xb), A(p1, xb), A(p2, xb), Vector3.right, Vector3.right, Vector3.right, U(p0), U(p1), U(p2), Vector3.right);
        var c = (p0 + p1 + p2) / 3;
        var pts = new[] { p0, p1, p2 };
        for (int i = 0; i < 3; i++)
        {
            var a = pts[i]; var b = pts[(i + 1) % 3];
            var e = (b - a).normalized;
            var n2 = new Vector2(-e.y, e.x);
            if (Vector2.Dot(n2, (a + b) / 2 - c) < 0) n2 = -n2;
            var n = new Vector3(0, n2.y, n2.x);
            mb.Quad(A(a, xa), A(b, xa), A(b, xb), A(a, xb), n, new Vector2(xa, a.x), new Vector2(xa, b.x), new Vector2(xb, b.x), new Vector2(xb, a.x));
        }
    }

    static void HoleRails(Kit inn, Rect hole, string openSide)
    {
        var y = inn[mSteelYellow];
        if (!openSide.Contains("W")) Railing(y, new Vector3(hole.xMin, 0.05f, hole.yMin), new Vector3(hole.xMin, 0.05f, hole.yMax));
        if (!openSide.Contains("E")) Railing(y, new Vector3(hole.xMax, 0.05f, hole.yMin), new Vector3(hole.xMax, 0.05f, hole.yMax));
        if (!openSide.Contains("S")) Railing(y, new Vector3(hole.xMin, 0.05f, hole.yMin), new Vector3(hole.xMax, 0.05f, hole.yMin));
        if (!openSide.Contains("N")) Railing(y, new Vector3(hole.xMin, 0.05f, hole.yMax), new Vector3(hole.xMax, 0.05f, hole.yMax));
    }

    // ------------------------------------------------------------------ dining hall, kitchen, loading bay, bin store

    static void BuildDiningHall(Transform parent)
    {
        const float x0 = 88, z0 = 75, x1 = 128, z1 = 100, h = 6f, t = 0.35f;
        var ext = new Kit(Child(parent, "Exterior"), false);
        var inn = new Kit(Child(parent, "Interior"), true);
        var lights = Child(parent, "Lights");
        var signs = Child(parent, "Signs");

        var s = Ops(Op.Door(96, 2.4f, 2.6f), Op.Door(104, 2.4f, 2.6f));
        var n = Ops(Op.Door(121, 3.5f, 3.5f), Op.Door(95, 1.2f, 2.2f));
        for (float x = 90; x <= 126; x += 4) { s.Add(Op.Win(x, 2.4f, 4.0f, 5.4f)); if (x < 118 || x > 124) n.Add(Op.Win(x, 2.4f, 4.0f, 5.4f)); }
        var w = Ops(); var e = Ops(Op.Door(83, 1.2f, 2.2f));
        for (float z = 79; z <= 97; z += 4) { w.Add(Op.Win(z, 2.4f, 4.0f, 5.4f)); e.Add(Op.Win(z + 2, 2.4f, 4.0f, 5.4f)); }
        Shell(ext, inn, mBrick, mBlockGrey, x0, z0, x1, z1, 0, h, t, s, n, w, e);
        Slab(inn[mFloor], x0 + t, z0 + t, x1 - t, z1 - t, 0.05f, 0.2f, TunnelHoleKitchen);
        FlatRoof(ext, inn, x0, z0, x1, z1, h + 0.4f, t);
        Ladder(ext[mSteelGrey], new Vector3(x0, 0, 90), Vector3.left, h + 0.4f);
        ext[mSteelGrey].Box(new Vector3(x0 + 1.5f, h + 0.55f, 90), new Vector3(1f, 0.3f, 1f));
        HoleRails(inn, TunnelHoleKitchen, "N");

        // Serving counter with a hot line, tray rail and sneeze guard; kitchen behind the wall.
        Wall(inn[mBlockGrey], null, 112.3f, z0 + t, 112.3f, z1 - t, 0, h - 0.05f, 0.2f, Ops(Op.Win(86, 12f, 0.95f, 2.2f, false), Op.Door(96.5f, 1.2f, 2.2f)));
        inn[mStainless].Box(new Vector3(111.7f, 0.45f, 86), new Vector3(1.0f, 0.9f, 12f));
        for (int i = 0; i < 8; i++) inn[mBlack].Box(new Vector3(111.7f, 0.905f, 80.8f + 1.4f * i), new Vector3(0.6f, 0.02f, 1.1f));
        inn[mGlass].Box(new Vector3(111.35f, 1.4f, 86), new Vector3(0.02f, 0.55f, 12f));
        for (float z = 80; z <= 92; z += 2) inn[mStainless].Box(new Vector3(111.35f, 1.12f, z), new Vector3(0.03f, 0.5f, 0.03f));
        inn[mStainless].Box(new Vector3(110.95f, 0.85f, 86), new Vector3(0.4f, 0.04f, 12f));
        for (int i = 0; i < 3; i++) inn[mBinGrey].Box(new Vector3(110.9f, 0.3f + 0.25f * i, 78.6f), new Vector3(0.5f, 0.02f, 0.38f));
        inn[mBinGrey].Box(new Vector3(110.9f, 0.4f, 78.6f), new Vector3(0.52f, 0.8f, 0.4f));

        // Long steel tables bolted to the floor, with fixed benches; structural columns between.
        foreach (float xc in new[] { 93f, 99.5f, 106f })
            foreach (float zc in new[] { 78.5f, 82.5f, 86.5f, 90.5f, 94.5f, 98.2f })
            {
                inn[mStainless].Box(new Vector3(xc, 0.78f, zc), new Vector3(5f, 0.05f, 0.8f));
                foreach (float dz in new[] { -0.68f, 0.68f }) inn[mSteelGrey].Box(new Vector3(xc, 0.48f, zc + dz), new Vector3(5f, 0.05f, 0.3f));
                foreach (float dx in new[] { -1.8f, 0f, 1.8f })
                {
                    inn[mSteelGrey].Box(new Vector3(xc + dx, 0.39f, zc), new Vector3(0.12f, 0.74f, 0.12f));
                    inn[mSteelGrey].Box(new Vector3(xc + dx, 0.45f, zc), new Vector3(0.06f, 0.05f, 1.5f));
                }
            }
        foreach (float xc in new[] { 96.25f, 102.75f })
            foreach (float zc in new[] { 80.5f, 88.5f, 96.5f })
                inn[mConcrete].Box(new Vector3(xc, h / 2, zc), new Vector3(0.5f, h, 0.5f));

        // Kitchen: ranges under an extraction hood, prep tables, walk-in fridge, dishwashing.
        for (int i = 0; i < 4; i++)
        {
            float z = 80.5f + 1.05f * i;
            inn[mStainless].Box(new Vector3(119.5f, 0.45f, z), new Vector3(1.0f, 0.9f, 1.0f));
            inn[mBlack].Box(new Vector3(119.5f, 0.91f, z), new Vector3(0.9f, 0.02f, 0.9f));
        }
        inn[mStainless].Box(new Vector3(119.5f, 2.6f, 82.1f), new Vector3(2.0f, 0.6f, 4.8f));
        foreach (float z in new[] { 80f, 84.2f }) inn[mStainless].Cyl(new Vector3(119.5f, 2.9f, z), new Vector3(119.5f, h - 0.05f, z), 0.04f, 6);
        foreach (float z in new[] { 91.5f, 94.5f })
        {
            inn[mStainless].Box(new Vector3(117f, 0.9f, z), new Vector3(2.6f, 0.04f, 0.9f));
            inn[mStainless].Box(new Vector3(117f, 0.25f, z), new Vector3(2.5f, 0.03f, 0.8f));
            foreach (float dx in new[] { -1.2f, 1.2f }) foreach (float dz in new[] { -0.4f, 0.4f })
                inn[mStainless].Box(new Vector3(117f + dx, 0.45f, z + dz), new Vector3(0.04f, 0.9f, 0.04f));
        }
        float fx0 = 123.5f, fz0 = 95f, fx1 = x1 - t - 0.06f, fz1 = z1 - t - 0.06f;
        Wall(inn[mStainless], null, fx0, fz0, fx0, fz1, 0.05f, 2.6f, 0.12f, Ops(Op.Door(97.4f, 1.0f, 2.1f)));
        Wall(inn[mStainless], null, fx0, fz0, fx1, fz0, 0.05f, 2.6f, 0.12f);
        inn[mStainless].Box(new Vector3((fx0 + fx1) / 2, 2.7f, (fz0 + fz1) / 2), new Vector3(fx1 - fx0, 0.1f, fz1 - fz0));
        inn[mStainless].Box(new Vector3(fx0 - 0.45f, 1.1f, 96.4f), new Vector3(0.9f, 2.1f, 0.06f), Quaternion.Euler(0, 20, 0));
        for (int r = 0; r < 3; r++) inn[mSteelGrey].Box(new Vector3(126.9f, 0.5f + 0.6f * r, 97.3f), new Vector3(0.5f, 0.03f, 4f));
        for (int i = 0; i < 3; i++)
        {
            inn[mStainless].Box(new Vector3(114f + 1.4f * i, 0.45f, 99.1f), new Vector3(1.3f, 0.9f, 0.7f));
            inn[mBlack].Box(new Vector3(114f + 1.4f * i, 0.91f, 99.1f), new Vector3(0.9f, 0.02f, 0.5f));
        }
        inn[mStainless].Box(new Vector3(118.8f, 0.85f, 98.9f), new Vector3(1.4f, 1.7f, 1.0f));
        inn[mSteelGrey].Box(new Vector3(120.6f, 0.9f, 99.1f), new Vector3(1.6f, 0.04f, 0.7f));

        // Lights: even ceiling fluorescents; two shadowed so the tables and columns throw shadows.
        foreach (float x in new[] { 92f, 100f, 108f })
            foreach (float z in new[] { 79f, 87.5f, 96f })
            {
                var l = Fluoro(inn, lights, new Vector3(x, h - 0.4f, z), true, 10.5f, 55f);
                if (x == 100f && z != 87.5f) Shadowed(l);
            }
        foreach (float x in new[] { 116f, 122f })
            foreach (float z in new[] { 81f, 92f })
                Fluoro(inn, lights, new Vector3(x, h - 0.4f, z), false, 10.5f, 50f);
        Fluoro(inn, lights, new Vector3(125.5f, 2.55f, 97.3f), false, 3.5f, 4f, 6500f);

        Sign(ext, signs, "DINING HALL", new Vector3(100, 3.4f, z0 - 0.01f), Vector3.back, 0.3f, mSignBlue, Paper);
        Sign(inn, signs, "KITCHEN - STAFF ONLY", new Vector3(112.18f, 2.55f, 96.5f), Vector3.left, 0.12f, mSignYellow, Ink);
        Sign(inn, signs, "NO SMOKING", new Vector3(x0 + 0.43f, 2.2f, 87.5f), Vector3.right, 0.16f, mSignWhite, Warning);
        Sign(inn, signs, "SERVERY", new Vector3(112.18f, 2.55f, 86f), Vector3.left, 0.18f, mSignBlue, Paper);

        // Loading bay and bin store behind the hall.
        ext[mConcrete].Box(new Vector3(118, 0.03f, 107), new Vector3(20f, 0.06f, 14f));
        ext[mSteelGrey].Box(new Vector3(121, 0.08f, 100.9f), new Vector3(3.5f, 0.05f, 1.6f));
        foreach (float x in new[] { 119f, 123f }) ext[mRubber].Box(new Vector3(x, 0.8f, 100.15f), new Vector3(0.3f, 0.5f, 0.3f));
        ext[mBrick].Box(new Vector3(89.15f, 1.1f, 104f), new Vector3(0.3f, 2.2f, 8f));
        ext[mBrick].Box(new Vector3(93.5f, 1.1f, 107.85f), new Vector3(9f, 2.2f, 0.3f));
        ext[mConcrete].Box(new Vector3(95, 0.03f, 104), new Vector3(12f, 0.06f, 8f));
        Sign(ext, signs, "LOADING BAY", new Vector3(121, 4.0f, z1 + 0.01f), Vector3.forward, 0.25f, mSignYellow, Ink);
        Sign(ext, signs, "NO SMOKING", new Vector3(110, 2.2f, z1 + 0.01f), Vector3.forward, 0.16f, mSignWhite, Warning);

        ext.Flush(); inn.Flush();

        foreach (float x in new[] { 91.5f, 94.5f, 97.5f })
        {
            var skip = new MB();
            skip.Box(new Vector3(0, 0.65f, 0), new Vector3(1.9f, 1.1f, 1.2f));
            skip.Box(new Vector3(0, 1.24f, 0), new Vector3(2.0f, 0.06f, 1.3f));
            CoverParts("BinStore", "Dumpster", new Vector3(x, 0.06f, 106.6f), 0, false, new Vector3(2f, 1.3f, 1.3f), (mBinGreen, skip));
        }
        foreach (float z in new[] { 101.5f, 102.5f, 103.5f }) CoverBox("BinStore", "WheelieBin", mBinGrey, new Vector3(90.2f, 0.06f, z), new Vector3(0.6f, 1.05f, 0.7f), 0, false);
        foreach (var p in new[] { new Vector3(111, 0.06f, 103), new Vector3(111, 0.06f, 104.4f), new Vector3(126, 0.06f, 110), new Vector3(112.4f, 0.06f, 103) })
            CoverBox("LoadingBay", "Pallet", mCrate, p, new Vector3(1.2f, 1.1f, 1.0f), 0, false);
        CoverBox("LoadingBay", "RollCage", mSteelGrey, new Vector3(126, 0.06f, 103), new Vector3(0.8f, 1.7f, 0.7f), 0, false);
        CoverBox("Kitchen", "RackTrolley", mStainless, new Vector3(114.5f, 0.05f, 88), new Vector3(0.6f, 1.7f, 0.5f), 0, true);

        Probe("DiningHall", new Vector3(100, 1.7f, 87.5f), new Vector3(100, 3f, 87.5f), new Vector3(23.8f, 6f, 24.3f));
        Probe("Kitchen", new Vector3(119, 1.7f, 87.5f), new Vector3(120, 3f, 87.5f), new Vector3(15.3f, 6f, 24.3f));
        DarkPocket("BinStore", new Vector3(95, 1.2f, 104.5f), new Vector3(10f, 2.4f, 6f), 0.2f);
        DarkPocket("Kitchen_WalkInFridge", new Vector3(125.6f, 1.2f, 97.4f), new Vector3(3.6f, 2.4f, 4f), 0.15f);
    }

    // ------------------------------------------------------------------ workshops

    static void BuildWorkshops(Transform parent)
    {
        const float x0 = 135, z0 = 135, x1 = 185, z1 = 155, h = 4.5f, t = 0.35f, peak = 6.8f;
        var ext = new Kit(Child(parent, "Exterior"), false);
        var inn = new Kit(Child(parent, "Interior"), true);
        var lights = Child(parent, "Lights");
        var signs = Child(parent, "Signs");
        var s = Ops(Op.Door(145, 1.2f, 2.2f), Op.Win(139, 2f, 1.2f, 3.2f));
        var n = Ops();
        for (float x = 150; x <= 180; x += 6) s.Add(Op.Win(x, 2f, 1.2f, 3.2f));
        for (float x = 140; x <= 180; x += 6) n.Add(Op.Win(x, 2f, 1.2f, 3.2f));
        Shell(ext, inn, mBrick, mBlockGrey, x0, z0, x1, z1, 0, h, t, s,
            n, Ops(Op.Door(150, 1.2f, 2.2f), Op.Win(141, 2f, 1.2f, 3.2f)), Ops(Op.Door(141, 4f, 4f), Op.Win(151, 1.5f, 1.2f, 3.2f)));
        Slab(inn[mFloor], x0 + t, z0 + t, x1 - t, z1 - t, 0.05f, 0.2f);

        // Sawtooth roof: four north-light teeth, glazing facing north, gable infills at both ends.
        for (int j = 0; j < 4; j++)
        {
            float za = z0 + 5 * j, zb = za + 5;
            var a = new Vector3(0, h, za); var b = new Vector3(0, peak, zb);
            var dir = (b - a).normalized;
            var q = Quaternion.LookRotation(dir, Vector3.up);
            var mid = new Vector3((x0 + x1) / 2, (h + peak) / 2, (za + zb) / 2);
            float slope = Vector3.Distance(a, b);
            ext[mRoof].Box(mid + q * Vector3.up * 0.12f, new Vector3(x1 - x0 + 0.4f, 0.25f, slope + 0.1f), q);
            inn[mBlockGrey].Box(mid - q * Vector3.up * 0.03f, new Vector3(x1 - x0 - 2 * t, 0.04f, slope), q);
            ext[mGlass].Box(new Vector3((x0 + x1) / 2, (h + peak) / 2, zb), new Vector3(x1 - x0, peak - h, 0.04f));
            for (float x = x0 + 2.5f; x < x1; x += 2.5f) ext[mSteelGrey].Box(new Vector3(x, (h + peak) / 2, zb), new Vector3(0.08f, peak - h, 0.1f));
            inn[mSteelGrey].Box(new Vector3((x0 + x1) / 2, h - 0.1f, zb - 0.1f), new Vector3(x1 - x0 - 2 * t, 0.2f, 0.15f));   // truss chord
            foreach (float gx in new[] { x0, x1 - t })
                TriPrism(ext[mBrick], gx, gx + t, new Vector2(za, h), new Vector2(zb, h), new Vector2(zb, peak));
            foreach (float gx in new[] { x0 + t, x1 - t - 0.06f })
                TriPrism(inn[mBlockGrey], gx, gx + 0.06f, new Vector2(za + 0.1f, h), new Vector2(zb, h), new Vector2(zb, peak - 0.1f));
        }
        ext[mBrick].Box(new Vector3(x1 + 1.3f, 12.5f, 145f), new Vector3(2.6f, 25f, 2.6f));     // 25 m brick chimney
        ext[mConcrete].Box(new Vector3(x1 + 1.3f, 25.15f, 145f), new Vector3(3.0f, 0.3f, 3.0f));
        Ladder(ext[mSteelGrey], new Vector3(x0, 0, 140), Vector3.left, h + 0.3f);
        ext[mSteelGrey].Box(new Vector3(x1 + 0.03f, 4.25f, 141), new Vector3(0.08f, 0.4f, 4.4f));   // roller door box

        // Workbenches with vices, machine tools along the north wall.
        foreach (float z in new[] { 141.5f, 147f })
            for (float x = 141; x < 172; x += 4.5f)
            {
                inn[mWood].Box(new Vector3(x, 0.9f, z), new Vector3(3f, 0.06f, 0.9f));
                inn[mSteelGrey].Box(new Vector3(x, 0.3f, z), new Vector3(2.9f, 0.03f, 0.8f));
                foreach (float dx in new[] { -1.4f, 1.4f }) foreach (float dz in new[] { -0.4f, 0.4f })
                    inn[mSteelGrey].Box(new Vector3(x + dx, 0.45f, z + dz), new Vector3(0.05f, 0.9f, 0.05f));
                inn[mSteelGrey].Box(new Vector3(x - 1.1f, 1.02f, z - 0.3f), new Vector3(0.2f, 0.18f, 0.25f));
            }
        foreach (float x in new[] { 140f, 146f, 152f })
        {
            inn[mSteelGrey].Box(new Vector3(x, 0.45f, 152.3f), new Vector3(2.2f, 0.9f, 0.8f));
            inn[mPipe].Box(new Vector3(x, 1.05f, 152.3f), new Vector3(2.1f, 0.3f, 0.5f));
            inn[mPipe].Box(new Vector3(x - 0.8f, 1.3f, 152.3f), new Vector3(0.5f, 0.5f, 0.55f));
        }
        foreach (float x in new[] { 158f, 162f })
        {
            inn[mSteelGrey].Box(new Vector3(x, 0.1f, 153f), new Vector3(0.6f, 0.2f, 0.6f));
            inn[mSteelGrey].Cyl(new Vector3(x, 0.2f, 153.2f), new Vector3(x, 1.8f, 153.2f), 0.06f, 8);
            inn[mPipe].Box(new Vector3(x, 1.65f, 152.95f), new Vector3(0.35f, 0.45f, 0.6f));
            inn[mSteelGrey].Box(new Vector3(x, 0.85f, 152.9f), new Vector3(0.45f, 0.04f, 0.45f));
        }
        inn[mPipe].Box(new Vector3(168f, 0.95f, 153f), new Vector3(0.8f, 1.9f, 0.8f));

        // Tool boards with painted outlines (some tools missing) between the south windows.
        foreach (float x in new[] { 142.5f, 153f, 159f, 165f, 171f, 177f })
        {
            float zf = z0 + t + 0.08f;
            inn[mBoard].Box(new Vector3(x, 1.9f, zf), new Vector3(2f, 1.0f, 0.03f));
            for (int i = 0; i < 6; i++)
            {
                float ow = 0.12f + 0.1f * CellBlockBuilder.Hash(i, (int)x, 3), oh = 0.25f + 0.4f * CellBlockBuilder.Hash(i, (int)x, 4);
                var c = new Vector3(x - 0.75f + 0.3f * i, 1.9f, zf + 0.018f);
                var p = inn[mPaint];
                p.Box(c + Vector3.up * oh / 2, new Vector3(ow, 0.012f, 0.004f));
                p.Box(c - Vector3.up * oh / 2, new Vector3(ow, 0.012f, 0.004f));
                p.Box(c + Vector3.right * ow / 2, new Vector3(0.012f, oh, 0.004f));
                p.Box(c - Vector3.right * ow / 2, new Vector3(0.012f, oh, 0.004f));
                if (CellBlockBuilder.Hash(i, (int)x, 5) > 0.3f) inn[mSteelGrey].Box(c + Vector3.forward * 0.02f, new Vector3(ow * 0.7f, oh * 0.85f, 0.03f));
            }
        }

        // Material racks near the west wall: cantilever arms with bar stock and timber.
        for (float z = 142; z <= 152; z += 5)
        {
            inn[mSteelGrey].Box(new Vector3(135.6f, 1.4f, z), new Vector3(0.2f, 2.8f, 0.2f));
            for (float y = 0.5f; y < 2.8f; y += 0.7f)
            {
                inn[mSteelGrey].Box(new Vector3(136.4f, y, z), new Vector3(1.4f, 0.08f, 0.1f));
                inn[(y < 1.5f) ? mWood : mSteelGrey].Box(new Vector3(136.4f, y + 0.1f, z + 2.5f), new Vector3(1.2f, 0.12f, 5f));
            }
        }

        for (float x = 142; x < 180; x += 10)
            foreach (float z in new[] { 140f, 149.5f })
                Fluoro(inn, lights, new Vector3(x, h - 0.25f, z), true, 6.5f, 14f);

        Sign(ext, signs, "WORKSHOPS", new Vector3(145, 3.0f, z0 - 0.01f), Vector3.back, 0.28f, mSignBlue, Paper);
        Sign(ext, signs, "LOADING", new Vector3(x1 + 0.01f, 4.7f, 141), Vector3.right, 0.22f, mSignYellow, Ink);
        Sign(inn, signs, "NO SMOKING", new Vector3(x0 + t + 0.08f, 2.3f, 146), Vector3.right, 0.16f, mSignWhite, Warning);
        Sign(inn, signs, "ALL TOOLS SIGNED OUT AND RETURNED", new Vector3(160, 2.7f, z0 + t + 0.08f), Vector3.forward, 0.12f, mSignYellow, Ink);
        ext.Flush(); inn.Flush();

        foreach (var p in new[] { new Vector3(181.5f, 0.05f, 145), new Vector3(181.5f, 0.05f, 146.3f), new Vector3(180.2f, 0.05f, 145) })
            CoverBox("WorkshopsInterior", "Crate", mCrate, p, new Vector3(1.2f, 1.1f, 1.1f), 0, true);
        CoverBox("WorkshopsInterior", "Pallet", mCrate, new Vector3(176, 0.05f, 152.5f), new Vector3(1.2f, 0.9f, 1f), 0, true);
        Probe("Workshops", new Vector3(160, 1.7f, 145), new Vector3(160, 3.3f, 145), new Vector3(49.3f, 6.8f, 19.3f));
        DarkPocket("Workshops_MaterialRacks", new Vector3(137.6f, 1.2f, 147f), new Vector3(2.2f, 2.4f, 11f), 0.15f);
    }

    // ------------------------------------------------------------------ laundry

    static void BuildLaundry(Transform parent)
    {
        const float x0 = 95, z0 = 135, x1 = 125, z1 = 150, h = 4.5f, t = 0.35f;
        var ext = new Kit(Child(parent, "Exterior"), false);
        var inn = new Kit(Child(parent, "Interior"), true);
        var lights = Child(parent, "Lights");
        var signs = Child(parent, "Signs");
        var n = Ops();
        for (float x = 99; x <= 121; x += 6) n.Add(Op.Win(x, 1.2f, 3.0f, 3.8f));
        Shell(ext, inn, mBrick, mBlockGrey, x0, z0, x1, z1, 0, h, t,
            Ops(Op.Door(105, 2.0f, 2.4f), Op.Win(100, 1.6f, 1.2f, 3.0f), Op.Win(112, 1.6f, 1.2f, 3.0f), Op.Win(118, 1.6f, 1.2f, 3.0f)),
            n, Ops(Op.Door(145, 1.2f, 2.2f)), Ops(Op.Win(140, 1.6f, 1.2f, 3.0f)));
        Slab(inn[mFloor], x0 + t, z0 + t, x1 - t, z1 - t, 0.05f, 0.2f, TunnelHoleLaundry);
        FlatRoof(ext, inn, x0, z0, x1, z1, h + 0.4f, t);
        HoleRails(inn, TunnelHoleLaundry, "N");
        Ladder(ext[mSteelGrey], new Vector3(x1, 0, 146), Vector3.right, h + 0.4f);
        ext[mSteelGrey].Box(new Vector3(x1 - 1.5f, h + 0.55f, 146), new Vector3(1f, 0.3f, 1f));

        // External vents on the north wall and steam pipes up the east wall onto the roof.
        for (float x = 98; x <= 122; x += 4)
        {
            ext[mSteelGrey].Box(new Vector3(x, 3.3f, z1 + 0.2f), new Vector3(0.8f, 0.6f, 0.4f));
            for (int i = 0; i < 4; i++) ext[mBlack].Box(new Vector3(x, 3.1f + 0.13f * i, z1 + 0.41f), new Vector3(0.7f, 0.03f, 0.02f));
        }
        foreach (float z in new[] { 137f, 138f })
        {
            ext[mPipe].Cyl(new Vector3(x1 + 0.3f, 0.6f, z), new Vector3(x1 + 0.3f, h + 1.2f, z), 0.1f, 10);
            ext[mPipe].Cyl(new Vector3(x1 + 0.3f, h + 1.2f, z), new Vector3(x1 - 6f, h + 1.2f, z), 0.1f, 10);
        }

        // Washers along the north wall, stacked dryers, folding tables, overhead steam pipes.
        for (int i = 0; i < 5; i++)
        {
            float x = 97.8f + 2.5f * i;
            inn[mStainless].Box(new Vector3(x, 0.85f, 148.7f), new Vector3(2.0f, 1.7f, 1.4f));
            inn[mBlack].Cyl(new Vector3(x, 0.9f, 147.99f), new Vector3(x, 0.9f, 147.95f), 0.42f, 16);
            inn[mPipe].Cyl(new Vector3(x + 0.6f, 1.7f, 148.7f), new Vector3(x + 0.6f, 3.9f, 148.7f), 0.05f, 6);
        }
        for (int i = 0; i < 5; i++)
            for (int r = 0; r < 2; r++)
            {
                float x = 111.5f + 1.25f * i;
                inn[mStainless].Box(new Vector3(x, 0.55f + 1.05f * r, 149f), new Vector3(1.2f, 1.0f, 1.1f));
                inn[mBlack].Cyl(new Vector3(x, 0.55f + 1.05f * r, 148.44f), new Vector3(x, 0.55f + 1.05f * r, 148.42f), 0.33f, 14);
            }
        foreach (float x in new[] { 100f, 105f, 110f })
        {
            inn[mStainless].Box(new Vector3(x, 0.9f, 142.5f), new Vector3(2.6f, 0.04f, 1.0f));
            foreach (float dx in new[] { -1.2f, 1.2f }) foreach (float dz in new[] { -0.45f, 0.45f })
                inn[mStainless].Box(new Vector3(x + dx, 0.45f, 142.5f + dz), new Vector3(0.04f, 0.9f, 0.04f));
            inn[mCurtain].Box(new Vector3(x - 0.6f, 0.98f, 142.5f), new Vector3(0.6f, 0.12f, 0.45f));
        }
        foreach (float z in new[] { 141.5f, 146.5f })
        {
            inn[mPipe].Cyl(new Vector3(x0 + t, 3.9f, z), new Vector3(x1 - t, 3.9f, z), 0.12f, 10);
            for (float x = 97; x < x1; x += 3) inn[mSteelGrey].Cyl(new Vector3(x, 3.9f, z), new Vector3(x, h - 0.05f, z), 0.015f, 4, false);
        }
        foreach (float z in new[] { 142f, 147.5f })
            foreach (float x in new[] { 99f, 108f, 117f })
                Fluoro(inn, lights, new Vector3(x, h - 0.3f, z), true, 6f, 12f);

        Sign(ext, signs, "LAUNDRY", new Vector3(105, 2.9f, z0 - 0.01f), Vector3.back, 0.25f, mSignBlue, Paper);
        Sign(inn, signs, "CAUTION HOT PIPES", new Vector3(x0 + t + 0.08f, 2.6f, 141.5f), Vector3.right, 0.12f, mSignYellow, Ink);
        Sign(inn, signs, "NO SMOKING", new Vector3(x0 + t + 0.08f, 2.0f, 147f), Vector3.right, 0.12f, mSignWhite, Warning);
        ext.Flush(); inn.Flush();

        foreach (var (p, yaw) in new[] { (new Vector3(100, 0.05f, 145.2f), 0f), (new Vector3(104, 0.05f, 145.4f), 10f), (new Vector3(116, 0.05f, 144.5f), -5f), (new Vector3(112, 0.05f, 139.5f), 90f) })
            LaundryCart("LaundryInterior", p, yaw, true);
        Probe("Laundry", new Vector3(110, 1.7f, 142.5f), new Vector3(110, 2.25f, 142.5f), new Vector3(29.3f, 4.5f, 14.3f));
        DarkPocket("Laundry_BehindCarts", new Vector3(98, 1.2f, 145.5f), new Vector3(3f, 2.4f, 3f), 0.25f);
    }

    // ------------------------------------------------------------------ infirmary

    static void BuildInfirmary(Transform parent)
    {
        const float x0 = 50, z0 = 135, x1 = 75, z1 = 150, h = 3.5f, t = 0.35f;
        var ext = new Kit(Child(parent, "Exterior"), false);
        var inn = new Kit(Child(parent, "Interior"), true);
        var lights = Child(parent, "Lights");
        var signs = Child(parent, "Signs");
        var stairHole = new Rect(71.8f, 138f, 2.6f, 4.2f);
        for (int f = 0; f < 2; f++)
        {
            float y = f * h;
            var s = Ops(Op.Win(54, 1.4f, 1f, 2.4f), Op.Win(58, 1.4f, 1f, 2.4f), Op.Win(62, 1.4f, 1f, 2.4f), Op.Win(66, 1.4f, 1f, 2.4f));
            if (f == 0) s.Add(Op.Door(72.5f, 1.8f, 2.4f));
            var n = Ops(Op.Win(54, 1.4f, 1f, 2.4f), Op.Win(58, 1.4f, 1f, 2.4f), Op.Win(62, 1.4f, 1f, 2.4f), Op.Win(66, 1.4f, 1f, 2.4f), Op.Win(70, 1.4f, 1f, 2.4f));
            Shell(ext, inn, mBrick, mBlockGrey, x0, z0, x1, z1, y, h, t, s, n, Ops(Op.Win(139, 1.4f, 1f, 2.4f), Op.Win(146, 1.4f, 1f, 2.4f)), Ops(Op.Win(146, 1.4f, 1f, 2.4f)));
            Slab(inn[f == 0 ? mTile : mFloor], x0 + t, z0 + t, x1 - t, z1 - t, y + 0.05f, f == 0 ? 0.2f : 0.3f, f == 0 ? new Rect[0] : new[] { stairHole });
            // Stair core wall, with a door from the corridor (ground) or the ward (upper).
            Wall(inn[mBlockGrey], null, 70, z0 + t, 70, z1 - t, y, h - 0.05f, 0.15f, Ops(f == 0 ? Op.Door(142.5f, 1.2f, 2.2f) : Op.Door(136.8f, 1.2f, 2.2f)));
        }
        FlatRoof(ext, inn, x0, z0, x1, z1, 2 * h + 0.4f, t);
        Switchback(inn[mConcrete], inn[mSteelYellow], new Vector3(74.4f, 0.05f, 138f), -90f, h, 1);
        Railing(inn[mSteelYellow], new Vector3(71.8f, h + 0.05f, 138f), new Vector3(71.8f, h + 0.05f, 142.2f), 1f);

        // Ground: ward A, examination room, corridor, ward B, pharmacy.
        var w = inn[mBlockGrey];
        Wall(w, null, x0 + t, 141.4f, 70, 141.4f, 0, h - 0.05f, 0.15f, Ops(Op.Door(56, 1.2f, 2.2f), Op.Door(66, 1.0f, 2.2f)));
        Wall(w, null, x0 + t, 143.6f, 70, 143.6f, 0, h - 0.05f, 0.15f, Ops(Op.Door(56, 1.2f, 2.2f), Op.Door(66, 1.0f, 2.2f)));
        Wall(w, null, 62.5f, z0 + t, 62.5f, 141.4f, 0, h - 0.05f, 0.15f);
        Wall(w, null, 62.5f, 143.6f, 62.5f, z1 - t, 0, h - 0.05f, 0.15f);
        foreach (float x in new[] { 52.2f, 55.2f, 58.2f, 61.0f }) { HospitalBed(inn, new Vector3(x, 0.05f, 136.5f), 1); HospitalBed(inn, new Vector3(x, 0.05f, 148.5f), -1); }
        inn[mLaminate].Box(new Vector3(66.2f, 0.45f, 137.4f), new Vector3(0.8f, 0.7f, 2.0f));       // examination couch
        inn[mCurtain].Box(new Vector3(66.2f, 0.85f, 137.4f), new Vector3(0.75f, 0.1f, 1.95f));
        inn[mLaminate].Box(new Vector3(68.8f, 0.75f, 140.2f), new Vector3(1.4f, 0.04f, 0.7f));
        inn[mStainless].Box(new Vector3(63.4f, 0.45f, 140.5f), new Vector3(1.0f, 0.9f, 0.6f));
        MedicineCabinet(inn, new Vector3(69.4f, 0.05f, 136f));
        foreach (float x in new[] { 64.0f, 65.6f, 67.2f }) MedicineCabinet(inn, new Vector3(x, 0.05f, 149.3f));
        inn[mLaminate].Box(new Vector3(66f, 0.5f, 145.5f), new Vector3(3f, 1.0f, 0.6f));
        // Upper floor: ward C and a nurse station.
        foreach (float x in new[] { 52.2f, 55.2f, 58.2f, 61.2f, 64.2f })
        {
            HospitalBed(inn, new Vector3(x, h + 0.05f, 136.5f), 1);
            HospitalBed(inn, new Vector3(x, h + 0.05f, 148.5f), -1);
        }
        inn[mLaminate].Box(new Vector3(67.5f, h + 0.55f, 142.5f), new Vector3(1.0f, 1.0f, 3.0f));

        Fluoro(inn, lights, new Vector3(56.5f, h - 0.25f, 138.4f), true, 4.5f, 8f);
        Fluoro(inn, lights, new Vector3(56.5f, h - 0.25f, 146.6f), true, 4.5f, 8f);
        Fluoro(inn, lights, new Vector3(66.2f, h - 0.25f, 138.4f), true, 4.5f, 9f, 5600f);
        Fluoro(inn, lights, new Vector3(66.2f, h - 0.25f, 146.6f), true, 4.5f, 8f);
        Fluoro(inn, lights, new Vector3(60f, h - 0.25f, 142.5f), true, 4f, 6f);
        Fluoro(inn, lights, new Vector3(72.4f, h - 0.25f, 136.6f), true, 4f, 6f);
        foreach (float x in new[] { 55f, 63f }) Fluoro(inn, lights, new Vector3(x, 2 * h - 0.25f, 142.5f), true, 5f, 9f);
        Fluoro(inn, lights, new Vector3(67.5f, 2 * h - 0.25f, 140f), true, 4f, 6f);

        Sign(ext, signs, "HEALTHCARE", new Vector3(72.5f, 2.9f, z0 - 0.01f), Vector3.back, 0.22f, mSignBlue, Paper);
        Sign(inn, signs, "EXAMINATION", new Vector3(66f, 2.4f, 141.48f), Vector3.forward, 0.08f, mSignWhite, Ink);
        Sign(inn, signs, "PHARMACY", new Vector3(66f, 2.4f, 143.52f), Vector3.back, 0.08f, mSignWhite, Ink);
        Sign(inn, signs, "WARD A", new Vector3(56f, 2.4f, 141.48f), Vector3.forward, 0.08f, mSignWhite, Ink);
        Sign(inn, signs, "WARD B", new Vector3(56f, 2.4f, 143.52f), Vector3.back, 0.08f, mSignWhite, Ink);
        Sign(inn, signs, "NO SMOKING", new Vector3(69.9f, 1.8f, 140f), Vector3.left, 0.08f, mSignWhite, Warning);
        ext.Flush(); inn.Flush();
        CoverBox("Infirmary", "MedTrolley", mStainless, new Vector3(60, 0.05f, 142.5f), new Vector3(0.9f, 1f, 0.5f), 0, true);
        Probe("Infirmary", new Vector3(60, 1.7f, 142.5f), new Vector3(62.5f, 1.8f, 142.5f), new Vector3(24.3f, 3.5f, 14.3f));
    }

    static void HospitalBed(Kit k, Vector3 headCentre, int dir)
    {
        var st = k[mSteelGrey];
        var c = headCentre + Vector3.forward * dir * 1.0f;
        st.Box(c + Vector3.up * 0.55f, new Vector3(0.9f, 0.08f, 2.0f));
        k[mSignWhite].Box(c + Vector3.up * 0.65f, new Vector3(0.85f, 0.12f, 1.95f));
        st.Box(headCentre + Vector3.up * 0.7f, new Vector3(0.9f, 0.6f, 0.05f));
        foreach (float sx in new[] { -0.42f, 0.42f }) foreach (float sz in new[] { 0f, 2f })
            st.Box(headCentre + new Vector3(sx, 0.28f, dir * sz), new Vector3(0.04f, 0.55f, 0.04f));
        // Curtain rail round the bed, curtain partly drawn on one side.
        var r0 = headCentre + new Vector3(-0.75f, 2.3f, 0); var r1 = headCentre + new Vector3(0.75f, 2.3f, 0);
        var r2 = r1 + Vector3.forward * dir * 2.3f; var r3 = r0 + Vector3.forward * dir * 2.3f;
        st.Strut(r0, r3, 0.03f); st.Strut(r1, r2, 0.03f); st.Strut(r3, r2, 0.03f);
        k[mCurtain].Box((r1 + r2) / 2 + Vector3.down * 0.95f, new Vector3(0.03f, 1.8f, 1.6f));
        k[mCurtain].Box(r3 + new Vector3(0.35f, -0.95f, 0), new Vector3(0.6f, 1.8f, 0.03f));
    }

    static void MedicineCabinet(Kit k, Vector3 baseCentre)
    {
        k[mSignWhite].Box(baseCentre + Vector3.up * 1.0f, new Vector3(1.0f, 2.0f, 0.4f));
        k[mGlass].Box(baseCentre + new Vector3(0, 1.3f, -0.21f), new Vector3(0.9f, 1.2f, 0.02f));
        for (int i = 0; i < 4; i++) k[mSignBlue].Box(baseCentre + new Vector3(-0.3f + 0.2f * i, 1.2f, -0.1f), new Vector3(0.12f, 0.18f, 0.12f));
    }

    // ------------------------------------------------------------------ chapel

    static void BuildChapel(Transform parent)
    {
        const float x0 = 165, z0 = 103, x1 = 185, z1 = 115, h = 4.5f, t = 0.35f, ridge = 8f;
        var ext = new Kit(Child(parent, "Exterior"), false);
        var inn = new Kit(Child(parent, "Interior"), true);
        var lights = Child(parent, "Lights");
        var signs = Child(parent, "Signs");
        var lancets = Ops();
        for (float x = 168; x <= 182; x += 3.5f) lancets.Add(Op.Win(x, 0.8f, 1.5f, 3.8f));
        Shell(ext, inn, mBrick, mBlockCream, x0, z0, x1, z1, 0, h, t, lancets, lancets, Ops(Op.Win(109, 1.0f, 2.0f, 4.0f)), Ops(Op.Door(109, 2.0f, 2.8f)));
        Slab(inn[mFloor], x0 + t, z0 + t, x1 - t, z1 - t, 0.05f, 0.2f);
        float zm = (z0 + z1) / 2;
        foreach (int side in new[] { -1, 1 })
        {
            var a = new Vector3(0, h, zm + side * (z1 - z0) / 2); var b = new Vector3(0, ridge, zm);
            var dir = (b - a).normalized;
            var q = Quaternion.LookRotation(dir, Vector3.up);
            var mid = new Vector3((x0 + x1) / 2, (h + ridge) / 2, (a.z + b.z) / 2);
            float len = Vector3.Distance(a, b);
            ext[mRoof].Box(mid + q * Vector3.up * 0.15f - dir * 0.3f, new Vector3(x1 - x0 + 0.8f, 0.25f, len + 0.8f), q);
            inn[mBlockCream].Box(mid - q * Vector3.up * 0.03f, new Vector3(x1 - x0 - 2 * t, 0.04f, len), q);
        }
        foreach (float gx in new[] { x0, x1 - t })
            TriPrism(ext[mBrick], gx, gx + t, new Vector2(z0, h), new Vector2(z1, h), new Vector2(zm, ridge));
        foreach (float gx in new[] { x0 + t, x1 - t - 0.06f })
            TriPrism(inn[mBlockCream], gx, gx + 0.06f, new Vector2(z0 + t, h), new Vector2(z1 - t, h), new Vector2(zm, ridge - 0.2f));

        // Pews facing the altar at the west end, centre aisle.
        for (float x = 169.5f; x <= 182f; x += 1.6f)
            foreach (float zc in new[] { 105.6f, 112.4f })
            {
                inn[mWood].Box(new Vector3(x, 0.45f, zc), new Vector3(0.45f, 0.05f, 3.6f));
                inn[mWood].Box(new Vector3(x + 0.22f, 0.8f, zc), new Vector3(0.05f, 0.7f, 3.6f));
                foreach (float dz in new[] { -1.7f, 1.7f }) inn[mWood].Box(new Vector3(x, 0.4f, zc + dz), new Vector3(0.5f, 0.8f, 0.06f));
            }
        inn[mWood].Box(new Vector3(166.8f, 0.5f, zm), new Vector3(1.0f, 1.0f, 2.4f));
        inn[mWood].Box(new Vector3(x0 + t + 0.06f, 3.0f, zm), new Vector3(0.1f, 1.8f, 0.14f));
        inn[mWood].Box(new Vector3(x0 + t + 0.06f, 3.4f, zm), new Vector3(0.1f, 0.14f, 1.0f));
        inn[mWood].Box(new Vector3(168.3f, 0.6f, 106.5f), new Vector3(0.5f, 1.2f, 0.5f));
        foreach (float x in new[] { 170f, 178f })
        {
            inn[mSteelGrey].Cyl(new Vector3(x, 5.6f, zm), new Vector3(x, ridge - 0.2f, zm), 0.015f, 4, false);
            inn[mBulb].Cyl(new Vector3(x, 5.5f, zm), new Vector3(x, 5.6f, zm), 0.25f, 10);
            var l = MakeLight(lights, "Pendant", LightType.Spot, new Vector3(x, 5.45f, zm), Quaternion.Euler(90, 0, 0), 22f, 10f, InteriorLayer, 3000f);
            l.spotAngle = 150f; l.innerSpotAngle = 90f;
        }
        Sign(ext, signs, "CHAPEL", new Vector3(x1 + 0.01f, 3.3f, zm), Vector3.right, 0.25f, mSignBlue, Paper);
        ext.Flush(); inn.Flush();
        Probe("Chapel", new Vector3(175, 1.7f, zm), new Vector3(175, 3.5f, zm), new Vector3(19.3f, 7f, 11.3f));
        DarkPocket("Chapel_BehindAltar", new Vector3(166f, 1.2f, 106f), new Vector3(1.6f, 2.4f, 3f), 0.2f);
    }

    // ------------------------------------------------------------------ segregation unit

    static void BuildSegregation(Transform parent)
    {
        const float x0 = 10, z0 = 150, x1 = 40, z1 = 162, h = 3.6f, t = 0.35f;
        var ext = new Kit(Child(parent, "Exterior"), false);
        var inn = new Kit(Child(parent, "Interior"), true);
        var lights = Child(parent, "Lights");
        var signs = Child(parent, "Signs");
        var hi = Ops();
        for (int i = 0; i < 6; i++) hi.Add(Op.Win(14.5f + 4 * i, 0.5f, 2.8f, 3.3f));
        Shell(ext, inn, mBrick, mBlockGrey, x0, z0, x1, z1, 0, h, t, hi, hi, Ops(), Ops(Op.Door(155.5f, 1.2f, 2.2f)));
        Slab(inn[mFloor], x0 + t, z0 + t, x1 - t, z1 - t, 0.05f, 0.2f);
        FlatRoof(ext, inn, x0, z0, x1, z1, h + 0.4f, t);

        // Short corridor between two rows of cells; solid steel doors with observation hatches.
        var doors = Ops();
        for (int i = 0; i < 6; i++) doors.Add(Op.Door(14.5f + 4 * i, 1.0f, 2.1f));
        var w = inn[mBlockGrey];
        Wall(w, null, x0 + t, 154.2f, x1 - t, 154.2f, 0, h - 0.05f, 0.2f, doors);
        var northDoors = Ops(); northDoors.AddRange(doors); northDoors.Add(Op.Door(38f, 1.0f, 2.1f));
        Wall(w, null, x0 + t, 156.8f, x1 - t, 156.8f, 0, h - 0.05f, 0.2f, northDoors);
        for (int i = 0; i <= 6; i++)
        {
            float x = 12.5f + 4 * i;
            w.Box(new Vector3(x, h / 2, (z0 + t + 154.1f) / 2), new Vector3(0.2f, h, 154.1f - z0 - t));
            w.Box(new Vector3(x, h / 2, (156.9f + z1 - t) / 2), new Vector3(0.2f, h, z1 - t - 156.9f));
        }
        int num = 1;
        foreach (var (zd, dir) in new[] { (154.08f, -1f), (156.92f, 1f) })
            for (int i = 0; i < 6; i++)
            {
                float x = 14.5f + 4 * i;
                inn[mDoorGreen].Box(new Vector3(x, 1.05f, zd), new Vector3(1.0f, 2.1f, 0.08f));
                inn[mBlack].Box(new Vector3(x, 1.5f, zd + dir * -0.045f), new Vector3(0.3f, 0.18f, 0.01f));
                inn[mSteelGrey].Box(new Vector3(x, 1.38f, zd + dir * -0.09f), new Vector3(0.34f, 0.03f, 0.1f));
                Sign(inn, signs, $"SEG-{num++:00}", new Vector3(x + 0.85f, 1.75f, zd + dir * -0.06f), new Vector3(0, 0, -dir), 0.07f, mSignWhite, Ink);
                float zc = dir < 0 ? (z0 + t + 154.1f) / 2 : (156.9f + z1 - t) / 2;
                inn[mConcrete].Box(new Vector3(x - 1.2f, 0.25f, zc), new Vector3(0.9f, 0.4f, 2.0f));
                inn[mStainless].Box(new Vector3(x + 1.4f, 0.3f, zc + dir * 1.2f), new Vector3(0.4f, 0.5f, 0.45f));
            }
        inn[mLaminate].Box(new Vector3(38.1f, 0.75f, 160.5f), new Vector3(1.6f, 0.04f, 0.8f));

        // Harsh, flat, cold light: closely spaced, no shadows, bouncing off pale walls.
        for (float x = 12f; x <= 38f; x += 3.25f)
            Fluoro(inn, lights, new Vector3(x, h - 0.2f, 155.5f), true, 5f, 20f, 6500f);
        Fluoro(inn, lights, new Vector3(38.1f, h - 0.2f, 159.3f), false, 4f, 9f, 6500f);

        Sign(ext, signs, "SEGREGATION UNIT", new Vector3(x1 + 0.01f, 2.75f, 155.5f), Vector3.right, 0.18f, mSignRed, Paper);
        Sign(inn, signs, "OBSERVE BEFORE OPENING", new Vector3(x1 - t - 0.08f, 2.3f, 155.5f), Vector3.left, 0.08f, mSignYellow, Ink);
        Sign(inn, signs, "NO SMOKING", new Vector3(x0 + t + 0.08f, 1.8f, 155.5f), Vector3.right, 0.1f, mSignWhite, Warning);
        ext.Flush(); inn.Flush();
        CoverBox("Segregation", "MealTrolley", mStainless, new Vector3(18.5f, 0.05f, 155.5f), new Vector3(1.1f, 1f, 0.6f), 0, true);
        Probe("Segregation", new Vector3(25, 1.7f, 155.5f), new Vector3(25, 1.8f, 156f), new Vector3(29.3f, 3.6f, 11.3f));
    }

    // ------------------------------------------------------------------ gatehouse

    static void BuildGatehouse(Transform parent)
    {
        const float x0 = 176, z0 = 2.5f, x1 = 184, z1 = 14, h = 4f, t = 0.3f;
        var ext = new Kit(Child(parent, "Exterior"), false);
        var inn = new Kit(Child(parent, "Interior"), true);
        var lights = Child(parent, "Lights");
        var signs = Child(parent, "Signs");
        Shell(ext, inn, mBrick, mBlockGrey, x0, z0, x1, z1, 0, h, t, null, Ops(Op.Door(180, 1.2f, 2.3f), Op.Win(182.5f, 1.2f, 1f, 2.4f)),
            Ops(Op.Win(10, 1.2f, 1f, 2.4f)), Ops(Op.Win(10, 1.2f, 1f, 2.4f)), "NWE");
        Wall(inn[mBlockGrey], null, x0 + t, z0 + 0.03f, x1 - t, z0 + 0.03f, 0, h, 0.06f, Ops(Op.Door(180, 1.2f, 2.4f)));
        Slab(inn[mFloor], x0 + t, z0, x1 - t, z1 - t, 0.05f, 0.2f);
        FlatRoof(ext, inn, x0, z0, x1, z1, h + 0.4f, t);
        Wall(inn[mBlockGrey], null, x0 + t, 7f, x1 - t, 7f, 0, h - 0.05f, 0.2f, Ops(Op.Door(180, 1.0f, 2.2f)));
        inn[mLaminate].Box(new Vector3(178f, 0.55f, 10f), new Vector3(1.6f, 1.1f, 0.7f));
        inn[mSteelGrey].Box(new Vector3(182.3f, 0.75f, 10.5f), new Vector3(1.0f, 1.5f, 2.2f));        // x-ray scanner
        for (int i = 0; i < 4; i++) inn[mDoorGreen].Box(new Vector3(176.6f, 0.95f, 3.4f + 0.55f * i), new Vector3(0.5f, 1.9f, 0.5f));   // lockers
        Fluoro(inn, lights, new Vector3(180, h - 0.2f, 4.7f), true, 4f, 7f);
        Fluoro(inn, lights, new Vector3(180, h - 0.2f, 10.5f), true, 4f, 7f);
        Sign(ext, signs, "STAFF & VISITS", new Vector3(180, 2.85f, z1 + 0.01f), Vector3.forward, 0.16f, mSignBlue, Paper);
        Sign(ext, signs, "HMP BLACKRIDGE", new Vector3(170, 4.4f, -0.01f), Vector3.back, 0.7f, mSignBlue, Paper);
        ext.Flush(); inn.Flush();
    }
}
