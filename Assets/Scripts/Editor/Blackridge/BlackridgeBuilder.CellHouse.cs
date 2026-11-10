using UnityEngine;
using UnityEngine.Rendering;
using MB = CellBlockBuilder.MB;

public static partial class BlackridgeBuilder
{
    // Main cell house: x 50..170, z 10..35. Atrium z 16.5..28.5, open to the nave roof at 17.4.
    // Each wing (south z 10..16.5, north mirrored about z 22.5): exterior wall 0.5, pipe chase 1.85,
    // cell back wall 0.4, cells 3.5 deep, front wall 0.25. Levels every 3.2 m; cells 2.8 m tall.
    const float CH_X0 = 50f, CH_X1 = 170f, CH_Z0 = 10f, CH_Z1 = 35f, CH_Level = 3.2f, CH_CellH = 2.8f;
    const float AtS = 16.5f, AtN = 28.5f, WingRoof = 13.2f, NaveRoof = 17.4f;
    const float CellPitch = 2.75f, StairRun = 4.6f, StairLanding = 1.2f;
    static readonly float[] RunStart = { 66f, 126.5f };
    static readonly float[] StairX = { 62.5f, 148.5f };
    static readonly string[] Wing = { "A", "B" };

    static float CellCentreX(int run, int k) => RunStart[run] + CellPitch * k + 1.5f;
    /// <summary>Mirror a south-wing z onto the north wing.</summary>
    static float Mz(float z, int side) => side == 0 ? z : 45f - z;
    static Vector3 IntoAtrium(int side) => side == 0 ? Vector3.forward : Vector3.back;

    static void BuildCellHouse(Transform parent)
    {
        var ext = new Kit(Child(parent, "Exterior"), false);
        var inn = new Kit(Child(parent, "Interior"), true);
        var cells = new Kit(Child(parent, "Cells"), true);
        var lights = Child(parent, "Lights");
        var signs = Child(parent, "Signs");

        CellHouseEnvelope(ext, inn);
        Slab(inn[mFloor], CH_X0 + 0.5f, CH_Z0 + 0.5f, CH_X1 - 0.5f, CH_Z1 - 0.5f, 0.05f, 0.2f, TunnelHoleCellHouse);
        // The stair arrives at the south end of the hole, against the cells' back wall: step off sideways through
        // the 1.2 m left open at the head of each long side (the flight is within 0.75 m of the floor there).
        var th = TunnelHoleCellHouse;
        Railing(inn[mSteelYellow], new Vector3(th.xMin, 0.05f, th.yMin + 1.2f), new Vector3(th.xMin, 0.05f, th.yMax));
        Railing(inn[mSteelYellow], new Vector3(th.xMax, 0.05f, th.yMin + 1.2f), new Vector3(th.xMax, 0.05f, th.yMax));
        Railing(inn[mSteelYellow], new Vector3(th.xMin, 0.05f, th.yMax), new Vector3(th.xMax, 0.05f, th.yMax));
        Sign(inn, Child(parent, "TunnelSign"), "SERVICE TUNNEL", new Vector3(121.4f, 2.2f, 12.77f), Vector3.forward, 0.12f, mSignYellow, Ink);

        for (int side = 0; side < 2; side++)
            for (int L = 0; L < 4; L++)
                CellWingLevel(inn, cells, signs, side, L);

        AtriumSteelwork(inn);
        DayRoomAndShowers(inn, lights, signs);
        GuardStation(inn, lights, signs);
        CellHouseLights(inn, lights);
        DaylightBeams(Child(parent, "DaylightBeams"));

        Sign(inn, signs, "A WING", new Vector3(CH_X0 + 0.58f, 6.2f, 22.5f), Vector3.right, 0.55f, mSignBlue, Paper);
        Sign(inn, signs, "B WING", new Vector3(CH_X1 - 0.58f, 6.2f, 22.5f), Vector3.left, 0.55f, mSignBlue, Paper);
        Sign(ext, signs, "A WING  -  B WING", new Vector3(57f, 3.1f, CH_Z1 + 0.01f), Vector3.forward, 0.32f, mSignBlue, Paper);

        ext.Flush(); inn.Flush(); cells.Flush();

        for (int i = 0; i < 6; i++)
        {
            float x = 60 + 20 * i;
            Probe($"CellHouse_{i}", new Vector3(x, 1.7f, 22.5f), new Vector3(x, 8.7f, 22.5f), new Vector3(20, 17.4f, 24));
        }

        // Atrium cover: carts and trolleys on the ground floor, by the day room and the stair feet.
        LaundryCart("CellHouseAtrium", new Vector3(70, 0.05f, 21), 0, true);
        LaundryCart("CellHouseAtrium", new Vector3(140, 0.05f, 24), 90, true);
        foreach (var p in new[] { new Vector3(86, 0.05f, 21.2f), new Vector3(132, 0.05f, 23.8f) })
        {
            var trolley = new MB();
            trolley.Box(new Vector3(0, 0.5f, 0), new Vector3(1.4f, 0.9f, 0.6f));
            trolley.Box(new Vector3(0.75f, 0.95f, 0), new Vector3(0.05f, 0.05f, 0.6f));
            CoverParts("CellHouseAtrium", "FoodTrolley", p, 0, true, new Vector3(1.4f, 1f, 0.6f), (mStainless, trolley));
        }
        CoverBox("CellHouseAtrium", "Bin", mBinGrey, new Vector3(63.5f, 0.05f, 22.5f), new Vector3(0.6f, 1f, 0.6f), 0, true);

        // Dark pockets: under the four staircases, the two pipe chases and the central store.
        for (int run = 0; run < 2; run++)
            for (int side = 0; side < 2; side++)
                DarkPocket($"CellHouse_UnderStairs_{Wing[run]}_{(side == 0 ? "S" : "N")}",
                    new Vector3(StairX[run] + StairRun / 2, 0.9f, Mz(18.9f, side)), new Vector3(StairRun, 1.8f, 1.2f), 0.12f);
        DarkPocket("CellHouse_PipeChase_S", new Vector3(110, 6.4f, Mz(11.45f, 0)), new Vector3(118, 12.8f, 1.8f), 0.08f);
        DarkPocket("CellHouse_PipeChase_N", new Vector3(110, 6.4f, Mz(11.45f, 1)), new Vector3(118, 12.8f, 1.8f), 0.08f);
        DarkPocket("CellHouse_CentralStore", new Vector3(106.4f, 1.2f, 14.5f), new Vector3(24, 2.4f, 3.4f), 0.12f);
    }

    static void CellHouseEnvelope(Kit ext, Kit inn)
    {
        // Long walls, one band per level, with a slit window for every cell.
        for (int side = 0; side < 2; side++)
            for (int L = 0; L < 4; L++)
            {
                var ops = Ops();
                for (int run = 0; run < 2; run++)
                    for (int k = 0; k < 10; k++)
                        ops.Add(Op.Win(CellCentreX(run, k), 0.18f, 1.2f, 2.3f));
                if (side == 1 && L == 0) { ops.Add(Op.Door(110, 2.4f, 2.6f)); ops.Add(Op.Door(57, 1.8f, 2.4f)); }
                float zw = Mz(CH_Z0 + 0.25f, side), zl = Mz(CH_Z0 + 0.53f, side);
                Wall(ext[mBrick], ext[mGlass], CH_X0, zw, CH_X1, zw, L * CH_Level, CH_Level, 0.5f, ops);
                Wall(inn[mBlockCream], null, CH_X0 + 0.5f, zl, CH_X1 - 0.5f, zl, L * CH_Level, CH_Level, 0.06f, ops);
            }
        // End walls and the nave gables.
        Wall(ext[mBrick], null, CH_X0 + 0.25f, CH_Z0, CH_X0 + 0.25f, CH_Z1, 0, WingRoof, 0.5f);
        Wall(ext[mBrick], null, CH_X1 - 0.25f, CH_Z0, CH_X1 - 0.25f, CH_Z1, 0, WingRoof, 0.5f, Ops(Op.Door(31, 1.2f, 2.2f)));
        Wall(inn[mBlockCream], null, CH_X0 + 0.53f, CH_Z0 + 0.5f, CH_X0 + 0.53f, CH_Z1 - 0.5f, 0, WingRoof - 0.4f, 0.06f);
        Wall(inn[mBlockCream], null, CH_X1 - 0.53f, CH_Z0 + 0.5f, CH_X1 - 0.53f, CH_Z1 - 0.5f, 0, WingRoof - 0.4f, 0.06f, Ops(Op.Door(31, 1.2f, 2.2f)));
        foreach (float x in new[] { CH_X0 + 0.25f, CH_X1 - 0.25f })
            ext[mBrick].Box(new Vector3(x, (WingRoof + NaveRoof) / 2, 22.5f), new Vector3(0.5f, NaveRoof - WingRoof, 13f));
        foreach (float x in new[] { CH_X0 + 0.53f, CH_X1 - 0.53f })
            inn[mBlockCream].Box(new Vector3(x, (12.8f + 17f) / 2, 22.5f), new Vector3(0.06f, 17f - 12.8f, 12f));

        // Clerestory: the nave walls rise above the wing roofs with tall windows on both sides.
        var clere = Ops();
        for (int k = 0; k < 29; k++) clere.Add(Op.Win(54 + 4 * k, 2.4f, 0.7f, 3.5f));
        foreach (int side in new[] { 0, 1 })
        {
            float ze = Mz(16.15f, side), zi = Mz(16.4f, side);
            Wall(ext[mBrick], ext[mGlass], CH_X0, ze, CH_X1, ze, 12.8f, NaveRoof - 12.8f, 0.3f, clere);
            Wall(inn[mBlockCream], null, CH_X0 + 0.5f, zi, CH_X1 - 0.5f, zi, 12.8f, 4.2f, 0.2f, clere);
        }

        // Roofs, ceilings and parapets.
        foreach (int side in new[] { 0, 1 })
        {
            float z0 = Mz(CH_Z0, side), z1 = Mz(16.3f, side);
            ext[mRoof].Box(new Vector3(110, 13.0f, (z0 + z1) / 2), new Vector3(120, 0.4f, Mathf.Abs(z1 - z0)));
            ext[mBrick].Box(new Vector3(110, 13.6f, Mz(CH_Z0 + 0.15f, side)), new Vector3(120, 0.8f, 0.3f));
        }
        ext[mRoof].Box(new Vector3(110, NaveRoof - 0.2f, 22.5f), new Vector3(120, 0.4f, 13f));
        inn[mBlockGrey].Box(new Vector3(110, 16.97f, 22.5f), new Vector3(119, 0.05f, 12f));
    }

    static void CellWingLevel(Kit inn, Kit cells, Transform signs, int side, int L)
    {
        float y = L * CH_Level;
        var block = inn[mBlockCream];
        var into = IntoAtrium(side);

        // Floor slab above this level (cells, back and front walls; at the top it also roofs the chase).
        float zA = Mz(L == 3 ? CH_Z0 + 0.5f : 12.35f, side), zB = Mz(AtS, side);
        Slab(inn[mFloor], CH_X0 + 0.5f, Mathf.Min(zA, zB), CH_X1 - 0.5f, Mathf.Max(zA, zB), y + CH_Level, 0.4f);

        // Front wall on the atrium: cell doors plus the rooms in the non-cell zones.
        var front = Ops();
        for (int run = 0; run < 2; run++)
            for (int k = 0; k < 10; k++) front.Add(Op.Door(CellCentreX(run, k), 0.9f, 2.1f));
        var closedDoors = new System.Collections.Generic.List<float>();
        if (L == 0)
        {
            front.Add(Op.Door(58.125f, 15.25f, CH_CellH));            // day room alcove
            front.Add(Op.Door(161.9f, 15.3f, CH_CellH));              // shower block takes the whole east end
            if (side == 0)
            {
                front.Add(Op.Door(100, 1.2f, 2.2f)); front.Add(Op.Door(124.5f, 1.2f, 2.2f));
                // The tunnel stair passes under this wall: a 0.6 m header over the hole clears heads going up or down.
                front.Add(Op.Win(TunnelHoleCellHouse.center.x, TunnelHoleCellHouse.width, 0f, 0.6f, false));
            }
            else { front.Add(Op.Door(100, 1.2f, 2.2f)); front.Add(Op.Door(110, 2.4f, 2.6f)); front.Add(Op.Door(120, 1.2f, 2.2f)); }
        }
        else
        {
            foreach (float x in new[] { 58f, 100f, 118f, 160f }) { front.Add(Op.Door(x, 1.2f, 2.2f)); closedDoors.Add(x); }
        }
        float zf = Mz(16.375f, side);
        Wall(block, null, CH_X0 + 0.5f, zf, CH_X1 - 0.5f, zf, y, CH_CellH, 0.25f, front);
        foreach (float x in closedDoors) inn[mDoorGreen].Box(new Vector3(x, y + 1.1f, zf + into.z * 0.14f), new Vector3(1.15f, 2.2f, 0.05f));

        // Back wall between the cells and the pipe chase: slit windows, chase doors at ground level.
        var back = Ops();
        for (int run = 0; run < 2; run++)
            for (int k = 0; k < 10; k++) back.Add(Op.Win(CellCentreX(run, k), 0.18f, 1.2f, 2.3f, false));
        if (L == 0) { back.Add(Op.Door(96, 1f, 2.2f)); back.Add(Op.Door(64.5f, 1f, 2.2f)); if (side == 1) back.Add(Op.Door(110, 2.4f, 2.6f)); }
        float zb = Mz(12.55f, side);
        Wall(block, null, CH_X0 + 0.5f, zb, CH_X1 - 0.5f, zb, y, CH_CellH, 0.4f, back);

        // Partitions between cells.
        float zc0 = Mz(12.75f, side), zc1 = Mz(16.25f, side), zcm = (zc0 + zc1) / 2;
        for (int run = 0; run < 2; run++)
            for (int k = 0; k <= 10; k++)
                block.Box(new Vector3(RunStart[run] + CellPitch * k + 0.125f, y + CH_CellH / 2, zcm), new Vector3(0.25f, CH_CellH, 3.5f));

        if (L == 0)
        {
            if (side == 0) block.Box(new Vector3(119, CH_CellH / 2, zcm), new Vector3(0.2f, CH_CellH, 3.5f));   // store | service room
            else
            {
                // Corridor through the north wing to the admin block, crossing the chase.
                foreach (float x in new[] { 107.7f, 112.3f })
                    block.Box(new Vector3(x, CH_CellH / 2, (28.75f + 34.44f) / 2), new Vector3(0.2f, CH_CellH, 34.44f - 28.75f));
            }
        }

        // Pipe chase: grating floor at each upper level, ladders at the centre, a hatch gap for them.
        float zch = Mz(11.45f, side);
        if (L > 0)
        {
            inn[mSteelGrey].Box(new Vector3((CH_X0 + 0.56f + 99.4f) / 2, y - 0.03f, zch), new Vector3(99.4f - CH_X0 - 0.56f, 0.06f, 1.78f));
            inn[mSteelGrey].Box(new Vector3((100.6f + CH_X1 - 0.56f) / 2, y - 0.03f, zch), new Vector3(CH_X1 - 0.56f - 100.6f, 0.06f, 1.78f));
        }
        if (L < 3) Ladder(inn[mSteelGrey], new Vector3(100, y, Mz(12.34f, side)), -into, CH_Level - 0.6f);

        // Cells.
        for (int run = 0; run < 2; run++)
            for (int k = 0; k < 10; k++)
            {
                float cx = CellCentreX(run, k);
                CellFurniture(cells, cx, y + 0.05f, side);
                bool shotCell = side == 1 && L == 1 && run == 0 && k == 4;
                bool open = !shotCell && (k + L + side) % 3 == 0;
                CellDoor(cells[mSteelYellow], cx, y, side, open);
                int num = side == 0 ? k + 1 : k + 11;
                Sign(inn, signs, $"{Wing[run]}{L + 1}-{num:00}", new Vector3(cx + 0.78f, y + 1.75f, Mz(AtS, side) + into.z * 0.005f), into, 0.07f, mSignWhite, Ink);
            }

        if (L > 0)
        {
            Sign(inn, signs, $"LANDING {L + 1}", new Vector3(104f, y + 2.45f, Mz(AtS, side) + into.z * 0.005f), into, 0.14f, mSignYellow, Ink);
            Sign(inn, signs, "NO SMOKING", new Vector3(114.5f, y + 2.45f, Mz(AtS, side) + into.z * 0.005f), into, 0.12f, mSignWhite, Warning);
        }
    }

    static void CellFurniture(Kit k, float cx, float y, int side)
    {
        float front = Mz(16.25f, side), dz = side == 0 ? -1f : 1f;
        Vector3 P(float lx, float ly, float lz) => new Vector3(cx + lx, y + ly, front + dz * lz);
        var st = k[mSteelGrey];
        foreach (float by in new[] { 0.45f, 1.6f })
        {
            st.Box(P(-0.85f, by, 2.25f), new Vector3(0.8f, 0.06f, 2.0f));
            k[mMattress].Box(P(-0.85f, by + 0.08f, 2.25f), new Vector3(0.74f, 0.1f, 1.94f));
        }
        foreach (float px in new[] { -1.22f, -0.48f })
            foreach (float pz in new[] { 1.27f, 3.23f })
                st.Box(P(px, 0.95f, pz), new Vector3(0.05f, 1.9f, 0.05f));
        var ss = k[mStainless];
        ss.Box(P(1.0f, 0.5f, 3.24f), new Vector3(0.45f, 1.0f, 0.46f));       // toilet/sink combo unit
        ss.Box(P(1.0f, 0.22f, 2.85f), new Vector3(0.38f, 0.44f, 0.36f));     // pan
        ss.Box(P(1.0f, 0.98f, 3.0f), new Vector3(0.4f, 0.06f, 0.3f));        // basin lip
        st.Box(P(1.0f, 0.75f, 1.6f), new Vector3(0.48f, 0.04f, 1.1f));       // desk, bolted to the wall
        st.Box(P(1.22f, 0.5f, 1.6f), new Vector3(0.04f, 0.5f, 0.9f));
        st.Cyl(P(0.62f, 0f, 1.6f), P(0.62f, 0.44f, 1.6f), 0.04f, 4, false);  // stool, bolted to the floor
        st.Cyl(P(0.62f, 0.42f, 1.6f), P(0.62f, 0.47f, 1.6f), 0.17f, 8);
        k[mDoorGreen].Box(P(-0.85f, 0.2f, 0.82f), new Vector3(0.7f, 0.4f, 0.4f));   // footlocker
    }

    static void CellDoor(MB y, float cx, float floor, int side, bool open)
    {
        float z = Mz(16.56f, side);
        float x = cx + (open ? 0.86f : 0f);
        y.Box(new Vector3(x, floor + 0.08f, z), new Vector3(0.96f, 0.08f, 0.05f));
        y.Box(new Vector3(x, floor + 2.08f, z), new Vector3(0.96f, 0.08f, 0.05f));
        y.Box(new Vector3(x, floor + 1.1f, z), new Vector3(0.96f, 0.07f, 0.04f));
        y.Box(new Vector3(x - 0.46f, floor + 1.08f, z), new Vector3(0.05f, 2.04f, 0.05f));
        y.Box(new Vector3(x + 0.46f, floor + 1.08f, z), new Vector3(0.05f, 2.04f, 0.05f));
        for (int i = 0; i < 7; i++)
        {
            float bx = x - 0.36f + 0.12f * i;
            y.Cyl(new Vector3(bx, floor + 0.12f, z), new Vector3(bx, floor + 2.04f, z), 0.013f, 4, false);
        }
        y.Box(new Vector3(cx + 0.43f, floor + 2.2f, z + (side == 0 ? 0.02f : -0.02f)), new Vector3(1.9f, 0.08f, 0.08f));   // sliding track
    }

    static void AtriumSteelwork(Kit inn)
    {
        var yel = inn[mSteelYellow];
        for (int L = 1; L <= 3; L++)
        {
            float y = L * CH_Level;
            foreach (int side in new[] { 0, 1 })
                yel.Box(new Vector3(110, y - 0.075f, Mz(17.4f, side)), new Vector3(119, 0.15f, 1.8f));
            yel.Box(new Vector3(51.4f, y - 0.075f, 22.5f), new Vector3(1.8f, 0.15f, 8.4f));       // west end walk
            if (L >= 2) yel.Box(new Vector3(168.6f, y - 0.075f, 22.5f), new Vector3(1.8f, 0.15f, 8.4f));
            yel.Box(new Vector3(109.5f, y - 0.075f, 22.5f), new Vector3(1.8f, 0.15f, 8.4f));      // central cross-bridge

            float xEnd = L == 1 ? 155.1f : 167.7f;
            foreach (int side in new[] { 0, 1 })
            {
                float z = Mz(18.3f, side);
                var gaps = new System.Collections.Generic.List<Vector2> { new Vector2(108.6f, 110.4f) };
                // Openings onto the stair landings: below each flight's foot (levels 1-2) and past its head.
                foreach (float sx in StairX)
                {
                    if (L <= 2) gaps.Add(new Vector2(sx - StairLanding, sx));
                    gaps.Add(new Vector2(sx + StairRun, sx + StairRun + StairLanding));
                }
                RailRun(yel, new Vector3(52.3f, y, z), new Vector3(xEnd, y, z), gaps.ToArray());
            }
            Railing(yel, new Vector3(108.6f, y, 18.3f), new Vector3(108.6f, y, 26.7f));
            Railing(yel, new Vector3(110.4f, y, 18.3f), new Vector3(110.4f, y, 26.7f));
            Railing(yel, new Vector3(52.3f, y, 18.3f), new Vector3(52.3f, y, 26.7f));
            Railing(yel, new Vector3(xEnd, y, 18.3f), new Vector3(xEnd, y, 26.7f));
        }

        // Columns under the gantry edges (also the cover in the atrium).
        // Columns that would stand in a landing opening are moved just clear of it.
        for (float x = 56; x < 154; x += 6)
        {
            float cx = x;
            foreach (float sx in StairX)
                foreach (var (a, b) in new[] { (sx - StairLanding, sx), (sx + StairRun, sx + StairRun + StairLanding) })
                    if (cx > a - 0.3f && cx < b + 0.3f) cx = cx < (a + b) / 2 ? a - 0.3f : b + 0.3f;
            foreach (int side in new[] { 0, 1 })
                yel.Box(new Vector3(cx, 4.8f, Mz(18.2f, side)), new Vector3(0.22f, 9.6f, 0.22f));
        }

        // Stairs: two per end, inboard of the gantries, a straight flight per level stacked above each other.
        // Each flight runs between flat landings in its own lane (a bottom landing on levels 1-2; the ground
        // floor at level 0) and the gantry is reached through the railing opening beside each landing.
        // Handrails on both sides; the player walks an invisible ramp (see Flight).
        foreach (float sx in StairX)
            foreach (int side in new[] { 0, 1 })
            {
                float lane = Mz(18.9f, side), inner = Mz(18.3f, side), outer = Mz(19.5f, side), head = sx + StairRun;
                void Landing(float x0, float y, float endX)
                {
                    yel.Box(new Vector3(x0 + StairLanding / 2, y - 0.075f, lane), new Vector3(StairLanding, 0.15f, 1.2f));
                    Railing(yel, new Vector3(x0, y, outer), new Vector3(x0 + StairLanding, y, outer));
                    Railing(yel, new Vector3(endX, y, inner), new Vector3(endX, y, outer));
                }
                for (int L = 0; L < 3; L++)
                {
                    float y = L * CH_Level + (L == 0 ? 0.05f : 0f), y1 = (L + 1) * CH_Level;
                    Flight(inn, mSteelYellow, new Vector3(sx, y, lane), Vector3.right, 1.2f, y1 - y, 18, StairRun / 18, false, stringers: true);
                    Railing(yel, new Vector3(sx, y, outer), new Vector3(head, y1, outer));
                    Railing(yel, new Vector3(sx, y, inner), new Vector3(head, y1, inner));
                    Landing(head, y1, head + StairLanding);
                    if (L >= 1) Landing(sx - StairLanding, y, sx - StairLanding);
                }
            }

        // Safety netting at first-floor level across the well, between the stairs.
        NetAcross(inn[mNet], 68f, 147.5f, 19.6f, 25.4f, CH_Level - 0.15f, 0.25f);   // clears the guard station roof
        foreach (float z in new[] { 19.6f, 25.4f })
            inn[mSteelGrey].Cyl(new Vector3(68, CH_Level - 0.15f, z), new Vector3(147.5f, CH_Level - 0.15f, z), 0.015f, 6);
    }

    /// <summary>Net spanning x0..x1 (long) and z0..z1 (short), sagging across z.</summary>
    static void NetAcross(MB mb, float x0, float x1, float z0, float z1, float y, float sag)
    {
        int nx = Mathf.CeilToInt((x1 - x0) / 0.5f), nz = Mathf.CeilToInt((z1 - z0) / 0.25f);
        Vector3 P(int i, int j)
        {
            float x = Mathf.Lerp(x0, x1, i / (float)nx), z = Mathf.Lerp(z0, z1, j / (float)nz);
            float u = 2 * (z - z0) / (z1 - z0) - 1;
            float bay = Mathf.Sin(Mathf.PI * (x - x0) / 6f);
            return new Vector3(x, y - sag * (1 - u * u) - 0.06f * bay * bay, z);
        }
        for (int i = 0; i < nx; i++)
            for (int j = 0; j < nz; j++)
            {
                Vector3 a = P(i, j), b = P(i + 1, j), c = P(i + 1, j + 1), d = P(i, j + 1);
                mb.Quad(a, b, c, d, Vector3.up, new Vector2(a.x, a.z) * 10, new Vector2(b.x, b.z) * 10, new Vector2(c.x, c.z) * 10, new Vector2(d.x, d.z) * 10);
            }
    }

    static void DayRoomAndShowers(Kit inn, Transform lights, Transform signs)
    {
        // Day room (west end, ground floor): bolted tables and benches, caged TV, payphone bank.
        foreach (var (x, z) in new[] { (53.5f, 20f), (53.5f, 25f), (58.5f, 20f), (58.5f, 25f) })
        {
            var st = inn[mStainless];
            st.Box(new Vector3(x, 0.78f, z), new Vector3(2.0f, 0.05f, 0.8f));
            foreach (float dz in new[] { -0.7f, 0.7f }) inn[mSteelGrey].Box(new Vector3(x, 0.48f, z + dz), new Vector3(2.0f, 0.05f, 0.32f));
            foreach (float dx in new[] { -0.7f, 0.7f })
            {
                inn[mSteelGrey].Box(new Vector3(x + dx, 0.39f, z), new Vector3(0.1f, 0.74f, 0.1f));
                inn[mSteelGrey].Box(new Vector3(x + dx, 0.45f, z), new Vector3(0.06f, 0.05f, 1.5f));
            }
        }
        float tvx = CH_X0 + 0.62f;
        inn[mBlack].Box(new Vector3(tvx + 0.06f, 2.3f, 22.5f), new Vector3(0.12f, 0.62f, 1.05f));
        inn[mScreen].Box(new Vector3(tvx + 0.125f, 2.3f, 22.5f), new Vector3(0.01f, 0.52f, 0.92f));
        var grille = inn[mSteelGrey];
        grille.Box(new Vector3(tvx + 0.3f, 1.94f, 22.5f), new Vector3(0.6f, 0.05f, 1.3f));
        for (float z = 21.9f; z <= 23.11f; z += 0.1f) grille.Cyl(new Vector3(tvx + 0.6f, 1.94f, z), new Vector3(tvx + 0.6f, 2.7f, z), 0.01f, 4, false);
        grille.Box(new Vector3(tvx + 0.3f, 2.7f, 22.5f), new Vector3(0.6f, 0.05f, 1.3f));
        Sign(inn, signs, "NO SMOKING", new Vector3(CH_X0 + 0.58f, 3.05f, 22.5f), Vector3.right, 0.14f, mSignWhite, Warning);

        for (int i = 0; i < 4; i++)
        {
            float x = 52.5f + 1.3f * i, zw = 12.75f + 0.01f;
            inn[mSteelGrey].Box(new Vector3(x, 1.5f, zw + 0.18f), new Vector3(0.7f, 0.85f, 0.36f));    // hood
            inn[mBlack].Box(new Vector3(x, 1.45f, zw + 0.08f), new Vector3(0.25f, 0.45f, 0.12f));      // handset unit
        }
        Sign(inn, signs, "PHONES", new Vector3(54.5f, 2.3f, 12.77f), Vector3.forward, 0.12f, mSignBlue, Paper);
        inn[mBoard].Box(new Vector3(56, 1.6f, 32.23f), new Vector3(3f, 1.1f, 0.03f));                // notice board
        foreach (float x in new[] { 52.5f, 59.5f })
        {
            Fluoro(inn, lights, new Vector3(x - 0.5f, 2.72f, 14.5f), true);
            Fluoro(inn, lights, new Vector3(x - 0.5f, 2.72f, 30.5f), true);
        }

        // Shower block (east end, ground floor): open tiled stalls, drain channels, no doors.
        float sx0 = 155.25f, sx1 = CH_X1 - 0.56f;
        inn[mTile].Box(new Vector3((sx0 + sx1) / 2, 0.06f, 22.5f), new Vector3(sx1 - sx0, 0.03f, 32.25f - 12.75f));
        Wall(inn[mTile], null, 155.15f, 12.75f, 155.15f, 32.25f, 0, 2.95f, 0.2f, Ops(Op.Door(22.5f, 4f, 2.6f)));
        inn[mBlockGrey].Box(new Vector3((sx0 + sx1) / 2, 3.07f, 22.5f), new Vector3(sx1 - sx0, 0.25f, 12f));
        foreach (int side in new[] { 0, 1 })
        {
            float zw = Mz(12.75f, side), dz = side == 0 ? 1 : -1;
            inn[mTile].Box(new Vector3((sx0 + sx1) / 2, 1.4f, zw + dz * 0.03f), new Vector3(sx1 - sx0, 2.8f, 0.04f));
            for (float x = 156.2f; x < sx1; x += 1.05f)
            {
                inn[mTile].Box(new Vector3(x, 1.0f, zw + dz * 0.65f), new Vector3(0.08f, 2.0f, 1.2f));
                inn[mStainless].Cyl(new Vector3(x + 0.52f, 2.15f, zw + dz * 0.05f), new Vector3(x + 0.52f, 2.15f, zw + dz * 0.3f), 0.02f, 6);
                inn[mStainless].Cyl(new Vector3(x + 0.52f, 2.1f, zw + dz * 0.3f), new Vector3(x + 0.52f, 2.15f, zw + dz * 0.3f), 0.07f, 8);
            }
            inn[mBlack].Box(new Vector3((sx0 + sx1) / 2, 0.075f, zw + dz * 1.5f), new Vector3(sx1 - sx0, 0.01f, 0.18f));   // drain channel
            Fluoro(inn, lights, new Vector3(162f, 2.75f, zw + dz * 1.6f), true, 5.5f, 9f);
        }
        inn[mStainless].Box(new Vector3(162, 0.45f, 22.5f), new Vector3(8f, 0.06f, 0.5f));
        Sign(inn, signs, "SHOWERS", new Vector3(155.03f, 2.75f, 22.5f), Vector3.left, 0.16f, mSignBlue, Paper);
        Sign(inn, signs, "NO SMOKING", new Vector3(155.03f, 1.9f, 25.4f), Vector3.left, 0.1f, mSignWhite, Warning);
    }

    static void GuardStation(Kit inn, Transform lights, Transform signs)
    {
        float x0 = 106, x1 = 114, z0 = 20.5f, z1 = 24.5f, y = 0.05f;
        var b = inn[mBlockGrey];
        Wall(b, null, x0, z0, x1, z0, y, 1.0f, 0.2f);
        Wall(b, null, x0, z1, x1, z1, y, 1.0f, 0.2f);
        Wall(b, null, x1, z0, x1, z1, y, 1.0f, 0.2f);
        Wall(b, null, x0, z0, x0, z1, y, 1.0f, 0.2f, Ops(Op.Door(22.5f, 1.1f, 1.0f)));
        var g = inn[mGlass]; var f = inn[mSteelGrey];
        g.Box(new Vector3(110, y + 1.75f, z0), new Vector3(8, 1.5f, 0.03f));
        g.Box(new Vector3(110, y + 1.75f, z1), new Vector3(8, 1.5f, 0.03f));
        g.Box(new Vector3(x1, y + 1.75f, 22.5f), new Vector3(0.03f, 1.5f, 4f));
        g.Box(new Vector3(x0, y + 1.75f, 21.2f), new Vector3(0.03f, 1.5f, 1.4f));
        g.Box(new Vector3(x0, y + 1.75f, 23.8f), new Vector3(0.03f, 1.5f, 1.4f));
        foreach (var px in new[] { x0, 108f, 110f, 112f, x1 })
            foreach (var pz in new[] { z0, z1 })
                f.Box(new Vector3(px, y + 1.75f, pz), new Vector3(0.08f, 1.5f, 0.08f));
        f.Box(new Vector3(110, y + 2.6f, 22.5f), new Vector3(8.3f, 0.2f, 4.3f));
        inn[mLaminate].Box(new Vector3(113.4f, y + 0.75f, 22.5f), new Vector3(0.8f, 0.05f, 3.6f));
        for (int i = 0; i < 4; i++)
        {
            inn[mBlack].Box(new Vector3(113.6f, y + 1.1f, 21.3f + 0.8f * i), new Vector3(0.3f, 0.45f, 0.6f));
            inn[mScreen].Box(new Vector3(113.44f, y + 1.1f, 21.3f + 0.8f * i), new Vector3(0.01f, 0.38f, 0.52f));
        }
        Fluoro(inn, lights, new Vector3(110, y + 2.45f, 22.5f), true, 4f, 6f);
        Sign(inn, signs, "NO SMOKING", new Vector3(x0 - 0.12f, y + 0.6f, 21.2f), Vector3.left, 0.1f, mSignWhite, Warning);
        Sign(inn, signs, "OFFICERS ONLY", new Vector3(x0 - 0.12f, y + 0.6f, 23.8f), Vector3.left, 0.1f, mSignYellow, Ink);
    }

    static void CellHouseLights(Kit inn, Transform lights)
    {
        // Fluorescents every 6 m along the atrium at every level, alternating sides, under the gantry
        // above (or on the nave wall at the top level). The gaps between them stay noticeably darker.
        for (int L = 0; L < 4; L++)
            for (int k = 0; k < 20; k++)
            {
                float x = 53 + 6 * k;
                int side = (k + L) % 2;
                float y = L == 0 ? 2.88f : L < 3 ? (L + 1) * CH_Level - 0.22f : 12.3f;
                float z = L < 3 ? Mz(17.4f, side) : Mz(16.75f, side);
                Fluoro(inn, lights, new Vector3(x, y, z), true, 5.5f, 10f);
            }

        // High-bay pendants under the nave roof: the only atrium lights with shadows.
        for (int k = 0; k < 10; k++)
        {
            float x = 56 + 12 * k;
            inn[mSteelGrey].Cyl(new Vector3(x, 16.95f, 22.5f), new Vector3(x, 16.3f, 22.5f), 0.02f, 4, false);
            inn[mSteelGrey].Cyl(new Vector3(x, 16.3f, 22.5f), new Vector3(x, 16.0f, 22.5f), 0.35f, 10);
            inn[mTube].Cyl(new Vector3(x, 15.98f, 22.5f), new Vector3(x, 16.0f, 22.5f), 0.3f, 10);
            var l = MakeLight(lights, "HighBay", LightType.Spot, new Vector3(x, 15.95f, 22.5f), Quaternion.Euler(90, 0, 0), 230f, 21f, InteriorLayer, 5000f);
            l.spotAngle = 78f; l.innerSpotAngle = 40f;
            Shadowed(l);
        }

        // Pipe chases: a couple of dim bulbs each, long dark stretches between.
        foreach (var (x, y, side) in new[] { (75f, 2.5f, 0), (140f, 8.9f, 0), (75f, 8.9f, 1), (140f, 2.5f, 1) })
            CagedBulb(inn, lights, new Vector3(x, y, Mz(11.45f, side)), 6f, 0.9f);

        // Ground-floor rooms in the central zone.
        Fluoro(inn, lights, new Vector3(122.5f, 2.7f, 14.5f), true, 4f, 6f);      // tunnel stair room
        Fluoro(inn, lights, new Vector3(100f, 2.7f, 30.5f), true, 4f, 6f);        // officers' room
        Fluoro(inn, lights, new Vector3(110f, 2.7f, 32f), false, 4f, 6f);         // corridor to admin
    }

    /// <summary>Fake volumetric daylight through the south clerestory windows, crossing the atrium.</summary>
    static void DaylightBeams(Transform parent)
    {
        var dir = sun.transform.forward;
        var flat = new Vector3(dir.x, 0, dir.z).normalized;
        float widthScale = Mathf.Abs(Vector3.Dot(Vector3.right, Vector3.Cross(Vector3.up, flat)));
        const float len = 26f;
        var cube = BoxMesh(Vector3.one);
        for (int k = 0; k < 29; k++)
        {
            var window = new Vector3(54 + 4 * k, 12.8f + 2.1f, 16.15f);
            var go = new GameObject($"DaylightBeam_{k:00}") { layer = 1 };
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(window + dir * (len / 2), Quaternion.LookRotation(dir, Vector3.up));
            go.transform.localScale = new Vector3(2.4f * widthScale, 2.7f, len);
            go.AddComponent<MeshFilter>().sharedMesh = cube;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mBeam;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            mr.renderingLayerMask = InteriorLayer;
        }
    }

    // ------------------------------------------------------------------ admin block

    const float AD_X0 = 100f, AD_X1 = 120f, AD_Z0 = 35f, AD_Z1 = 55f, AD_H = 3.5f;

    static void BuildAdmin(Transform parent)
    {
        var ext = new Kit(Child(parent, "Exterior"), false);
        var inn = new Kit(Child(parent, "Interior"), true);
        var lights = Child(parent, "Lights");
        var signs = Child(parent, "Signs");
        const float t = 0.35f;
        var stairHole = new Rect(115.4f, 49.4f, 4.2f, 2.6f);

        for (int f = 0; f < 5; f++)
        {
            float y = f * AD_H;
            var n = f == 0
                ? Ops(Op.Win(103.5f, 1.4f, 1f, 2.6f), Op.Win(106.3f, 1.2f, 1f, 2.6f), Op.Door(110, 2.8f, 3f), Op.Win(113.7f, 1.2f, 1f, 2.6f), Op.Win(116.5f, 1.4f, 1f, 2.6f))
                : Ops(Op.Win(103.5f, 1.4f, 1f, 2.6f), Op.Win(106.5f, 1.4f, 1f, 2.6f), Op.Win(110f, 1.4f, 1f, 2.6f), Op.Win(113.5f, 1.4f, 1f, 2.6f), Op.Win(116.5f, 1.4f, 1f, 2.6f));
            var w = Ops(Op.Win(37.6f, 1.2f, 1f, 2.6f), Op.Win(42.2f, 1.2f, 1f, 2.6f), Op.Win(46.9f, 1.2f, 1f, 2.6f));
            if (f == 0) w.Add(Op.Door(51, 1.6f, 2.4f)); else w.Add(Op.Win(52, 1.2f, 1.6f, 2.6f));
            var e = Ops(Op.Win(37.6f, 1.2f, 1f, 2.6f), Op.Win(42.2f, 1.2f, 1f, 2.6f), Op.Win(46.9f, 1.2f, 1f, 2.6f), Op.Win(53.3f, 1.0f, 1f, 2.6f));
            var s = f == 0 ? Ops(Op.Door(110, 2.4f, 2.6f)) : f == 4 ? Ops(Op.Win(104, 1.4f, 1f, 2.6f), Op.Win(116, 1.4f, 1f, 2.6f)) : Ops();
            Shell(ext, inn, mBrick, mBlockCream, AD_X0, AD_Z0, AD_X1, AD_Z1, y, AD_H, t, s, n, w, e);
            if (f > 0) Slab(inn[mFloor], AD_X0 + t, AD_Z0 + t, AD_X1 - t, AD_Z1 - t, y + 0.05f, 0.3f, stairHole);
            AdminFloor(inn, lights, signs, f, y + 0.05f);
        }
        Slab(inn[mFloor], AD_X0 + t, AD_Z0 + t, AD_X1 - t, AD_Z1 - t, 0.05f, 0.2f);
        FlatRoof(ext, inn, AD_X0, AD_Z0, AD_X1, AD_Z1, 5 * AD_H + 0.4f, t, 1.0f);
        Switchback(inn, mConcrete, mSteelYellow, new Vector3(115.4f, 0.05f, 49.4f), 0, AD_H, 4);

        // Corner turrets; the south pair corbel out above the cell house roof.
        foreach (var (x, z) in new[] { (AD_X0, AD_Z0), (AD_X1, AD_Z0), (AD_X0, AD_Z1), (AD_X1, AD_Z1) })
        {
            float y0 = z < 40 ? WingRoof : 0f;
            ext[mBrick].Cyl(new Vector3(x, y0, z), new Vector3(x, 21f, z), 1.7f, 16);
            ext[mRoof].Cyl(new Vector3(x, 21f, z), new Vector3(x, 21.35f, z), 1.95f, 16);
            ext[mRoof].Cyl(new Vector3(x, 21.35f, z), new Vector3(x, 22.6f, z), 0.9f, 12);
        }
        // Main entrance: canopy and lettering.
        ext[mConcrete].Box(new Vector3(110, 3.35f, AD_Z1 + 1.0f), new Vector3(5.5f, 0.25f, 2.2f));
        Sign(ext, signs, "HMP BLACKRIDGE", new Vector3(110, 4.3f, AD_Z1 + 0.01f), Vector3.forward, 0.45f, null, new Color(0.15f, 0.15f, 0.17f));
        Sign(ext, signs, "ADMINISTRATION - MAIN ENTRANCE", new Vector3(110, 3.85f, AD_Z1 + 2.13f), Vector3.forward, 0.15f, mSignBlue, Paper);
        ext.Flush(); inn.Flush();
        Probe("Admin_Ground", new Vector3(110, 1.7f, 45), new Vector3(110, 1.8f, 45), new Vector3(19.3f, 3.5f, 19.3f));
    }

    static void AdminFloor(Kit inn, Transform lights, Transform signs, int f, float y)
    {
        var wall = inn[mBlockCream];
        bool top = f == 4;
        float corrStart = top ? 44.5f : AD_Z0 + 0.35f;
        float[] offices = { 37.6f, 42.2f, 46.9f };

        // Corridor walls with frosted-glass office doors (left ajar).
        var doors = Ops();
        foreach (float z in offices) if (!top || z > 44.5f) doors.Add(Op.Door(z, 1f, 2.2f));
        Wall(wall, null, 108.7f, corrStart, 108.7f, 49.3f, y, AD_H - 0.05f, 0.2f, doors);
        Wall(wall, null, 111.3f, corrStart, 111.3f, 49.3f, y, AD_H - 0.05f, 0.2f, doors);
        foreach (float z in new[] { 39.9f, 44.5f })
        {
            if (top && z < 44.5f) continue;
            var ops = top && z == 44.5f ? Ops(Op.Door(110, 1.2f, 2.3f)) : null;
            float xa = top && z == 44.5f ? AD_X0 + 0.41f : AD_X0 + 0.41f, xb = top && z == 44.5f ? AD_X1 - 0.41f : 108.6f;
            Wall(wall, null, xa, z, xb, z, y, AD_H - 0.05f, 0.15f, ops);
            if (!(top && z == 44.5f)) Wall(wall, null, 111.4f, z, AD_X1 - 0.41f, z, y, AD_H - 0.05f, 0.15f);
        }
        Wall(wall, null, AD_X0 + 0.41f, 49.3f, 108.6f, 49.3f, y, AD_H - 0.05f, 0.15f);
        Wall(wall, null, 111.4f, 49.3f, AD_X1 - 0.41f, 49.3f, y, AD_H - 0.05f, 0.15f);

        int n = 1;
        foreach (float z in offices)
        {
            if (top && z < 44.5f) continue;
            foreach (int s in new[] { -1, 1 })
            {
                var hinge = new Vector3(110 + s * 1.4f, y + 1.05f, z - 0.5f);
                var q = Quaternion.Euler(0, s * 70f, 0);
                inn[mGlassFrosted].Box(hinge + q * new Vector3(0, 0, 0.47f), new Vector3(0.04f, 2.1f, 0.94f), q);
                inn[mDoorGreen].Box(hinge + q * new Vector3(0, 0, 0.47f), new Vector3(0.06f, 2.16f, 0.06f), q);
                string label = f == 0 && z == 37.6f ? "FILING ROOM" : f == 0 && z == 46.9f && s > 0 ? "SECURITY" : $"OFFICE {f}.{n:00}";
                Sign(inn, signs, label, new Vector3(110 + s * 1.18f, y + 1.75f, z + 0.85f), Vector3.right * -s, 0.07f, mSignWhite, Ink);
                float ox = 110 + s * 5.5f;
                if (f == 0 && z == 37.6f)
                {
                    for (int r = 0; r < 3; r++)
                        inn[mSteelGrey].Box(new Vector3(ox + s * (r - 1) * 1.6f, y + 0.66f, z), new Vector3(0.6f, 1.32f, 3.2f));
                }
                else
                {
                    inn[mLaminate].Box(new Vector3(ox, y + 0.74f, z), new Vector3(1.5f, 0.04f, 0.75f));
                    inn[mSteelGrey].Box(new Vector3(ox, y + 0.37f, z + 0.3f), new Vector3(1.4f, 0.7f, 0.05f));
                    inn[mBlack].Box(new Vector3(ox, y + 0.45f, z - 0.75f), new Vector3(0.5f, 0.9f, 0.5f));
                    inn[mSteelGrey].Box(new Vector3(110 + s * 9.1f, y + 0.66f, z + 1.2f), new Vector3(0.6f, 1.32f, 0.5f));
                }
                n++;
            }
        }

        if (f == 0)
        {
            // Lobby: records desk with the key board behind it; door through to the records annex.
            inn[mLaminate].Box(new Vector3(104f, y + 0.5f, 52.4f), new Vector3(5f, 1.0f, 0.7f));
            inn[mLaminate].Box(new Vector3(106.6f, y + 0.5f, 51f), new Vector3(0.7f, 1.0f, 2.2f));
            inn[mBoard].Box(new Vector3(AD_X0 + 0.43f, y + 1.6f, 53.6f), new Vector3(0.03f, 0.9f, 1.4f));
            for (int r = 0; r < 4; r++)
                for (int c = 0; c < 8; c++)
                {
                    var hp = new Vector3(AD_X0 + 0.46f, y + 1.3f + 0.2f * r, 53.0f + 0.17f * c);
                    inn[mStainless].Box(hp, new Vector3(0.04f, 0.015f, 0.015f));
                    if (CellBlockBuilder.Hash(r, c, 9) > 0.3f) inn[mSignYellow].Box(hp + new Vector3(0.02f, -0.06f, 0), new Vector3(0.01f, 0.08f, 0.04f));
                }
            Sign(inn, signs, "KEYS", new Vector3(AD_X0 + 0.43f, y + 2.2f, 53.6f), Vector3.right, 0.1f, mSignYellow, Ink);
            Sign(inn, signs, "RECORDS", new Vector3(104f, y + 2.6f, 54.6f), Vector3.back, 0.16f, mSignBlue, Paper);
            Sign(inn, signs, "NO SMOKING", new Vector3(113f, y + 1.8f, 54.6f), Vector3.back, 0.1f, mSignWhite, Warning);
            Fluoro(inn, lights, new Vector3(104, y + 3.25f, 52.5f), true, 5f, 8f);
            Fluoro(inn, lights, new Vector3(112.5f, y + 3.25f, 52.5f), true, 5f, 8f);
            foreach (float z in offices) { Fluoro(inn, lights, new Vector3(104.5f, y + 3.25f, z), true, 4.5f, 7f); Fluoro(inn, lights, new Vector3(115.5f, y + 3.25f, z), true, 4.5f, 7f); }
            foreach (float z in new[] { 38.5f, 46f }) Shadowed(Fluoro(inn, lights, new Vector3(110, y + 3.25f, z), false, 5f, 7f));
        }
        else if (top)
        {
            // Director's office at the end of the top-floor corridor.
            inn[mWood].Box(new Vector3(110, y + 0.76f, 38.5f), new Vector3(2.4f, 0.06f, 1.1f));
            inn[mWood].Box(new Vector3(110, y + 0.38f, 38.9f), new Vector3(2.3f, 0.72f, 0.3f));
            inn[mBlack].Box(new Vector3(110, y + 0.55f, 37.3f), new Vector3(0.65f, 1.1f, 0.6f));
            foreach (float x in new[] { 109.2f, 110.8f }) inn[mCurtain].Box(new Vector3(x, y + 0.45f, 40.1f), new Vector3(0.55f, 0.9f, 0.55f));
            inn[mWood].Box(new Vector3(AD_X0 + 0.7f, y + 1.1f, 40), new Vector3(0.45f, 2.2f, 5f));
            inn[mWood].Box(new Vector3(116.5f, y + 0.74f, 41f), new Vector3(1.4f, 0.05f, 3f));
            inn[mFabric].Box(new Vector3(110, y + 0.01f, 40f), new Vector3(6f, 0.01f, 5f));
            Sign(inn, signs, "DIRECTOR", new Vector3(110, y + 2.5f, 44.58f), Vector3.forward, 0.12f, mSignBlue, Paper);
            Fluoro(inn, lights, new Vector3(105, y + 3.25f, 40), true, 5f, 8f);
            Fluoro(inn, lights, new Vector3(115, y + 3.25f, 40), true, 5f, 8f);
            Fluoro(inn, lights, new Vector3(110, y + 3.25f, 47), false, 5f, 7f);
            Fluoro(inn, lights, new Vector3(113, y + 3.25f, 53), true, 5f, 7f);
        }
        else
        {
            // Middle floors: corridor and landing lit, most offices left dark (hiding places).
            Fluoro(inn, lights, new Vector3(110, y + 3.25f, 38.5f), false, 5f, 7f);
            Fluoro(inn, lights, new Vector3(110, y + 3.25f, 46f), false, 5f, 7f);
            Fluoro(inn, lights, new Vector3(113, y + 3.25f, 53), true, 5f, 7f);
            Fluoro(inn, lights, new Vector3(104.5f, y + 3.25f, 42.2f), true, 4.5f, 7f);
            Fluoro(inn, lights, new Vector3(115.5f, y + 3.25f, 46.9f), true, 4.5f, 7f);
            DarkPocket($"Admin_F{f}_DarkOffice_W", new Vector3(104.5f, y + 1.2f, 37.6f), new Vector3(7f, 2.4f, 3.8f), 0.1f);
            DarkPocket($"Admin_F{f}_DarkOffice_E", new Vector3(115.5f, y + 1.2f, 42.2f), new Vector3(7f, 2.4f, 3.8f), 0.1f);
        }
        if (f > 0)
        {
            Railing(inn[mSteelYellow], new Vector3(115.4f, y, 52.05f), new Vector3(119.6f, y, 52.05f), 1.0f);
            Sign(inn, signs, "NO SMOKING", new Vector3(111.42f, y + 1.8f, 48.3f), Vector3.right, 0.09f, mSignWhite, Warning);
        }
    }

    // ------------------------------------------------------------------ records annex

    static void BuildRecordsAnnex(Transform parent)
    {
        var ext = new Kit(Child(parent, "Exterior"), false);
        var inn = new Kit(Child(parent, "Interior"), true);
        var lights = Child(parent, "Lights");
        var signs = Child(parent, "Signs");
        const float x0 = 80, z0 = 47, x1 = 100, z1 = 55, h = 4.2f, t = 0.3f;
        Shell(ext, inn, mBrick, mBlockGrey, x0, z0, x1, z1, 0, h, t,
            Ops(), Ops(Op.Door(85, 1.2f, 2.2f), Op.Win(90, 1.2f, 2.9f, 3.7f), Op.Win(95, 1.2f, 2.9f, 3.7f)),
            Ops(Op.Win(51, 1.2f, 2.9f, 3.7f)), null, "SNW");
        // The admin block's west wall forms the east side; line it so interior lights reach it.
        Wall(inn[mBlockGrey], null, x1 - 0.03f, z0 + t, x1 - 0.03f, z1 - t, 0, h, 0.06f, Ops(Op.Door(51, 1.6f, 2.4f)));
        Slab(inn[mFloor], x0 + t, z0 + t, x1, z1 - t, 0.05f, 0.2f, TunnelHoleAnnex);
        FlatRoof(ext, inn, x0, z0, x1, z1, h + 0.4f, t);
        Ladder(ext[mSteelGrey], new Vector3(84, 0, z0), Vector3.back, h + 0.4f);
        ext[mSteelGrey].Box(new Vector3(84, h + 0.55f, 48.6f), new Vector3(1f, 0.3f, 1f));          // roof hatch

        var hole = TunnelHoleAnnex;
        Railing(inn[mSteelYellow], new Vector3(hole.xMin, 0.05f, hole.yMax), new Vector3(hole.xMax, 0.05f, hole.yMax));
        Railing(inn[mSteelYellow], new Vector3(hole.xMax, 0.05f, hole.yMin), new Vector3(hole.xMax, 0.05f, hole.yMax));

        // Shelving rows stacked with box files.
        foreach (var (z, xa, xb) in new[] { (50.95f, 93f, 98.6f), (50.95f, 83.6f, 87.6f), (52.65f, 83.6f, 98.6f), (54.3f, 83.6f, 98.6f) })
            Shelving(inn, xa, xb, z);

        // Desk with a lamp at the far end.
        inn[mLaminate].Box(new Vector3(81.4f, 0.78f, 51.5f), new Vector3(0.8f, 0.05f, 1.6f));
        inn[mSteelGrey].Box(new Vector3(81.4f, 0.4f, 52.2f), new Vector3(0.7f, 0.75f, 0.05f));
        inn[mBlack].Box(new Vector3(82.2f, 0.45f, 51.5f), new Vector3(0.45f, 0.9f, 0.45f));
        inn[mSteelGrey].Cyl(new Vector3(81.2f, 0.8f, 52f), new Vector3(81.2f, 1.2f, 52f), 0.015f, 4, false);
        inn[mSteelGrey].Cyl(new Vector3(81.2f, 1.18f, 52f), new Vector3(81.35f, 1.28f, 51.85f), 0.09f, 8);
        inn[mBulb].Sphere(new Vector3(81.32f, 1.2f, 51.88f), 0.03f, 6);
        MakeLight(lights, "DeskLamp", LightType.Point, new Vector3(81.3f, 1.15f, 51.9f), Quaternion.identity, 0.9f, 3.2f, InteriorLayer, 2800f);
        Fluoro(inn, lights, new Vector3(95.5f, h - 0.2f, 51.8f), true, 5f, 8f);
        Fluoro(inn, lights, new Vector3(95.5f, h - 0.2f, 53.5f), true, 5f, 8f);
        Fluoro(inn, lights, new Vector3(89f, h - 0.2f, 48.6f), true, 5f, 6f);

        var trolley = new MB();
        trolley.Box(new Vector3(0, 0.3f, 0), new Vector3(0.9f, 0.04f, 0.45f));
        trolley.Box(new Vector3(0, 0.8f, 0), new Vector3(0.9f, 0.04f, 0.45f));
        foreach (float sx in new[] { -0.43f, 0.43f }) trolley.Box(new Vector3(sx, 0.5f, 0), new Vector3(0.03f, 1f, 0.45f));
        var files = new MB();
        for (int i = 0; i < 9; i++) files.Box(new Vector3(-0.38f + 0.095f * i, 0.98f, 0), new Vector3(0.08f, 0.32f, 0.3f));
        CoverParts("RecordsAnnex", "FileTrolley", new Vector3(90.5f, 0.05f, 51.75f), 0, true, new Vector3(0.9f, 1.1f, 0.45f), (mSteelGrey, trolley), (mBoxFile, files));

        Sign(ext, signs, "RECORDS", new Vector3(85, 2.75f, z1 + 0.01f), Vector3.forward, 0.18f, mSignBlue, Paper);
        Sign(inn, signs, "NO SMOKING", new Vector3(99.95f, 1.9f, 53.5f), Vector3.left, 0.1f, mSignWhite, Warning);
        ext.Flush(); inn.Flush();
        Probe("RecordsAnnex", new Vector3(90, 1.7f, 51), new Vector3(90, 2.1f, 51), new Vector3(19.4f, 4.2f, 7.4f));
        DarkPocket("Records_FarShelves", new Vector3(85.6f, 1.2f, 53.2f), new Vector3(4f, 2.4f, 3f), 0.12f);
    }

    static void Shelving(Kit k, float x0, float x1, float z)
    {
        var st = k[mSteelGrey]; var bf = k[mBoxFile];
        for (float x = x0; x <= x1 + 0.01f; x += 1.0f) st.Box(new Vector3(x, 1.1f, z), new Vector3(0.04f, 2.2f, 0.5f));
        foreach (float y in new[] { 0.12f, 0.56f, 1.0f, 1.44f, 1.88f })
        {
            st.Box(new Vector3((x0 + x1) / 2, y, z), new Vector3(x1 - x0, 0.025f, 0.5f));
            // Runs of box files (merged per run to keep the mesh light), with gaps where files are out.
            for (float x = x0 + 0.04f; x < x1 - 0.1f;)
            {
                float hsh = CellBlockBuilder.Hash(Mathf.RoundToInt(x * 100), Mathf.RoundToInt(y * 10 + z * 7), 17);
                float run = Mathf.Min(0.25f + 0.6f * hsh, x1 - 0.04f - x);
                bf.Box(new Vector3(x + run / 2, y + 0.17f, z), new Vector3(run, 0.31f + 0.03f * hsh, 0.3f));
                for (float d = 0.085f; d < run - 0.02f; d += 0.085f) k[mBlack].Box(new Vector3(x + d, y + 0.17f, z - 0.151f), new Vector3(0.006f, 0.28f, 0.002f));
                x += run + (hsh > 0.7f ? 0.12f : 0.01f);
            }
        }
    }
}
