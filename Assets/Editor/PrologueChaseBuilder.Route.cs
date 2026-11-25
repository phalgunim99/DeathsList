using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using MB = CellBlockBuilder.MB;

/// <summary>The nine segments of the chase route, in order. Coordinates are listed on the main file.</summary>
public static partial class PrologueChaseBuilder
{
    // ------------------------------------------------------------------ ground

    static void BuildGround(Transform p)
    {
        var k = new Kit(p);
        // Everything off-route is wet earth just below street level; the underpass cutting (x -60.5..-56.5,
        // z 152..212) is left open.
        BB(k[mMud], -140, -0.4f, -40, 40, -0.02f, 152);
        BB(k[mMud], -140, -0.4f, 212, 40, -0.02f, 300);
        BB(k[mMud], -140, -0.4f, 152, -60.5f, -0.02f, 212);
        BB(k[mMud], -56.5f, -0.4f, 152, 40, -0.02f, 212);
        k.Flush();
    }

    // ------------------------------------------------------------------ 1. Carden Road

    static readonly Material[] carPaints = new Material[5];

    static void BuildCardenRoad(Transform p)
    {
        var k = new Kit(p);
        var lt = Child(p, "Lights");
        carPaints[0] = mCarBlue; carPaints[1] = mCarSilver; carPaints[2] = mCarMaroon; carPaints[3] = mCarBlack; carPaints[4] = mCarWhite;

        BB(k[mTarmac], -3.25f, -0.1f, -30, 3.25f, 0f, 110);
        foreach (int s in new[] { -1, 1 })
        {
            BB(k[mKerb], s * 3.25f, -0.1f, -30, s * 3.4f, 0.12f, 110);
            BB(k[mPavement], s * 3.4f, -0.1f, -30, s * 5.25f, 0.12f, 110);
            BB(k[mPavement], s * 5.25f, -0.1f, -30, s * 7.25f, 0.1f, 110);   // front gardens
        }
        // Puddles along the gutters and in the dips: the wet ground is what carries the light.
        var rnd = new System.Random(14);
        for (int i = 0; i < 26; i++)
        {
            float z = -20 + i * 4.6f + (float)rnd.NextDouble() * 2f;
            float x = (i % 2 == 0 ? -1 : 1) * (2.2f + (float)rnd.NextDouble() * 0.9f);
            if (i % 3 == 0) x = (float)(rnd.NextDouble() * 2 - 1) * 1.2f;
            BB(k.Visual(mWater), x - 0.6f - (float)rnd.NextDouble(), 0.002f, z, x + 0.6f + (float)rnd.NextDouble(), 0.006f, z + 1f + (float)rnd.NextDouble() * 2f);
        }

        // East side: numbers fall towards the police, so No. 14 (z 70-75) is the door standing open.
        Terrace(k, p, lt, +1, -30, 110, 28, 20, i => (14 + 2 * (20 - i)).ToString(), 3);
        // West side, split by the alley (z 55-57).
        Terrace(k, p, lt, -1, -30, 55, 17, -1, i => (2 * i + 1).ToString(), 5);
        Terrace(k, p, lt, -1, 57, 110, 11, -1, i => (2 * i + 37).ToString(), 7);

        // Sodium lamps every 20 m, staggered: strong pools, black between.
        foreach (float z in new[] { -15f, 25f, 65f, 105f }) StreetLight(k, lt, new Vector3(3.55f, 0.12f, z), Vector3.left);
        foreach (float z in new[] { 5f, 45f, 85f }) StreetLight(k, lt, new Vector3(-3.55f, 0.12f, z), Vector3.right);

        // Parked cars along both kerbs (not across the alley mouth or the police).
        int c = 0;
        foreach (float z in new[] { -22f, -16f, -4f, 13f, 19f, 30f, 36f, 48.5f, 88f, 95f }) Car(k, new Vector3(-2.3f, 0, z), 180f + (c % 3 - 1) * 1.5f, carPaints[c++ % 5]);
        foreach (float z in new[] { -18f, -7f, -1f, 11f, 17f, 33f, 39f, 46f, 92f }) Car(k, new Vector3(2.3f, 0, z), (c % 3 - 1) * 1.5f, carPaints[c++ % 5]);

        BuildPolice(k, p, lt);
        // No backtracking and nothing past the tape: the alley is the way.
        WallLine("CardenSouth", new Vector3(-7.3f, 0, 0), new Vector3(7.3f, 0, 0));
        WallLine("CardenTape", new Vector3(-7.3f, 0, 63.2f), new Vector3(7.3f, 0, 63.2f));
        k.Flush();
    }

    /// <summary>
    /// A row of two-storey Victorian terraced houses. side +1: facade at x = +7.25 facing west; -1: x = -7.25 facing east.
    /// Bay window, front door, two upstairs sashes, low front wall with a gate gap, slate roof, chimney stacks.
    /// </summary>
    static void Terrace(Kit k, Transform p, Transform lt, int side, float z0, float z1, int count, int openDoorIndex, System.Func<int, string> number, int seed)
    {
        float w = (z1 - z0) / count;
        float X(float off) => side * (7.25f - off);   // off > 0 is towards the road
        void FB(MB mb, float o0, float o1, float y0, float y1, float za, float zb) => BB(mb, X(o0), y0, za, X(o1), y1, zb);
        var outward = new Vector3(-side, 0, 0);

        for (int i = 0; i < count; i++)
        {
            float hz0 = z0 + i * w, hz1 = hz0 + w;
            bool doorLow = ((i + seed) % 2) == 0;
            float dz0 = doorLow ? hz0 + 0.45f : hz1 - 1.45f, dz1 = dz0 + 1f, dzc = (dz0 + dz1) / 2;
            float bz0 = doorLow ? hz0 + 1.9f : hz0 + 0.55f, bz1 = bz0 + w * 0.48f;
            bool open = i == openDoorIndex;
            bool lit = !open && ((i * 7 + seed * 3) % 6 == 0) && hz0 > -18 && hz0 < 100;

            if (!open) FB(k[mBrickRed], 0, -8, 0, 5.6f, hz0, hz1);
            else
            {
                FB(k[mBrickRed], 0, -8, 0, 5.6f, hz0, dz0);
                FB(k[mBrickRed], 0, -8, 0, 5.6f, dz1, hz1);
                FB(k[mBrickRed], 0, -8, 2.32f, 5.6f, dz0, dz1);
                FB(k[mBrickRed], -4, -8, 0, 2.32f, dz0, dz1);
                OpenHallway(k, p, lt, side, X, dz0, dz1, number(i));
            }

            // Front door, fanlight, lintel and step.
            if (!open) FB(k[(i % 3 == 0) ? mDoorRed : mDoorDark], 0.04f, 0, 0.12f, 2.32f, dz0, dz1);
            FB(k[mGlassDark], 0.03f, 0, 2.36f, 2.64f, dz0, dz1);
            FB(k[mStone], 0.06f, 0, 2.64f, 2.8f, dz0 - 0.1f, dz1 + 0.1f);
            FB(k[mStone], 0.35f, 0, 0.1f, 0.2f, dz0 - 0.1f, dz1 + 0.1f);

            // Bay window: brick base, three lights of glass, stone cornice, slate cap.
            FB(k[mBrickRed], 0.8f, 0, 0, 0.8f, bz0, bz1);
            FB(k[lit && i % 2 == 0 ? mCurtainGlow : mGlassDark], 0.75f, 0, 0.8f, 2.5f, bz0 + 0.06f, bz1 - 0.06f);
            float bw = bz1 - bz0;
            FB(k[mFrame], 0.78f, 0.7f, 0.8f, 2.5f, bz0 + bw / 3 - 0.04f, bz0 + bw / 3 + 0.04f);
            FB(k[mFrame], 0.78f, 0.7f, 0.8f, 2.5f, bz0 + 2 * bw / 3 - 0.04f, bz0 + 2 * bw / 3 + 0.04f);
            FB(k[mStone], 0.9f, 0, 2.5f, 2.75f, bz0 - 0.05f, bz1 + 0.05f);
            FB(k[mSlate], 0.92f, 0, 2.75f, 2.95f, bz0 - 0.07f, bz1 + 0.07f);

            // Upstairs sashes.
            for (int j = 0; j < 2; j++)
            {
                float wz = hz0 + w * (j == 0 ? 0.27f : 0.73f);
                bool glow = lit && j == (i % 2);
                FB(k[glow ? mCurtainGlow : mGlassDark], 0.03f, 0, 3.3f, 4.75f, wz - 0.47f, wz + 0.47f);
                FB(k[mFrame], 0.04f, 0.0f, 4.0f, 4.06f, wz - 0.47f, wz + 0.47f);
                FB(k[mStone], 0.12f, 0, 3.2f, 3.3f, wz - 0.55f, wz + 0.55f);
                FB(k[mStone], 0.05f, 0, 4.75f, 4.95f, wz - 0.55f, wz + 0.55f);
                if (glow) MakeLight(lt, "Curtained window", LightType.Point, new Vector3(X(0.7f), 4.0f, wz), Quaternion.identity, Tungsten, 0.9f, 4.5f);
            }

            // Low front wall with a gate gap, coping, and the party wall between front gardens.
            float g0 = dz0 - 0.05f, g1 = dz1 + 0.05f;
            if (g0 > hz0) { FB(k[mBrickRed], 2.0f, 1.75f, 0.1f, 0.8f, hz0, g0); FB(k[mStone], 2.03f, 1.72f, 0.8f, 0.88f, hz0, g0); }
            if (g1 < hz1) { FB(k[mBrickRed], 2.0f, 1.75f, 0.1f, 0.8f, g1, hz1); FB(k[mStone], 2.03f, 1.72f, 0.8f, 0.88f, g1, hz1); }
            FB(k[mBrickRed], 1.75f, 0f, 0.1f, 0.8f, hz0 - 0.06f, hz0 + 0.06f);

            // Chimney stack on every other party wall.
            if (i % 2 == 0)
            {
                FB(k[mBrickRed], -3.55f, -4.45f, 7.2f, 9.1f, hz0 - 0.5f, hz0 + 0.5f);
                foreach (float pz in new[] { hz0 - 0.22f, hz0 + 0.22f })
                    k[mPalisade].Cyl(new Vector3(X(-4f), 9.1f, pz), new Vector3(X(-4f), 9.45f, pz), 0.11f, 8);
            }
        }
        Roof(k[mSlate], X(0), X(-8), z0, z1, 5.6f, 8.1f, true);
        FB(k[mStone], 0.1f, -0.1f, 5.45f, 5.62f, z0, z1);   // eaves course
    }

    /// <summary>No. 14: the door stands open on a lit hallway.</summary>
    static void OpenHallway(Kit k, Transform p, Transform lt, int side, System.Func<float, float> X, float dz0, float dz1, string number)
    {
        BB(k[mFloorboard], X(0), 0.0f, dz0, X(-4), 0.13f, dz1);
        BB(k[mWallpaper], X(0), 0.13f, dz0, X(-4), 2.32f, dz0 + 0.02f);
        BB(k[mWallpaper], X(0), 0.13f, dz1 - 0.02f, X(-4), 2.32f, dz1);
        BB(k[mWallpaper], X(-3.98f), 0.13f, dz0, X(-4), 2.32f, dz1);
        BB(k[mWallpaper], X(0), 2.3f, dz0, X(-4), 2.32f, dz1);
        float dzc = (dz0 + dz1) / 2;
        // Door leaf swung in against the hall wall.
        var hinge = new Vector3(X(-0.1f), 1.2f, dz0 + 0.03f);
        var dir = new Vector3(side * Mathf.Sin(78 * Mathf.Deg2Rad), 0, Mathf.Cos(78 * Mathf.Deg2Rad));
        k[mDoorDark].Box(hinge + dir * 0.48f, new Vector3(0.05f, 2.15f, 0.95f), Quaternion.LookRotation(dir));
        k[mHallGlow].Sphere(new Vector3(X(-1.8f), 2.12f, dzc), 0.07f, 8);
        MakeLight(lt, "No14 hall", LightType.Point, new Vector3(X(-1.8f), 2.0f, dzc), Quaternion.identity, Tungsten, 5f, 7f);
        Text(p, number, new Vector3(X(0.03f), 2.5f, dzc), new Vector3(-side, 0, 0), 0.2f, new Color(0.75f, 0.62f, 0.3f));
    }

    static void Car(Kit k, Vector3 pos, float yaw, Material paint)
    {
        RB(k[paint], pos, yaw, new Vector3(0, 0.63f, 0), new Vector3(1.76f, 0.62f, 4.2f));
        RB(k[mGlassDark], pos, yaw, new Vector3(0, 1.17f, -0.15f), new Vector3(1.6f, 0.48f, 2.2f));
        RB(k[paint], pos, yaw, new Vector3(0, 1.43f, -0.2f), new Vector3(1.5f, 0.06f, 1.8f));
        Wheels(k, pos, yaw, 0.8f, 1.35f, 0.32f);
    }

    static void Wheels(Kit k, Vector3 pos, float yaw, float halfTrack, float halfBase, float r)
    {
        var q = Quaternion.Euler(0, yaw, 0);
        foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -1f, 1f })
            {
                var c = pos + q * new Vector3(sx * halfTrack, r, sz * halfBase);
                var axis = q * Vector3.right;
                k[mTyre].Cyl(c - axis * 0.11f, c + axis * 0.11f, r, 10);
            }
    }

    static void BuildPolice(Kit k, Transform p, Transform lt)
    {
        // Tape across the street, and across No. 14's gate.
        BB(k.Visual(mTape), -7.25f, 0.98f, 63.19f, 7.25f, 1.03f, 63.21f);
        foreach (float x in new[] { -7f, -3.4f, 3.4f, 7f })   // cones the tape is tied to
            k[mHiVis].Cyl(new Vector3(x, 0.1f, 63.2f), new Vector3(x, 1.05f, 63.2f), 0.06f, 6);
        // The title backdrop has no vehicles or people: only the tape, and its own strobes (see .Backdrop).
        if (!cardenPoliceScene) return;

        var police = Child(p, "PoliceScene");
        PoliceVehicle(k, police, new Vector3(-0.4f, 0, 66.2f), -24f, false, 0.0f);
        PoliceVehicle(k, police, new Vector3(1.55f, 0, 72.8f), 178f, true, 0.37f);
        PoliceVehicle(k, police, new Vector3(-1.5f, 0, 79f), 6f, true, 0.71f);

        // A covered stretcher coming out of No. 14 (door z 70.5-71.5), carried by two officers.
        float sz = 71.0f;
        Figure(k, new Vector3(4.2f, 0.12f, sz), -90f);
        Figure(k, new Vector3(6.7f, 0.1f, sz), -90f);
        BB(k[mSteel], 4.45f, 0.78f, sz - 0.28f, 6.45f, 0.82f, sz + 0.28f);
        BB(k[mSheet], 4.55f, 0.82f, sz - 0.25f, 6.35f, 0.98f, sz + 0.25f);
        k[mSheet].Sphere(new Vector3(4.75f, 1.0f, sz), 0.13f, 8);
        k[mSheet].Sphere(new Vector3(5.95f, 1.0f, sz - 0.1f), 0.08f, 6);
        k[mSheet].Sphere(new Vector3(5.95f, 1.0f, sz + 0.1f), 0.08f, 6);
    }

    /// <summary>Police van (or marked car) in Battenburg livery with a roof bar of two alternating blue strobes.</summary>
    static void PoliceVehicle(Kit k, Transform parent, Vector3 pos, float yaw, bool van, float phase)
    {
        var q = Quaternion.Euler(0, yaw, 0);
        float len = van ? 5.6f : 4.6f, h = van ? 2.4f : 1.45f, wid = van ? 2.05f : 1.8f;
        if (van)
        {
            RB(k[mPoliceWhite], pos, yaw, new Vector3(0, 1.35f, 0), new Vector3(wid, 2.1f, len));
            RB(k[mGlassDark], pos, yaw, new Vector3(0, 1.75f, len / 2 + 0.005f), new Vector3(1.8f, 0.7f, 0.02f));
            foreach (float sx in new[] { -1f, 1f })
                RB(k[mGlassDark], pos, yaw, new Vector3(sx * (wid / 2 + 0.005f), 1.8f, len / 2 - 0.8f), new Vector3(0.02f, 0.6f, 1.0f));
        }
        else
        {
            RB(k[mPoliceWhite], pos, yaw, new Vector3(0, 0.63f, 0), new Vector3(wid, 0.62f, len));
            RB(k[mGlassDark], pos, yaw, new Vector3(0, 1.17f, -0.1f), new Vector3(1.62f, 0.48f, 2.3f));
            RB(k[mPoliceWhite], pos, yaw, new Vector3(0, 1.43f, -0.15f), new Vector3(1.5f, 0.06f, 1.9f));
        }
        // Battenburg blocks along both sides.
        float bandY = van ? 1.05f : 0.62f, blk = van ? 0.62f : 0.5f;
        int n = Mathf.FloorToInt((len - 0.4f) / blk);
        for (int j = 0; j < n; j++)
            foreach (float sx in new[] { -1f, 1f })
                RB(k[j % 2 == 0 ? mPoliceYellow : mPoliceBlueBody], pos, yaw,
                    new Vector3(sx * (wid / 2 + 0.006f), bandY, -len / 2 + 0.2f + blk * (j + 0.5f)), new Vector3(0.02f, van ? 0.55f : 0.3f, blk));
        Wheels(k, pos, yaw, wid / 2 - 0.15f, len / 2 - 0.9f, van ? 0.36f : 0.32f);

        // Light bar: dark lenses always; glowing lenses and blue lights switched by FlashingLights.
        float barY = (van ? h : 1.46f) + 0.08f, barZ = van ? len / 2 - 0.6f : -0.1f;
        RB(k[mBlueLensOff], pos, yaw, new Vector3(0, barY, barZ), new Vector3(1.3f, 0.12f, 0.3f));
        var group = Child(parent, van ? "PoliceVan" : "PoliceCar");
        var lights = new Light[2];
        var glows = new Renderer[2];
        for (int s = 0; s < 2; s++)
        {
            float sx = s == 0 ? -0.36f : 0.36f;
            var c = pos + q * new Vector3(sx, barY, barZ);
            glows[s] = Glow(group, s == 0 ? "LensLeft" : "LensRight", mBlueLens, c + Vector3.up * 0.005f, new Vector3(0.5f, 0.13f, 0.31f), yaw);
            lights[s] = MakeLight(group, s == 0 ? "BlueLeft" : "BlueRight", LightType.Point, c + Vector3.up * 0.35f, Quaternion.identity, PoliceBlue, 12f, 22f);
        }
        var fl = group.gameObject.AddComponent<FlashingLights>();
        var so = new UnityEditor.SerializedObject(fl);
        SetArray(so.FindProperty("groupA"), new Object[] { lights[0] });
        SetArray(so.FindProperty("groupB"), new Object[] { lights[1] });
        SetArray(so.FindProperty("glowA"), new Object[] { glows[0] });
        SetArray(so.FindProperty("glowB"), new Object[] { glows[1] });
        so.FindProperty("phase").floatValue = phase;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>A standing figure in a dark uniform and hi-vis vest, origin at the feet.</summary>
    static void Figure(Kit k, Vector3 feet, float yaw)
    {
        RB(k[mUniform], feet, yaw, new Vector3(0, 0.45f, 0), new Vector3(0.36f, 0.9f, 0.22f));
        RB(k[mHiVis], feet, yaw, new Vector3(0, 1.2f, 0), new Vector3(0.46f, 0.62f, 0.28f));
        RB(k[mUniform], feet, yaw, new Vector3(-0.27f, 1.08f, 0.12f), new Vector3(0.1f, 0.5f, 0.12f));
        RB(k[mUniform], feet, yaw, new Vector3(0.27f, 1.08f, 0.12f), new Vector3(0.1f, 0.5f, 0.12f));
        k[mUniform].Sphere(feet + Vector3.up * 1.64f, 0.12f, 8);
    }

    // ------------------------------------------------------------------ 2. The alley

    static void BuildAlley(Transform p)
    {
        var k = new Kit(p);
        var lt = Child(p, "Lights");
        BB(k[mConcrete], -35.25f, -0.1f, 55, -5.25f, 0.1f, 57);
        BB(k.Visual(mWater), -24f, 0.1f, 55.6f, -21.5f, 0.105f, 56.6f);
        BB(k.Visual(mWater), -33.5f, 0.1f, 55.2f, -31.8f, 0.105f, 56.2f);

        // Garden walls beyond the end-of-terrace gables (x -15.25 onwards), broken by the bin store on the south.
        BB(k[mBrickRed], -35.25f, 0, 54.75f, -28.25f, 2.2f, 55f);
        BB(k[mBrickRed], -25.25f, 0, 54.75f, -15.25f, 2.2f, 55f);
        BB(k[mBrickRed], -35.25f, 0, 57f, -15.25f, 2.2f, 57.25f);
        BB(k[mStone], -35.25f, 2.2f, 54.7f, -28.25f, 2.28f, 55.05f);
        BB(k[mStone], -25.25f, 2.2f, 54.7f, -15.25f, 2.28f, 55.05f);
        BB(k[mStone], -35.25f, 2.2f, 56.95f, -15.25f, 2.28f, 57.3f);

        // Bin store: a roofed recess, 2.5 m wide and 1.3 m deep, with one bin in it and room for a body.
        BB(k[mBrickRed], -28.25f, 0, 53.45f, -25.25f, 2.2f, 53.7f);
        BB(k[mBrickRed], -28.25f, 0, 53.7f, -28.0f, 2.2f, 54.75f);
        BB(k[mBrickRed], -25.5f, 0, 53.7f, -25.25f, 2.2f, 54.75f);
        BB(k[mFascia], -28.35f, 2.0f, 53.4f, -25.15f, 2.12f, 55.1f);
        BB(k[mConcrete], -28.0f, -0.1f, 53.7f, -25.5f, 0.1f, 55f);
        WheelieBin(k, new Vector3(-27.45f, 0.1f, 54.15f), 0, mBinGreen);
        HidingPlace("Alley_BinStore", new Vector3(-26.75f, 0.9f, 54.35f), new Vector3(2.4f, 1.8f, 1.25f), 0.08f);

        // Wheelie bins along the walls.
        WheelieBin(k, new Vector3(-11.8f, 0.1f, 56.6f), 180, mBinBlack);
        WheelieBin(k, new Vector3(-19.4f, 0.1f, 55.4f), 0, mBinBlack);
        WheelieBin(k, new Vector3(-20.1f, 0.1f, 55.4f), 0, mBinGreen);
        WheelieBin(k, new Vector3(-31.6f, 0.1f, 56.6f), 180, mBinBlack);

        // One working wall light near the gate; a dead one near the street.
        BB(k[mSteel], -30.7f, 2.2f, 56.95f, -30.3f, 2.5f, 57.05f);
        k[mBulkhead].Box(new Vector3(-30.5f, 2.32f, 56.9f), new Vector3(0.28f, 0.16f, 0.06f));
        MakeLight(lt, "Wall light", LightType.Point, new Vector3(-30.5f, 2.3f, 56.6f), Quaternion.identity, Tungsten, 3.5f, 8f);
        BB(k[mSteel], -14.7f, 2.5f, 56.92f, -14.3f, 2.7f, 57.0f);
        k[mGlassDark].Box(new Vector3(-14.5f, 2.6f, 56.9f), new Vector3(0.28f, 0.16f, 0.06f));

        // The locked gate into garden one: chest height, vaultable.
        BB(k[mWood], -35.4f, 0.1f, 54.9f, -35.1f, 1.5f, 55.1f);
        BB(k[mWood], -35.4f, 0.1f, 56.9f, -35.1f, 1.5f, 57.1f);
        BB(k[mWood], -35.33f, 0.15f, 55.1f, -35.17f, 1.3f, 56.9f);
        BB(k[mSteel], -35.12f, 0.75f, 56.6f, -35.05f, 0.85f, 56.85f);   // hasp
        Vault("AlleyGate", new Vector3(-35.25f, 0.1f, 56f), Vector3.forward, 1.9f, 1.3f, "Vault", "gate");
        k.Flush();
    }

    static readonly List<Collider> binColliders = new List<Collider>();

    /// <summary>
    /// A wheelie bin as its own object (not merged into the street mesh): a box collider marked noisy-to-bump, so
    /// running into one is a noise through the existing PlayerStealth bump, and the chase can record it and nudge it.
    /// </summary>
    static void WheelieBin(Kit k, Vector3 pos, float yaw, Material m)
    {
        var go = new GameObject("WheelieBin");
        go.transform.SetParent(k.Parent, false);
        go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
        var mb = new MB();
        mb.Box(new Vector3(0, 0.47f, 0), new Vector3(0.58f, 0.95f, 0.7f));
        mb.Box(new Vector3(0, 0.97f, -0.02f), new Vector3(0.62f, 0.05f, 0.76f));
        var mesh = mb.ToMesh("WheelieBin_" + m.name, false);
        meshes.Add(mesh);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = m;
        var bc = go.AddComponent<BoxCollider>();
        bc.center = new Vector3(0, 0.5f, 0);
        bc.size = new Vector3(0.62f, 1.0f, 0.76f);
        var noisy = go.AddComponent<NoiseSurface>();
        noisy.label = "wheelie bin";
        noisy.noisyToBump = true;
        binColliders.Add(bc);
        var q = Quaternion.Euler(0, yaw, 0);
        k.Visual(mTyre).Cyl(pos + q * new Vector3(-0.3f, 0.1f, 0.32f), pos + q * new Vector3(0.3f, 0.1f, 0.32f), 0.1f, 8);
    }

    // ------------------------------------------------------------------ 3. Back gardens

    static void BuildGardens(Transform p)
    {
        var k = new Kit(p);
        var lt = Child(p, "Lights");
        BB(k[mGrass], -67.25f, -0.1f, 50, -35.25f, 0.04f, 60);
        BB(k[mPavement], -67.25f, -0.1f, 60, -35.25f, 0.07f, 62);
        BB(k.Visual(mWater), -50.6f, 0.04f, 53.1f, -48.2f, 0.046f, 54.6f);
        BB(k.Visual(mWater), -64.6f, 0.04f, 57.4f, -62.9f, 0.046f, 58.5f);

        // Boundary walls: south, and either side of the gate.
        BB(k[mBrickYellow], -67.25f, 0, 49.75f, -35.25f, 2.0f, 50f);
        BB(k[mStone], -67.25f, 2.0f, 49.7f, -35.25f, 2.08f, 50.05f);
        BB(k[mBrickRed], -35.4f, 0, 50f, -35.1f, 1.8f, 54.9f);
        BB(k[mBrickRed], -35.4f, 0, 57.1f, -35.1f, 1.8f, 62f);
        BB(k[mBrickYellow], -67.4f, 0, 50f, -67.1f, 2.0f, 55.5f);   // garden four's far wall, beside the passage fence

        // The four houses, backs to the gardens, upstairs windows that light up one by one.
        Roof(k[mSlate], -67.25f, -35.25f, 62, 70, 5.6f, 8.1f, false);
        for (int h = 0; h < 4; h++)
        {
            float hx0 = -35.25f - 8 * h, hx1 = hx0 - 8, cx = hx0 - 4;
            BB(k[mBrickRed], hx1, 0, 62, hx0, 5.6f, 70);
            BB(k[mDoorDark], hx0 - 2.6f, 0.07f, 61.96f, hx0 - 1.6f, 2.2f, 62f);
            BB(k[mGlassDark], hx0 - 5.6f, 1.0f, 61.97f, hx0 - 4.0f, 2.2f, 62f);
            BB(k[mStone], hx0 - 5.7f, 0.9f, 61.88f, hx0 - 3.9f, 1.0f, 62f);
            BB(k[mBrickRed], hx0 - 0.5f, 7.2f, 65.5f, hx0 + 0.5f, 9.0f, 66.5f);
            Light windowLight = null;
            Renderer windowGlow = null;
            for (int j = 0; j < 2; j++)
            {
                float wx = j == 0 ? hx0 - 2.2f : hx0 - 5.8f;
                BB(k[mGlassDark], wx - 0.5f, 3.3f, 61.97f, wx + 0.5f, 4.6f, 62f);
                BB(k[mStone], wx - 0.58f, 3.2f, 61.86f, wx + 0.58f, 3.3f, 62f);
                if (j == (h % 2 == 0 ? 1 : 0))
                {
                    windowGlow = Glow(p, $"House{h + 1}_UpstairsWindow", mWindowWarm, new Vector3(wx, 3.95f, 61.955f), new Vector3(0.96f, 1.26f, 0.02f));
                    windowLight = Shadowed(MakeLight(lt, $"House{h + 1}_Window", LightType.Spot, new Vector3(wx, 4.0f, 61.55f),
                        Quaternion.LookRotation(new Vector3(0, -0.75f, -1f)), Tungsten, 45f, 14f, 110f, 55f));
                }
            }
            // Walking into a garden wakes that house: a light goes on upstairs a moment later and stays on.
            LightTrigger($"Garden{h + 1}_Window", new Vector3(cx, 1.5f, 56f), new Vector3(8f, 3f, 12f), 1.0f, 2.6f, 0f,
                new[] { windowLight }, new[] { windowGlow });
        }

        // Fences between the gardens (1.4, 1.1, 1.8 m) and out of garden four (1.3 m).
        GardenFence(k, -43.25f, 50, 62, 1.4f);
        GardenFence(k, -51.25f, 50, 62, 1.1f);
        GardenFence(k, -59.25f, 50, 62, 1.8f);
        GardenFence(k, -67.25f, 55.5f, 57f, 1.3f);
        Vault("Fence_1.4m", new Vector3(-43.25f, 0.05f, 56f), Vector3.forward, 11.6f, 1.4f);
        Vault("Fence_1.1m", new Vector3(-51.25f, 0.05f, 56f), Vector3.forward, 11.6f, 1.1f);
        Vault("Fence_1.8m", new Vector3(-59.25f, 0.05f, 56f), Vector3.forward, 11.6f, 1.8f, "Climb");
        Vault("Fence_1.3m", new Vector3(-67.25f, 0.05f, 56.25f), Vector3.forward, 1.5f, 1.3f);

        // Garden one: a washing line across the garden, low enough to duck under and no higher.
        float lx = -39.25f;
        foreach (float z in new[] { 50.3f, 61.7f }) k[mSteel].Cyl(new Vector3(lx, 0, z), new Vector3(lx, 1.95f, z), 0.035f, 6);
        k.Visual(mSteel).Strut(new Vector3(lx, 1.85f, 50.3f), new Vector3(lx, 1.85f, 61.7f), 0.012f);
        foreach (var (za, zb, bottom) in new[] { (50.8f, 52.4f, 1.22f), (53.0f, 53.6f, 1.38f), (54.0f, 54.6f, 1.38f), (57.2f, 58.3f, 1.3f), (58.8f, 60.9f, 1.22f) })
            BB(k.Visual(mSheet), lx - 0.015f, bottom, za, lx + 0.015f, 1.84f, zb);
        // Underside 1.40: a crouched capsule (1.1 + 0.08 skin, on a lawn ~0.1 up) passes; standing he does not.
        InvisibleWall("WashingLine_DuckUnder", new Vector3(lx, 1.62f, 56f), new Vector3(0.4f, 0.44f, 12f));
        // The hunters duck under it too: it stays in their NavMesh build (no headroom under it), with a link across
        // that costs them a crossing's time, as a fence does.
        var line = boundsRoot.GetChild(boundsRoot.childCount - 1);
        line.SetParent(stairRoot, true);
        var duck = line.gameObject.AddComponent<Unity.AI.Navigation.NavMeshLink>();
        duck.startPoint = line.InverseTransformPoint(new Vector3(lx + 0.9f, 0.05f, 56f));
        duck.endPoint = line.InverseTransformPoint(new Vector3(lx - 0.9f, 0.05f, 56f));
        duck.width = 11f;
        duck.bidirectional = true;

        // Garden two: a trampoline.
        var tc = new Vector3(-47.25f, 0, 56.2f);
        for (int i = 0; i < 16; i++)
        {
            float a0 = i * Mathf.PI / 8, a1 = (i + 1) * Mathf.PI / 8;
            k[mSteel].Strut(tc + new Vector3(Mathf.Cos(a0) * 1.7f, 0.86f, Mathf.Sin(a0) * 1.7f), tc + new Vector3(Mathf.Cos(a1) * 1.7f, 0.86f, Mathf.Sin(a1) * 1.7f), 0.05f);
        }
        k[mFascia].Cyl(tc + Vector3.up * 0.82f, tc + Vector3.up * 0.85f, 1.55f, 20);
        for (int i = 0; i < 6; i++)
        {
            float a = i * Mathf.PI / 3;
            var top = tc + new Vector3(Mathf.Cos(a) * 1.7f, 0.86f, Mathf.Sin(a) * 1.7f);
            k[mSteel].Strut(top, new Vector3(top.x, 0.04f, top.z), 0.04f);
        }

        // Garden three: a motion-sensor floodlight on the back wall.
        var flood = new Vector3(-55.25f, 3.0f, 61.85f);
        BB(k[mSteel], flood.x - 0.16f, flood.y - 0.1f, 61.78f, flood.x + 0.16f, flood.y + 0.12f, 62f);
        var floodGlow = Glow(p, "SecurityLight_Lens", mFloodLens, new Vector3(flood.x, flood.y - 0.02f, 61.76f), new Vector3(0.26f, 0.16f, 0.02f));
        var floodLight = Shadowed(MakeLight(lt, "SecurityLight", LightType.Spot, new Vector3(flood.x, flood.y - 0.1f, 61.6f),
            Quaternion.LookRotation(new Vector3(-55.25f, 0, 54.5f) - new Vector3(flood.x, flood.y, 61.6f)), new Color(0.95f, 0.97f, 1f), 180f, 20f, 118f, 70f),
            LightShadowResolution.Medium);
        var security = LightTrigger("Garden3_SecurityLight", new Vector3(-55.25f, 1.5f, 56f), new Vector3(8f, 3f, 12f), 0.1f, 0.25f, 20f,
            new[] { floodLight }, new[] { floodGlow });
        // It goes off like a flare: anyone near enough comes to look.
        var sso = new SerializedObject(security);
        sso.FindProperty("attentionRadius").floatValue = 26f;
        sso.ApplyModifiedPropertiesWithoutUndo();

        // Garden four: a shed with a gap behind it, and a dog kennel.
        BB(k[mFence], -65.5f, 0.04f, 51.2f, -63.1f, 2.0f, 53.0f);
        Roof(k[mFascia], -65.5f, -63.1f, 51.2f, 53.0f, 2.0f, 2.3f, false, 0.12f);
        BB(k[mWood], -64.6f, 0.05f, 52.98f, -63.8f, 1.85f, 53.04f);
        BB(k[mGlassDark], -65.52f, 1.1f, 51.7f, -65.48f, 1.6f, 52.5f);
        HidingPlace("Garden4_BehindShed", new Vector3(-64.3f, 0.9f, 50.6f), new Vector3(2.8f, 1.8f, 1.15f), 0.08f);
        BB(k[mWood], -62.1f, 0.04f, 60.4f, -60.9f, 0.75f, 61.3f);
        Roof(k[mWood], -62.1f, -60.9f, 60.4f, 61.3f, 0.75f, 1.05f, false, 0.06f);
        BB(k[mFascia], -61.75f, 0.06f, 60.38f, -61.25f, 0.55f, 60.42f);

        // A street behind the south wall: its lamps throw a little orange over into the gardens.
        BB(k[mTarmac], -67.25f, -0.1f, 38, -30, 0f, 49.75f);
        BB(k[mBrickYellow], -67.25f, 0, 30, -30, 5.6f, 38);
        Roof(k[mSlate], -67.25f, -30, 30, 38, 5.6f, 8.1f, false);
        foreach (float x in new[] { -41f, -61f }) StreetLight(k, lt, new Vector3(x, 0, 44.5f), Vector3.back, 6f, 40f, 16f);
        k.Flush();
    }

    static void GardenFence(Kit k, float x, float z0, float z1, float h)
    {
        BB(k[mFence], x - 0.03f, 0.04f, z0, x + 0.03f, h, z1);
        for (float z = z0 + 0.06f; z <= z1 - 0.05f; z += 1.8f)
            BB(k[mWood], x - 0.06f, 0f, z - 0.05f, x + 0.06f, h + 0.06f, z + 0.05f);
        BB(k[mWood], x - 0.06f, 0f, z1 - 0.1f, x + 0.06f, h + 0.06f, z1);
        BB(k[mWood], x - 0.05f, h - 0.04f, z0, x + 0.05f, h + 0.02f, z1);
    }

    // ------------------------------------------------------------------ 4. Side passage

    static void BuildSidePassage(Transform p)
    {
        var k = new Kit(p);
        // Unlit, 1.5 m wide, between the high street's back-of-shop walls (built with the high street).
        BB(k[mConcrete], -82.25f, -0.1f, 55.5f, -67.25f, 0.06f, 57f);
        BB(k.Visual(mWater), -76f, 0.06f, 55.7f, -73.4f, 0.065f, 56.6f);
        k[mPalisade].Cyl(new Vector3(-71.3f, 0.06f, 55.62f), new Vector3(-71.3f, 6.5f, 55.62f), 0.05f, 6);
        WheelieBin(k, new Vector3(-79.5f, 0.06f, 56.6f), 180, mBinBlack);
        k.Flush();
    }

    // ------------------------------------------------------------------ 5. High street

    static void BuildHighStreet(Transform p)
    {
        var k = new Kit(p);
        var lt = Child(p, "Lights");
        BB(k[mTarmac], -92.25f, -0.1f, 35, -85.25f, 0f, 160);
        BB(k[mKerb], -85.25f, -0.1f, 35, -85.1f, 0.12f, 160);
        BB(k[mPavement], -85.1f, -0.1f, 35, -82.25f, 0.12f, 160);
        BB(k[mKerb], -92.4f, -0.1f, 35, -92.25f, 0.12f, 160);
        BB(k[mPavement], -95.25f, -0.1f, 35, -92.4f, 0.12f, 100);
        BB(k[mPavement], -95.25f, -0.1f, 108, -92.4f, 0.12f, 160);
        BB(k[mPavement], -95.25f, -0.1f, 100, -92.4f, 0.03f, 108);       // dropped kerb across the side road
        BB(k[mTarmac], -135f, -0.1f, 100.5f, -95.25f, 0f, 107.5f);         // the side road, closed off
        BB(k[mPavement], -135f, -0.1f, 107.5f, -95.25f, 0.12f, 108f);
        BB(k[mPavement], -135f, -0.1f, 100f, -95.25f, 0.12f, 100.5f);
        var rnd = new System.Random(5);
        for (int i = 0; i < 22; i++)
        {
            float z = 56 + i * 3.8f + (float)rnd.NextDouble() * 1.5f, x = -88.75f + (float)(rnd.NextDouble() * 2 - 1) * 3f;
            BB(k.Visual(mWater), x - 0.5f - (float)rnd.NextDouble(), 0.002f, z, x + 0.5f + (float)rnd.NextDouble(), 0.006f, z + 0.8f + (float)rnd.NextDouble() * 1.6f);
        }

        // East side (facade x -82.25, faces west). The passage comes in at z 55.5-57.
        foreach (var (za, zb) in new[] { (35f, 41f), (41f, 47f), (47f, 55.5f), (57f, 63.5f), (63.5f, 70f), (76f, 82f), (82f, 88f), (88f, 95f), (95f, 101.5f), (101.5f, 108f), (145f, 152f), (152f, 160f) })
            ShopUnit(k, p, lt, +1, za, zb, 7.5f, (int)za % 2 == 0 ? mBrickYellow : mRender, Shop.Shuttered);
        ShopUnit(k, p, lt, +1, 70f, 76f, 7.5f, mBrickYellow, Shop.RecessedDoor);
        ShopUnit(k, p, lt, +1, 108f, 126f, 9.6f, mBrickRed, Shop.UnderRepair);
        // West side (facade x -95.25, faces east), with the side road at z 100-108.
        foreach (var (za, zb) in new[] { (35f, 41f), (41f, 47f), (47f, 53f), (53f, 59f), (59f, 65f), (65f, 71f), (71f, 77f), (77f, 80f), (86f, 92f), (92f, 100f),
                                         (108f, 114f), (114f, 120f), (120f, 126f), (126f, 132f), (132f, 138f), (138f, 145f), (145f, 152f), (152f, 160f) })
            ShopUnit(k, p, lt, -1, za, zb, 7.5f, (int)za % 3 == 0 ? mRender : mBrickYellow, Shop.Shuttered);
        ShopUnit(k, p, lt, -1, 80f, 86f, 7.5f, mRender, Shop.ChipShop);
        BB(k[mBrickYellow], -135f, 0, 92f, -107.25f, 7.5f, 100f);           // side-road corner blocks
        BB(k[mBrickYellow], -135f, 0, 108f, -107.25f, 7.5f, 116f);

        // Sodium lamps both sides, every 20 m on each, offset: the brightest, most exposed stretch.
        foreach (float z in new[] { 62f, 82f, 102f, 121f }) StreetLight(k, lt, new Vector3(-84.95f, 0.12f, z), Vector3.left);
        foreach (float z in new[] { 72f, 92f, 112f, 132f }) StreetLight(k, lt, new Vector3(-92.55f, 0.12f, z), Vector3.right);
        StreetLight(k, lt, new Vector3(-104f, 0.12f, 107.75f), Vector3.back, 6f, 45f);

        BusShelter(k, new Vector3(-84.3f, 0.12f, 95f));
        PhoneBox(k, new Vector3(-84.35f, 0.12f, 66.4f));
        foreach (float z in new[] { 58.5f, 60.5f, 76.5f, 78.5f, 86.5f, 88.5f })
            k[mFascia].Cyl(new Vector3(-84.95f, 0.12f, z), new Vector3(-84.95f, 1.0f, z), 0.1f, 8);
        foreach (float z in new[] { 79f, 81f, 87f })
            k[mFascia].Cyl(new Vector3(-92.6f, 0.12f, z), new Vector3(-92.6f, 1.0f, z), 0.1f, 8);

        // Parked cars; the one at z 118 is the one to hide beside.
        int c = 1;
        foreach (float z in new[] { 61f, 74.5f, 89f, 118f, 130.5f }) Car(k, new Vector3(-91.1f, 0, z), 180f, carPaints[c++ % 5]);
        foreach (float z in new[] { 68.5f, 80f }) Car(k, new Vector3(-86.35f, 0, z), 0f, carPaints[c++ % 5]);
        HidingPlace("HighStreet_UnderParkedCar", new Vector3(-91.35f, 0.55f, 118f), new Vector3(2.4f, 1.1f, 4.6f), 0.15f);

        // The builder's skip, in the road outside the scaffolded shop: climb in and crouch.
        Skip(k, new Vector3(-86.9f, 0, 102.8f), 0f, true);

        // Road closed at the top: the scaffold is the way on.
        for (float x = -95.1f; x < -84.4f; x += 2.2f)
        {
            BB(k[mFrame], x, 0.55f, 138.95f, x + 2.0f, 0.85f, 139.05f);
            BB(k[mFascia], x, 0.25f, 138.95f, x + 2.0f, 0.4f, 139.05f);
            BB(k[mSteel], x + 0.05f, 0.12f, 138.7f, x + 0.12f, 1.0f, 139.3f);
        }
        Text(p, "ROAD CLOSED", new Vector3(-89.5f, 1.35f, 138.95f), Vector3.back, 0.3f, new Color(0.85f, 0.85f, 0.85f));
        BB(k[mFrame], -91.2f, 1.1f, 138.97f, -87.8f, 1.6f, 139.0f);

        WallLine("HighStreetSouth", new Vector3(-95.3f, 0, 54.8f), new Vector3(-82.2f, 0, 54.8f));
        WallLine("HighStreetClosed", new Vector3(-95.3f, 0, 139f), new Vector3(-84.2f, 0, 139f));
        WallLine("SideRoad", new Vector3(-95.45f, 0, 100f), new Vector3(-95.45f, 0, 108f));
        k.Flush();
    }

    enum Shop { Shuttered, ChipShop, RecessedDoor, UnderRepair }

    /// <summary>
    /// One shop unit with a flat over above. side +1: east row (facade x -82.25 facing west, 15 m deep);
    /// -1: west row (facade x -95.25 facing east, 12 m deep).
    /// </summary>
    static void ShopUnit(Kit k, Transform p, Transform lt, int side, float za, float zb, float height, Material mass, Shop kind)
    {
        float facade = side > 0 ? -82.25f : -95.25f, depth = side > 0 ? 15f : 12f;
        float F(float off) => facade - side * off;   // off > 0 is out over the pavement
        void FB(MB mb, float o0, float o1, float y0, float y1, float z0, float z1) => BB(mb, F(o0), y0, z0, F(o1), y1, z1);
        var normal = new Vector3(-side, 0, 0);

        if (kind == Shop.RecessedDoor)
        {
            const float r0 = 72.2f, r1 = 73.8f, rd = 1.3f, rh = 2.6f;
            FB(k[mass], -rd, -depth, 0, height, za, zb);
            FB(k[mass], 0, -rd, 0, height, za, r0);
            FB(k[mass], 0, -rd, 0, height, r1, zb);
            FB(k[mass], 0, -rd, rh, height, r0, r1);
            FB(k[mTile], 0, -rd, -0.1f, 0.13f, r0, r1);
            FB(k[mDoorDark], -rd + 0.04f, -rd, 0.13f, 2.4f, r0 + 0.2f, r1 - 0.2f);
            FB(k[mGlassDark], -0.6f, -0.64f, 0.5f, 2.4f, r0, r0 + 0.02f);
            FB(k[mShutter], 0.08f, 0, 0.12f, 2.9f, za + 0.35f, r0 - 0.15f);
            FB(k[mShutter], 0.08f, 0, 0.12f, 2.9f, r1 + 0.15f, zb - 0.35f);
            HidingPlace("HighStreet_RecessedDoorway", new Vector3(F(-rd / 2), 1.0f, (r0 + r1) / 2), new Vector3(rd, 2.0f, r1 - r0), 0.15f);
        }
        else FB(k[mass], 0, -depth, 0, height, za, zb);

        FB(k[mRender], 0.12f, 0, 0.12f, 3.0f, za, za + 0.35f);
        FB(k[mRender], 0.12f, 0, 0.12f, 3.0f, zb - 0.35f, zb);
        FB(k[mStone], 0.06f, -0.3f, height, height + 0.12f, za, zb);

        if (kind == Shop.ChipShop)
        {
            // Cold fluorescent white: the only colour on the street that isn't sodium.
            FB(k[mFascia], 0.05f, 0, 0.12f, 0.5f, za + 0.35f, zb - 0.35f);
            FB(k[mChipGlow], 0.02f, 0, 0.5f, 2.75f, za + 0.4f, zb - 0.4f);
            foreach (float z in new[] { za + 2.2f, za + 3.9f }) FB(k[mFrame], 0.05f, 0, 0.5f, 2.75f, z - 0.04f, z + 0.04f);
            FB(k[mChipSign], 0.22f, 0.02f, 2.95f, 3.55f, za + 0.3f, zb - 0.3f);
            FB(k[mFascia], 0.24f, 0.0f, 2.88f, 2.95f, za + 0.2f, zb - 0.2f);
            FB(k[mFascia], 0.24f, 0.0f, 3.55f, 3.62f, za + 0.2f, zb - 0.2f);
            Text(p, "FISH & CHIPS", new Vector3(F(0.225f), 3.25f, (za + zb) / 2), normal, 0.36f, new Color(0.05f, 0.08f, 0.14f));
            foreach (float z in new[] { za + 1.5f, zb - 1.5f })
            {
                var l = MakeLight(lt, "ChipShop", LightType.Spot, new Vector3(F(0.35f), 2.8f, z), Quaternion.LookRotation(normal * 1f + Vector3.down * 0.9f),
                    Fluorescent, 80f, 14f, 125f, 70f);
                if (z < (za + zb) / 2) Shadowed(l);
            }
            MakeLight(lt, "ChipShop_Glow", LightType.Point, new Vector3(F(0.6f), 1.6f, (za + zb) / 2), Quaternion.identity, Fluorescent, 3f, 6f);
        }
        else if (kind != Shop.RecessedDoor)
            FB(k[mShutter], 0.08f, 0, 0.12f, 2.9f, za + 0.35f, zb - 0.35f);
        if (kind != Shop.ChipShop) FB(k[mFascia], 0.18f, 0, 2.9f, 3.6f, za + 0.1f, zb - 0.1f);

        // Upstairs windows; three storeys on the scaffolded building.
        int n = Mathf.Max(1, Mathf.RoundToInt((zb - za) / 3f));
        var rows = height > 9f ? new[] { 4.3f, 6.9f } : new[] { 4.3f };
        foreach (float y in rows)
            for (int i = 0; i < n; i++)
            {
                float wz = za + (zb - za) * (i + 0.5f) / n;
                FB(k[mGlassDark], 0.03f, 0, y, y + 1.6f, wz - 0.55f, wz + 0.55f);
                FB(k[mStone], 0.1f, 0, y - 0.1f, y, wz - 0.65f, wz + 0.65f);
            }
    }

    static void BusShelter(Kit k, Vector3 c)
    {
        // Glass back to the road and glass at one end, open to the shops and at the other end: seen from two sides.
        float x0 = c.x - 0.7f, x1 = c.x + 0.7f, z0 = c.z - 2f, z1 = c.z + 2f;
        BB(k[mShelterGlass], x0 - 0.03f, c.y + 0.15f, z0, x0 + 0.03f, c.y + 2.25f, z1);
        BB(k[mShelterGlass], x0, c.y + 0.15f, z0 - 0.03f, x1, c.y + 2.25f, z0 + 0.03f);
        foreach (var (x, z) in new[] { (x0, z0), (x0, z1), (x1, z0), (x1, z1) })
            BB(k[mSteel], x - 0.04f, c.y, z - 0.04f, x + 0.04f, c.y + 2.3f, z + 0.04f);
        BB(k[mSteel], x0 - 0.08f, c.y + 2.3f, z0 - 0.08f, x1 + 0.08f, c.y + 2.4f, z1 + 0.08f);
        BB(k[mSteel], x0 + 0.08f, c.y + 0.48f, z0 + 0.4f, x0 + 0.4f, c.y + 0.53f, z1 - 0.4f);
        HidingPlace("HighStreet_BusShelter_Poor", new Vector3(c.x, 1.0f, c.z), new Vector3(1.4f, 2.0f, 4.0f), 0.5f);
    }

    static void PhoneBox(Kit k, Vector3 c)
    {
        float h = 0.5f;
        foreach (var (dx, dz) in new[] { (-h, -h), (-h, h), (h, -h), (h, h) })
            BB(k[mPhoneRed], c.x + dx - 0.07f, c.y, c.z + dz - 0.07f, c.x + dx + 0.07f, c.y + 2.4f, c.z + dz + 0.07f);
        BB(k[mPhoneRed], c.x - h - 0.05f, c.y + 2.4f, c.z - h - 0.05f, c.x + h + 0.05f, c.y + 2.65f, c.z + h + 0.05f);
        BB(k[mPhoneRed], c.x - h, c.y, c.z - h, c.x + h, c.y + 0.15f, c.z + h);
        BB(k[mGlassDark], c.x - h, c.y + 0.6f, c.z - 0.43f, c.x - h + 0.02f, c.y + 2.2f, c.z + 0.43f);
        BB(k[mGlassDark], c.x + h - 0.02f, c.y + 0.6f, c.z - 0.43f, c.x + h, c.y + 2.2f, c.z + 0.43f);
        BB(k[mGlassDark], c.x - 0.43f, c.y + 0.6f, c.z - h, c.x + 0.43f, c.y + 2.2f, c.z - h + 0.02f);
        BB(k[mGlassDark], c.x - 0.43f, c.y + 0.6f, c.z + h - 0.02f, c.x + 0.43f, c.y + 2.2f, c.z + h);
    }

    /// <summary>An open builder's skip, 1.8 x 3.6 x 1.4 m. With <paramref name="enterable"/>, a climb-in link and a dark zone inside.</summary>
    static void Skip(Kit k, Vector3 c, float yaw, bool enterable)
    {
        RB(k[mSkip], c, yaw, new Vector3(0, 0.08f, 0), new Vector3(1.8f, 0.16f, 3.6f));
        RB(k[mSkip], c, yaw, new Vector3(-0.87f, 0.7f, 0), new Vector3(0.06f, 1.4f, 3.6f));
        RB(k[mSkip], c, yaw, new Vector3(0.87f, 0.7f, 0), new Vector3(0.06f, 1.4f, 3.6f));
        RB(k[mSkip], c, yaw, new Vector3(0, 0.7f, -1.77f), new Vector3(1.8f, 1.4f, 0.06f));
        RB(k[mSkip], c, yaw, new Vector3(0, 0.7f, 1.77f), new Vector3(1.8f, 1.4f, 0.06f));
        RB(k[mBallast], c, yaw, new Vector3(0.3f, 0.25f, -1.0f), new Vector3(1.0f, 0.18f, 1.2f));
        if (!enterable) return;
        var q = Quaternion.Euler(0, yaw, 0);
        Vector3 W(float x, float y, float z) => c + q * new Vector3(x, y, z);
        LinkKind(PathLinkAt("Skip", "Climb", c + Vector3.up * 0.75f, new Vector3(2.2f, 1.6f, 3.8f), true, 2.4f, W(0.7f, 1.55f, 0.3f),
            W(1.45f, 0.02f, 0.3f), W(1.0f, 1.55f, 0.3f), W(0.3f, 1.55f, 0.3f), W(-0.1f, 0.18f, 0.3f)), "skip");
        HidingPlace("HighStreet_InsideSkip", c + Vector3.up * 0.75f, new Vector3(1.6f, 1.5f, 3.4f), 0.1f, yaw);
    }

    // ------------------------------------------------------------------ 6. Scaffolding, flat roof, service yard

    static void BuildScaffolding(Transform p)
    {
        var k = new Kit(p);
        var lt = Child(p, "Lights");
        const float xi = -82.55f, xo = -83.85f, xm = -83.2f;

        // Tube scaffold on the east facade, z 108-128: standards every 2 m; the last bay stands on the flat roof.
        for (float z = 108; z <= 128.01f; z += 2)
        {
            float baseY = z > 126.5f ? 3.62f : 0.12f;
            foreach (float x in new[] { xi, xo }) k[mGalv].Cyl(new Vector3(x, baseY, z), new Vector3(x, 7.4f, z), 0.024f, 6);
            foreach (float y in new[] { 2f, 4f, 6f })
                if (y > baseY) k[mGalv].Strut(new Vector3(xi + 0.1f, y - 0.06f, z), new Vector3(xo - 0.1f, y - 0.06f, z), 0.04f);
        }
        foreach (float x in new[] { xi, xo })
            foreach (float y in new[] { 2f, 4f, 6f, 6.55f, 7.1f })
            {
                if (x == xi && y > 6.2f) continue;
                float zEnd = y < 3.7f ? 126f : 128f;
                k[mGalv].Strut(new Vector3(x, y - 0.1f, 108f), new Vector3(x, y - 0.1f, zEnd), 0.045f);
            }
        // Boards: lifts at 2 and 4 m (hatch at the ladder) and the top lift at 6 m, z 108-126; the last 2 m bay is open.
        foreach (float y in new[] { 2f, 4f, 6f })
        {
            BB(k[mScaffBoard], xi - 0.02f, y - 0.05f, 109.4f, xo + 0.02f, y, 126f);
            if (y > 5f) BB(k[mScaffBoard], xi - 0.02f, y - 0.05f, 108f, xi - 0.55f, y, 109.4f);
        }
        BB(k[mScaffBoard], xo - 0.02f, 6f, 108f, xo + 0.03f, 6.18f, 126f);   // toe board
        // Keep the player on the boards: outer guard and the south end; the far end is the drop.
        InvisibleWall("ScaffoldOuter", new Vector3(xo - 0.08f, 6.9f, 117f), new Vector3(0.12f, 1.8f, 18.2f));
        InvisibleWall("ScaffoldSouthEnd", new Vector3(xm, 6.9f, 107.9f), new Vector3(1.6f, 1.8f, 0.12f));

        // Ladder up three lifts, inside the hoarding at z 108.7.
        foreach (float x in new[] { xm - 0.22f, xm + 0.22f }) k[mGalv].Cyl(new Vector3(x, 0.12f, 108.7f), new Vector3(x, 7.0f, 108.7f), 0.025f, 6);
        for (float y = 0.4f; y < 6.9f; y += 0.3f) k[mGalv].Strut(new Vector3(xm - 0.22f, y, 108.7f), new Vector3(xm + 0.22f, y, 108.7f), 0.022f);
        HunterLink(LinkKind(PathLink("ScaffoldLadder", "Climb", new Vector3(xm, 3.4f, 108.75f), new Vector3(1.2f, 6.9f, 0.8f), true, 2.2f,
            new Vector3(xm, 0.14f, 108.25f), new Vector3(xm, 6.02f, 108.25f), new Vector3(xm, 6.02f, 109.9f)), "scaffold"),
            new Vector3(-84.2f, 0.12f, 108.5f), new Vector3(xm, 6.02f, 109.9f), true);   // hunters start from the hoarding gap
        // The drop through the open last bay onto the flat roof.
        HunterLink(LinkKind(PathLink("ScaffoldGap", "Drop", new Vector3(xm, 6.8f, 126.2f), new Vector3(1.4f, 1.6f, 1.0f), false, 4f,
            new Vector3(xm, 6.02f, 125.6f), new Vector3(xm, 6.02f, 126.7f), new Vector3(xm, 3.64f, 127.3f)), "drop"),
            new Vector3(xm, 6.02f, 125.6f), new Vector3(xm, 3.64f, 127.3f), false);

        // Hoarding along the pavement, with a way in at the south end; behind it is dark.
        BB(k[mPlywood], -84.5f, 0.12f, 109.2f, -84.4f, 2.5f, 126f);
        BB(k[mPlywood], -84.5f, 0.12f, 107.9f, -82.25f, 2.5f, 108.0f);
        foreach (float z in new[] { 111f, 114f, 117f, 120f, 123f })
            BB(k[mFrame], -84.52f, 1.0f, z, -84.5f, 1.8f, z + 1.2f);
        HidingPlace("Scaffold_BehindHoarding", new Vector3(-83.35f, 1.0f, 117.4f), new Vector3(2.0f, 2.0f, 17.2f), 0.12f);

        // The single-storey shop at z 126-145, its front out to x -84.2: flat roof at 3.6 m.
        BB(k[mBrickYellow], -84.2f, 0, 126, -67.25f, 3.6f, 145);
        BB(k[mFascia], -84.21f, 3.6f, 126, -67.25f, 3.63f, 145);
        BB(k[mShutter], -84.28f, 0.12f, 126.4f, -84.2f, 2.9f, 144.6f);
        BB(k[mFascia], -84.35f, 2.9f, 126.1f, -84.2f, 3.5f, 144.9f);
        BB(k[mStone], -84.25f, 3.6f, 126f, -83.9f, 4.0f, 145f);
        BB(k[mStone], -84.2f, 3.6f, 144.7f, -67.25f, 4.0f, 145f);
        BB(k[mStone], -67.55f, 3.6f, 126f, -67.25f, 3.9f, 144.7f);
        BB(k.Visual(mWater), -80f, 3.63f, 129f, -76.5f, 3.636f, 132.5f);
        BB(k.Visual(mWater), -73f, 3.63f, 137f, -70.2f, 3.636f, 141.5f);
        BB(k[mSteel], -78f, 3.63f, 138f, -76.6f, 4.6f, 139.4f);   // roof vent
        InvisibleWall("RoofFront", new Vector3(-84.05f, 4.6f, 135.5f), new Vector3(0.3f, 2f, 19f));
        InvisibleWall("RoofNorth", new Vector3(-75.7f, 4.6f, 144.85f), new Vector3(17f, 2f, 0.3f));
        InvisibleWall("RoofBack", new Vector3(-67.4f, 4.6f, 135.5f), new Vector3(0.3f, 2f, 19f));
        // Off the back onto a lean-to and down into the service yard.
        BB(k[mFascia], -67.25f, 1.8f, 134f, -65.4f, 1.92f, 138f);
        foreach (float z in new[] { 134.1f, 137.9f }) k[mSteel].Cyl(new Vector3(-65.5f, 0, z), new Vector3(-65.5f, 1.8f, z), 0.04f, 6);
        HunterLink(LinkKind(PathLink("RoofEdge", "Drop", new Vector3(-67.9f, 4.3f, 136f), new Vector3(1.4f, 1.4f, 3.2f), false, 3.6f,
            new Vector3(-68.2f, 3.64f, 136f), new Vector3(-67.0f, 3.95f, 136f), new Vector3(-66.3f, 1.94f, 136f), new Vector3(-64.8f, 0.02f, 136f)), "drop"),
            new Vector3(-68.2f, 3.64f, 136f), new Vector3(-64.8f, 0.02f, 136f), false);
        BuildYard(k, p, lt);
        k.Flush();
    }

    static void BuildYard(Kit k, Transform p, Transform lt)
    {
        BB(k[mConcrete], -67.25f, -0.1f, 126, -50, 0.0f, 152.3f);
        BB(k.Visual(mWater), -62f, 0.0f, 140f, -58.4f, 0.005f, 143.5f);
        BB(k[mBrickYellow], -67.25f, 0, 125.75f, -50, 2.5f, 126);
        BB(k[mBrickYellow], -50, 0, 126, -49.75f, 2.5f, 152.25f);
        BB(k[mBrickYellow], -67.25f, 0, 152, -60.75f, 2.5f, 152.25f);
        BB(k[mBrickYellow], -56.25f, 0, 152, -50, 2.5f, 152.25f);
        BB(k[mBrickYellow], -67.5f, 0, 145, -67.25f, 2.5f, 152);
        // A dim light over the shop's back door.
        k[mBulkhead].Box(new Vector3(-67.18f, 2.65f, 141f), new Vector3(0.06f, 0.14f, 0.26f));
        MakeLight(lt, "Yard door light", LightType.Point, new Vector3(-66.9f, 2.6f, 141f), Quaternion.identity, Tungsten, 1.6f, 6f);
        BB(k[mDoorDark], -67.27f, 0, 140.3f, -67.2f, 2.1f, 141.5f);
        // Garage with its up-and-over door half open: crouch under it. The door's lower edge (1.6 m) sits just under a
        // hunter's eyes, so one at the door can see in: it hides you by being dark, not by being sealed.
        BB(k[mBrickYellow], -55.25f, 0, 129.75f, -50, 2.4f, 130f);
        BB(k[mBrickYellow], -55.25f, 0, 133.3f, -50, 2.4f, 133.55f);
        BB(k[mFascia], -55.4f, 2.4f, 129.65f, -50, 2.55f, 133.65f);
        BB(k[mBrickYellow], -55.25f, 2.1f, 130f, -55.0f, 2.4f, 133.3f);
        BB(k[mFrame], -55.35f, 1.6f, 130.05f, -55.25f, 2.1f, 133.25f);
        BB(k[mConcrete], -55.25f, -0.1f, 130f, -50f, 0.04f, 133.3f);
        BB(k[mFence], -51.2f, 0.04f, 130.4f, -50.3f, 0.9f, 131.4f);
        HidingPlace("Yard_HalfOpenGarage", new Vector3(-52.6f, 1.0f, 131.65f), new Vector3(4.6f, 2.0f, 3.1f), 0.05f);
        WheelieBin(k, new Vector3(-63f, 0, 127f), 0, mBinBlack);
        WheelieBin(k, new Vector3(-62.2f, 0, 127f), 0, mBinBlack);
        for (int i = 0; i < 3; i++) BB(k[mWood], -66.6f, 0.15f * i, 147.5f, -65.4f, 0.15f * i + 0.12f, 148.7f);
        // Sodium lamp up on the ring-road verge, over the subway entrance.
        StreetLight(k, lt, new Vector3(-62.8f, 0, 156f), Vector3.right, 6f, 50f, 16f);
    }

    // ------------------------------------------------------------------ 7. Underpass

    static void BuildUnderpass(Transform p)
    {
        var k = new Kit(p);
        var lt = Child(p, "Lights");
        const float x0 = -60.25f, x1 = -56.75f, floor = -3f, ceil = -0.4f;
        // Ramps down (z 152.25-162) and up (z 202-211.75), retaining walls with a parapet above ground.
        Ramp(k[mConcrete], new Vector3(-58.5f, 0.0f, 152.25f), new Vector3(-58.5f, floor, 162f), 3.5f);
        Ramp(k[mConcrete], new Vector3(-58.5f, floor, 202f), new Vector3(-58.5f, 0.05f, 211.75f), 3.5f);
        foreach (var (za, zb) in new[] { (152.25f, 162f), (202f, 211.75f) })
        {
            BB(k[mConcrete], x0 - 0.5f, floor - 0.2f, za, x0, 1.0f, zb);
            BB(k[mConcrete], x1, floor - 0.2f, za, x1 + 0.5f, 1.0f, zb);
        }
        // The subway: 40 m, tiled walls, one failing strip light, standing water.
        BB(k[mConcrete], x0, floor - 0.3f, 162, x1, floor, 202);
        BB(k[mTile], x0 - 0.25f, floor, 162, x0, ceil, 202);
        BB(k[mTile], x1, floor, 162, x1 + 0.25f, ceil, 202);
        BB(k[mConcrete], x0 - 0.5f, ceil, 161.75f, x1 + 0.5f, -0.1f, 202.25f);
        BB(k[mConcrete], x0 - 0.5f, ceil, 161.75f, x1 + 0.5f, 1.0f, 162f);    // portal headwalls
        BB(k[mConcrete], x0 - 0.5f, ceil, 202f, x1 + 0.5f, 1.0f, 202.25f);
        BB(k[mFascia], x0 - 0.01f, floor, 162, x0, floor + 0.3f, 202);         // grime line along the skirting
        BB(k[mFascia], x1, floor, 162, x1 + 0.01f, floor + 0.3f, 202);
        foreach (var (za, zb, xa, xb) in new[] { (165.5f, 171f, -60.1f, -57.3f), (175.5f, 186.5f, -59.9f, -56.9f), (190.5f, 197f, -60.2f, -58.1f), (156f, 159f, -59.6f, -57.5f) })
        {
            float y = za > 162 && za < 202 ? floor : floor + (159f - za) / 9.75f * 3f;
            BB(k.Visual(mWater), xa, y, za, xb, y + 0.012f, zb);
        }
        foreach (float z in new[] { 170f, 194f })   // dead fittings
        {
            BB(k[mSteel], -58.62f, ceil - 0.05f, z - 0.65f, -58.38f, ceil, z + 0.65f);
            BB(k[mGlassDark], -58.56f, ceil - 0.08f, z - 0.6f, -58.44f, ceil - 0.05f, z + 0.6f);
        }
        BB(k[mSteel], -58.62f, ceil - 0.05f, 181.35f, -58.38f, ceil, 182.65f);
        var tube = Glow(p, "StripLight_Tube", mTube, new Vector3(-58.5f, ceil - 0.075f, 182f), new Vector3(0.1f, 0.05f, 1.2f));
        var strip = MakeLight(lt, "StripLight", LightType.Spot, new Vector3(-58.5f, ceil - 0.15f, 182f), Quaternion.Euler(90, 0, 0),
            new Color(0.85f, 0.93f, 1f), 60f, 16f, 155f, 110f);
        var fl = tube.transform.parent.gameObject.AddComponent<FlickerLight>();
        var so = new UnityEditor.SerializedObject(fl);
        SetArray(so.FindProperty("lights"), new Object[] { strip });
        SetArray(so.FindProperty("glows"), new Object[] { tube });
        so.ApplyModifiedPropertiesWithoutUndo();

        // The ring road over the subway, with crash barriers; the player never gets up here.
        BB(k[mTarmac], -110, -0.1f, 164, -10, 0f, 200);
        foreach (float z in new[] { 163.9f, 200.1f })
        {
            for (float x = -108; x <= -12; x += 4) BB(k[mGalv], x - 0.05f, 0, z - 0.05f, x + 0.05f, 0.7f, z + 0.05f);
            BB(k[mGalv], -110, 0.45f, z - 0.08f, -10, 0.7f, z + 0.08f);
        }
        StreetLight(k, lt, new Vector3(-54.4f, 0, 210.6f), Vector3.left, 6f, 50f, 16f);
        k.Flush();
    }

    /// <summary>A walkable slab from <paramref name="a"/> (top surface) to <paramref name="b"/>, <paramref name="width"/> wide.</summary>
    static void Ramp(MB mb, Vector3 a, Vector3 b, float width, float thickness = 0.25f)
    {
        var d = b - a;
        var q = Quaternion.LookRotation(d.normalized);
        var c = (a + b) / 2 - (q * Vector3.up) * thickness / 2;
        mb.Box(c, new Vector3(width, thickness, d.magnitude + 0.05f), q);
    }

    // ------------------------------------------------------------------ 8. Railway footbridge

    static void BuildFootbridge(Transform p)
    {
        var k = new Kit(p);
        var lt = Child(p, "Lights");
        const float bx0 = -59.75f, bx1 = -57.25f, bxm = -58.5f, deck = 5.55f;

        // Forecourt between the subway exit and the steps, fenced in.
        BB(k[mConcrete], -64f, -0.1f, 211.75f, -53f, 0.05f, 225.5f);
        Palisade(k, new Vector3(-64f, 0, 211.75f), new Vector3(-64f, 0, 225.5f), 2.4f);
        Palisade(k, new Vector3(-53f, 0, 211.75f), new Vector3(-53f, 0, 225.5f), 2.4f);
        // Either side of the ramp head the forecourt's south edge is open to the ground behind the ring road's
        // crash barrier: off the hunters' NavMesh, a pocket they could stand at the edge of and never reach. Shut.
        WallLine("ForecourtSouthWest", new Vector3(-64f, 0, 211.75f), new Vector3(-60.75f, 0, 211.75f));
        WallLine("ForecourtSouthEast", new Vector3(-56.25f, 0, 211.75f), new Vector3(-53f, 0, 211.75f));

        // Steps up: two flights of 16 with a landing, open underneath.
        Stair(k, new Vector3(bxm, 0.05f, 214f), 2.75f, 4.8f, 2.5f);
        BB(k[mConcrete], bx0, 2.6f, 218.8f, bx1, 2.8f, 220.3f);
        Stair(k, new Vector3(bxm, 2.8f, 220.3f), 2.75f, 4.8f, 2.5f);
        foreach (var (x, z) in new[] { (bx0, 218.9f), (bx1, 218.9f), (bx0, 220.2f), (bx1, 220.2f), (bx0, 225f), (bx1, 225f) })
            k[mSteel].Cyl(new Vector3(x, 0, z), new Vector3(x, z > 224 ? deck - 0.2f : 2.6f, z), 0.08f, 8);
        HidingPlace("UnderBridgeSteps", new Vector3(bxm, 1.15f, 222.4f), new Vector3(2.5f, 2.3f, 3.9f), 0.08f);

        // Deck: 30 m over four tracks, chain-link both sides, a torn gap halfway on the east side.
        BB(k[mConcrete], bx0, deck - 0.2f, 225.1f, bx1, deck, 255f);
        BB(k[mSteel], bx0 - 0.15f, deck - 0.95f, 225.1f, bx0 + 0.1f, deck + 0.1f, 255f);
        BB(k[mSteel], bx1 - 0.1f, deck - 0.95f, 225.1f, bx1 + 0.15f, deck + 0.1f, 255f);
        BB(k[mConcrete], -61f, -0.1f, 224.6f, -56f, deck - 0.2f, 225.6f);    // abutments
        BB(k[mConcrete], -61f, -0.1f, 254.6f, -56f, deck - 0.2f, 255.6f);
        BB(k[mConcrete], -59.4f, 0f, 239.4f, -57.6f, deck - 0.95f, 240.6f);  // pier in the six-foot
        ChainFence(k, bx0, deck, 225.1f, 255f, 2.4f);
        ChainFence(k, bx1, deck, 225.1f, 239.3f, 2.4f);
        ChainFence(k, bx1, deck, 240.7f, 255f, 2.4f);
        var torn = Quaternion.Euler(0, 0, -28f);
        k[mChainLink].Box(new Vector3(bx1 + 0.35f, deck + 0.9f, 240.0f), new Vector3(0.02f, 1.4f, 1.3f), torn);
        // Far end locked off: the gap is the way.
        BB(k[mPalisade], bx0, deck, 251.9f, bx1, deck + 2.4f, 252.0f);
        for (float x = bx0 + 0.1f; x < bx1; x += 0.18f) BB(k[mPalisade], x - 0.03f, deck, 251.85f, x + 0.03f, deck + 2.6f, 252.05f);

        // Ladder down the outside of the girder from the gap to the six-foot between the track pairs.
        foreach (float z in new[] { 239.78f, 240.22f }) k[mGalv].Cyl(new Vector3(-56.95f, 0.1f, z), new Vector3(-56.95f, deck + 1.0f, z), 0.025f, 6);
        for (float y = 0.4f; y < deck + 0.9f; y += 0.3f) k[mGalv].Strut(new Vector3(-56.95f, y, 239.78f), new Vector3(-56.95f, y, 240.22f), 0.022f);
        HunterLink(LinkKind(PathLink("FenceGap", "Climb", new Vector3(-57.1f, deck + 0.8f, 240f), new Vector3(1.1f, 1.6f, 1.6f), false, 2.2f,
            new Vector3(-57.85f, deck + 0.02f, 240f), new Vector3(-56.75f, deck + 0.2f, 240f), new Vector3(-56.75f, 0.12f, 240f), new Vector3(-56.1f, 0.12f, 240f)), "bridge"),
            new Vector3(-57.85f, deck + 0.02f, 240f), new Vector3(-56.1f, 0.12f, 240f), false);

        // Lamps at each end of the deck; the middle, with the gap, is dark.
        foreach (float z in new[] { 228f, 251f })
        {
            BB(k[mSteel], bx0 - 0.05f, deck + 2.4f, z - 0.05f, bx0 + 0.45f, deck + 2.5f, z + 0.05f);
            k[mSodiumLens].Box(new Vector3(bx0 + 0.35f, deck + 2.38f, z), new Vector3(0.2f, 0.04f, 0.3f));
            Shadowed(MakeLight(lt, "Deck lamp", LightType.Spot, new Vector3(bx0 + 0.35f, deck + 2.3f, z), Quaternion.Euler(90, 0, 0), Sodium, 60f, 12f, 140f, 80f));
        }

        BuildRailway(k, lt);
        k.Flush();
    }

    /// <summary>One straight flight of 16 risers along +z: visual treads, an invisible ramp to walk on, handrails above.</summary>
    static void Stair(Kit k, Vector3 bottom, float rise, float run, float width)
    {
        const int n = 16;
        float r = rise / n, t = run / n;
        for (int i = 0; i < n; i++)
            BB(k.Visual(mConcrete), bottom.x - width / 2, bottom.y + (i + 1) * r - 0.06f, bottom.z + i * t, bottom.x + width / 2, bottom.y + (i + 1) * r, bottom.z + (i + 1) * t);
        var top = bottom + new Vector3(0, rise, run);
        foreach (float s in new[] { -1f, 1f })
        {
            var o = new Vector3(s * (width / 2 - 0.05f), 0, 0);
            k[mSteel].Strut(bottom + o - Vector3.up * 0.15f, top + o - Vector3.up * 0.15f, 0.08f, 0.3f);
            k.Visual(mSteel).Strut(bottom + o + Vector3.up * 1.0f, top + o + Vector3.up * 1.0f, 0.05f);
            StairCollider($"StairSide_{bottom.z:0}_{s}", bottom + o * 1.04f + Vector3.up * 0.7f, top + o * 1.04f + Vector3.up * 0.7f, 0.1f, 1.2f);
        }
        var slope = (top - bottom).normalized;
        // Run the ramp a little past both ends (buried in the floor and the landing) so it meets them without a lip.
        StairCollider($"StairRamp_{bottom.z:0}", bottom + Vector3.up * 0.04f - slope * 0.5f, top + Vector3.up * 0.04f + slope * 0.3f, width, 0.1f, IgnoreRaycast);
    }

    static void StairCollider(string name, Vector3 a, Vector3 b, float width, float thickness, int layer = 0)
    {
        var go = new GameObject(name) { layer = layer };
        go.transform.SetParent(stairRoot, false);
        var d = b - a;
        var q = Quaternion.LookRotation(d.normalized);
        go.transform.SetPositionAndRotation((a + b) / 2 - (q * Vector3.up) * thickness / 2, q);
        go.AddComponent<BoxCollider>().size = new Vector3(width, thickness, d.magnitude);
    }

    static void ChainFence(Kit k, float x, float y, float z0, float z1, float h)
    {
        BB(k[mChainLink], x - 0.01f, y, z0, x + 0.01f, y + h, z1);
        for (float z = z0; z <= z1 + 0.01f; z += 2.5f) BB(k[mSteel], x - 0.04f, y, z - 0.04f, x + 0.04f, y + h + 0.05f, z + 0.04f);
        BB(k[mSteel], x - 0.04f, y, z1 - 0.08f, x + 0.04f, y + h + 0.05f, z1);
        k[mSteel].Strut(new Vector3(x, y + h, z0), new Vector3(x, y + h, z1), 0.04f);
    }

    /// <summary>Steel palisade between two ground points (straight, along x or z).</summary>
    static void Palisade(Kit k, Vector3 a, Vector3 b, float h, float gapFrom = 0, float gapTo = 0)
    {
        bool alongX = Mathf.Abs(b.x - a.x) > Mathf.Abs(b.z - a.z);
        float s0 = alongX ? Mathf.Min(a.x, b.x) : Mathf.Min(a.z, b.z), s1 = alongX ? Mathf.Max(a.x, b.x) : Mathf.Max(a.z, b.z);
        float c = alongX ? a.z : a.x;
        void Seg(float u0, float u1)
        {
            if (u1 - u0 < 0.05f) return;
            if (alongX) { BB(k[mPalisade], u0, 0.3f, c - 0.03f, u1, 0.42f, c + 0.03f); BB(k[mPalisade], u0, h - 0.45f, c - 0.03f, u1, h - 0.33f, c + 0.03f); }
            else { BB(k[mPalisade], c - 0.03f, 0.3f, u0, c + 0.03f, 0.42f, u1); BB(k[mPalisade], c - 0.03f, h - 0.45f, u0, c + 0.03f, h - 0.33f, u1); }
            for (float u = u0 + 0.06f; u < u1; u += 0.16f)
            {
                if (alongX) BB(k[mPalisade], u - 0.035f, 0, c - 0.01f, u + 0.035f, h, c + 0.05f);
                else BB(k[mPalisade], c - 0.01f, 0, u - 0.035f, c + 0.05f, h, u + 0.035f);
            }
        }
        if (gapTo > gapFrom) { Seg(s0, gapFrom); Seg(gapTo, s1); } else Seg(s0, s1);
    }

    static void BuildRailway(Kit k, Transform lt)
    {
        const float rx0 = -100f, rx1 = 10f;
        BB(k[mBallast], -140, -0.1f, 225.5f, 30, 0.08f, 254.5f);
        foreach (float zc in new[] { 230f, 234f, 245f, 249f })
        {
            for (float x = rx0; x < rx1; x += 0.65f) BB(k[mSleeper], x - 0.13f, 0.08f, zc - 1.3f, x + 0.13f, 0.2f, zc + 1.3f);
            foreach (float s in new[] { -0.717f, 0.717f }) BB(k[mRail], rx0, 0.2f, zc + s - 0.035f, rx1, 0.35f, zc + s + 0.035f);
        }
        BB(k[mConcrete], rx0, 0.08f, 236.2f, rx1, 0.12f, 242.8f);   // the six-foot walkway
        // Cable trough along the six-foot.
        BB(k[mConcrete], rx0, 0.12f, 237.0f, rx1, 0.3f, 237.4f);
        Palisade(k, new Vector3(rx0, 0, 225.5f), new Vector3(rx1, 0, 225.5f), 2.4f);
        Palisade(k, new Vector3(rx0, 0, 254.5f), new Vector3(rx1, 0, 254.5f), 2.4f, -29.2f, -27.2f);
        // A bent pale or two either side of the gap through to the wasteground.
        k[mPalisade].Box(new Vector3(-29.0f, 1.1f, 254.7f), new Vector3(0.07f, 2.3f, 0.05f), Quaternion.Euler(24, 0, 0));
        k[mPalisade].Box(new Vector3(-27.4f, 1.1f, 254.8f), new Vector3(0.07f, 2.3f, 0.05f), Quaternion.Euler(31, 0, -10));
        // A lineside lamp over the gap, so the way out reads from the bottom of the ladder.
        StreetLight(k, lt, new Vector3(-27.0f, 0.08f, 253.9f), Vector3.back, 5f, 38f, 14f);
        WallLine("TracksWest", new Vector3(-62f, 0, 225.5f), new Vector3(-62f, 0, 254.5f));
        WallLine("TracksEast", new Vector3(-18f, 0, 225.5f), new Vector3(-18f, 0, 254.5f));
    }

    // ------------------------------------------------------------------ 9. Wasteground

    static void BuildWasteground(Transform p)
    {
        var k = new Kit(p);
        var lt = Child(p, "Lights");
        BB(k[mMud], -45, -0.1f, 254.4f, -5, 0.04f, 295);
        var rnd = new System.Random(9);
        for (int i = 0; i < 14; i++)
        {
            float x = -42 + (float)rnd.NextDouble() * 34, z = 258 + (float)rnd.NextDouble() * 34;
            BB(k.Visual(mWater), x, 0.04f, z, x + 1f + (float)rnd.NextDouble() * 3f, 0.046f, z + 0.8f + (float)rnd.NextDouble() * 2.5f);
        }
        foreach (var (a, b) in new[] { ((-45f, 254.6f), (-45f, 295f)), ((-5f, 254.6f), (-5f, 295f)), ((-45f, 295f), (-5f, 295f)) })
        {
            bool alongX = a.Item2 == b.Item2;
            if (alongX) { BB(k[mChainLink], a.Item1, 0, a.Item2 - 0.01f, b.Item1, 2.4f, a.Item2 + 0.01f); for (float x = a.Item1; x <= b.Item1; x += 3f) BB(k[mGalv], x - 0.04f, 0, a.Item2 - 0.04f, x + 0.04f, 2.45f, a.Item2 + 0.04f); }
            else { BB(k[mChainLink], a.Item1 - 0.01f, 0, a.Item2, a.Item1 + 0.01f, 2.4f, b.Item2); for (float z = a.Item2; z <= b.Item2; z += 3f) BB(k[mGalv], a.Item1 - 0.04f, 0, z - 0.04f, a.Item1 + 0.04f, 2.45f, z + 0.04f); }
        }
        Skip(k, new Vector3(-37f, 0.04f, 263f), 12f, false);
        Skip(k, new Vector3(-16f, 0.04f, 271f), -24f, false);
        Skip(k, new Vector3(-31f, 0.04f, 286f), 78f, false);
        k[mMud].Box(new Vector3(-22f, 0.2f, 281f), new Vector3(6f, 1.0f, 4f), Quaternion.Euler(8, 30, 4));
        k[mMud].Box(new Vector3(-10f, 0.15f, 262f), new Vector3(4f, 0.7f, 3f), Quaternion.Euler(-6, -15, 5));
        for (int i = 0; i < 4; i++) RB(k[mWood], new Vector3(-26f, 0.04f + 0.15f * i, 266f), 20f, new Vector3(0, 0.06f, 0), new Vector3(1.2f, 0.12f, 1.0f));
        BB(k[mPalisade], -14f, 0.04f, 287f, -8f, 2.7f, 290.5f);    // site cabin
        BB(k[mGlassDark], -14.02f, 1.2f, 288f, -14f, 2.1f, 289.5f);
        // One floodlight on a pole at the far corner.
        k[mSteel].Cyl(new Vector3(-7f, 0, 293f), new Vector3(-7f, 8f, 293f), 0.09f, 8);
        BB(k[mSteel], -7.4f, 7.8f, 292.6f, -6.6f, 8.2f, 293.1f);
        k[mSodiumLens].Box(new Vector3(-7f, 7.78f, 292.7f), new Vector3(0.6f, 0.04f, 0.3f));
        Shadowed(MakeLight(lt, "Floodlight", LightType.Spot, new Vector3(-7f, 7.7f, 292.5f), Quaternion.LookRotation(new Vector3(-24, 0, 272) - new Vector3(-7, 7.7f, 292.5f)),
            Sodium, 320f, 36f, 95f, 60f), LightShadowResolution.Medium);
        k.Flush();
    }

    // ------------------------------------------------------------------ probes

    static void BuildProbes()
    {
        foreach (float z in new[] { 5f, 25f, 45f, 65f }) Probe($"Carden_z{z:0}", new Vector3(0, 6, z), new Vector3(16, 12, 20));
        Probe("Alley", new Vector3(-20.25f, 3, 56), new Vector3(30, 6, 2.6f));
        Probe("Gardens_1_2", new Vector3(-43.25f, 4, 56), new Vector3(16, 8, 12));
        Probe("Gardens_3_4", new Vector3(-59.25f, 4, 56), new Vector3(16, 8, 12));
        Probe("SidePassage", new Vector3(-74.75f, 3, 56.25f), new Vector3(15, 6, 1.6f));
        foreach (float z in new[] { 63f, 81f, 99f, 117f, 133f }) Probe($"HighStreet_z{z:0}", new Vector3(-88.75f, 6, z), new Vector3(13.2f, 12, 18));
        Probe("ScaffoldBoards", new Vector3(-83.2f, 7.1f, 117f), new Vector3(1.7f, 2.4f, 18.5f), 1.0f);
        Probe("FlatRoof", new Vector3(-75.7f, 5.1f, 135.5f), new Vector3(17, 3, 19), 1.5f);
        Probe("Yard", new Vector3(-58.6f, 3, 139f), new Vector3(17.3f, 6, 26));
        Probe("Underpass_RampIn", new Vector3(-58.5f, -0.75f, 157f), new Vector3(3.6f, 4.5f, 9.8f));
        Probe("Underpass_South", new Vector3(-58.5f, -1.7f, 172f), new Vector3(3.6f, 2.6f, 20));
        Probe("Underpass_North", new Vector3(-58.5f, -1.7f, 192f), new Vector3(3.6f, 2.6f, 20));
        Probe("Underpass_RampOut", new Vector3(-58.5f, -0.75f, 207f), new Vector3(3.6f, 4.5f, 9.8f));
        Probe("BridgeSteps", new Vector3(-58.5f, 3.5f, 218.6f), new Vector3(11, 7, 13.8f));
        Probe("BridgeDeck", new Vector3(-58.5f, 6.9f, 240f), new Vector3(2.6f, 2.8f, 30));
        Probe("Trackside", new Vector3(-40f, 3, 240f), new Vector3(46, 6, 29));
        Probe("Wasteground", new Vector3(-25f, 4, 275f), new Vector3(40, 8, 40.5f));
    }
}
