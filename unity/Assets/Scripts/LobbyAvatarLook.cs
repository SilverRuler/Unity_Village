using Newtonsoft.Json.Linq;
using UnityEngine;

/// <summary>
/// 👗 로비 아바타 꾸미기 (치장실, 2026-12-05)
///  look = { skin, hair, hairStyle, eyes, eyewear, face, hat, hatColor, top, topStyle, neck, neckColor,
///           gloves, glovesColor, hand, pants, shoes, shoesColor, back, backColor, petKind, petImg, petColor }
///  웹(치장실)에서 고르고 서버(lobby_looks)에 저장. 값이 없거나 이상하면 예전 기본 모습(멤버 색 옷·머리).
/// </summary>
public partial class CraneGame
{
    static string LkStr(JObject lk, string k, string def, params string[] allowed)
    {
        var v = lk?[k]?.Type == JTokenType.String ? (string)lk[k] : null;
        if (string.IsNullOrEmpty(v)) return def;
        if (allowed.Length > 0) return System.Array.IndexOf(allowed, v) >= 0 ? v : def;
        return v;
    }
    static string LkHex(JObject lk, string k, string def)
    {
        var v = LkStr(lk, k, def);
        return v.Length == 7 && v[0] == '#' && ColorUtility.TryParseHtmlString(v, out _) ? v : def;
    }

    /// 몸을 새로 그린다 (기존 자식·재질은 지움). 반환값 = 머리 위 장식 높이 (이름표를 그만큼 올림)
    float BuildAvatarBody(Transform body, string colorHex, JObject lk)
    {
        for (int i = body.childCount - 1; i >= 0; i--)
        {
            var c = body.GetChild(i);
            foreach (var r in c.GetComponentsInChildren<Renderer>()) if (r.sharedMaterial) Destroy(r.sharedMaterial);
            Destroy(c.gameObject);
        }
        string baseCol = string.IsNullOrEmpty(colorHex) ? "#38bdf8" : colorHex;
        string skin = LkHex(lk, "skin", "#fde3c4");
        string top = LkHex(lk, "top", baseCol);
        string topStyle = LkStr(lk, "topStyle", "tee", "tee", "hoodie", "suit", "dress", "stripe", "overalls");
        string pants = LkHex(lk, "pants", "#1e293b");
        string shoes = LkStr(lk, "shoes", "basic", "basic", "sneakers", "boots", "heels", "slippers", "goldshoes", "rollerskates");
        string shoesCol = LkHex(lk, "shoesColor", "#f8fafc");
        string gloves = LkStr(lk, "gloves", "none", "none", "gloves", "mittens", "boxing", "goldgloves");
        string glovesCol = LkHex(lk, "glovesColor", "#f8fafc");
        string hand = LkStr(lk, "hand", "none", "none", "balloon", "sword", "wand", "flag", "icecream", "lightstick", "umbrella", "trophy", "net", "coinbag", "crystal", "microphone");
        string hairCol = LkHex(lk, "hair", baseCol);
        string hairStyle = LkStr(lk, "hairStyle", "short", "short", "long", "spiky", "bun", "mohawk", "twin", "ponytail", "afro", "bald");
        string hat = LkStr(lk, "hat", "none", "none", "cap", "beanie", "crown", "tophat", "party", "cat", "halo", "bunny", "headphones", "ribbon", "horns", "chef", "goldcrown", "sprout", "wizard", "santa", "viking");
        string hatCol = LkHex(lk, "hatColor", "#ef4444");
        string eyes = LkStr(lk, "eyes", "dot", "dot", "happy", "wink", "star", "sleepy", "heart");
        string eyewear = LkStr(lk, "eyewear", "none", "none", "glasses", "sunglasses", "goggles", "monocle", "vr", "heartglasses");
        string face = LkStr(lk, "face", "none", "none", "blush", "mustache", "mask", "bandaid", "smile");
        string neck = LkStr(lk, "neck", "none", "none", "scarf", "tie", "bowtie", "necklace", "medal", "silvermedal");
        string neckCol = LkHex(lk, "neckColor", "#dc2626");
        string back = LkStr(lk, "back", "none", "none", "cape", "wings", "backpack", "tail", "devilwings", "guitar", "rainbowwings", "pokeball", "jetpack", "dragonwings");
        string backCol = LkHex(lk, "backColor", "#7c3aed");

        var skinM = Std(skin, 0f, 0.7f);
        var topM = Std(top, 0.05f, 0.55f);
        var white = Std("#f8fafc", 0f, 0.6f);

        // ── 몸통 / 옷 ──
        if (topStyle == "dress")
            V(body, MeshGen.Cylinder(0.14f, 0.26f, 0.6f, 16), topM, new Vector3(0, 0.44f, 0), name: "Torso");
        else
            V(body, MeshGen.Cylinder(0.15f, 0.19f, 0.56f, 14), topM, new Vector3(0, 0.46f, 0), name: "Torso");
        switch (topStyle)
        {
            case "hoodie":
                V(body, MeshGen.Sphere(0.13f, 12, 8), topM, new Vector3(0, 0.78f, -0.13f), scale: new Vector3(1.2f, 0.8f, 0.8f), name: "Hood");
                V(body, MeshGen.Box(0.18f, 0.08f, 0.02f), Std(top, 0.05f, 0.75f), new Vector3(0, 0.34f, 0.18f), rot: Quaternion.Euler(-8f, 0, 0), name: "Pocket");
                foreach (float s in new[] { -1f, 1f })
                    V(body, MeshGen.Cylinder(0.006f, 0.006f, 0.12f, 6), white, new Vector3(s * 0.04f, 0.66f, 0.15f), name: "String");
                break;
            case "suit":
                V(body, MeshGen.Cylinder(0f, 0.07f, 0.24f, 3), white, new Vector3(0, 0.62f, 0.13f), rot: Quaternion.Euler(180f, 0, 0), scale: new Vector3(1f, 1f, 0.25f), name: "Shirt");
                for (int k = 0; k < 2; k++)
                    V(body, MeshGen.Sphere(0.012f, 6, 4), Std("#facc15", 0.6f, 0.3f), new Vector3(0, 0.42f - k * 0.08f, 0.175f + k * 0.006f), name: "Button");
                break;
            case "stripe":
                for (int k = 0; k < 3; k++)
                {
                    float y = 0.32f + k * 0.14f;
                    float r = Mathf.Lerp(0.19f, 0.15f, (y - 0.18f) / 0.56f) + 0.004f;
                    V(body, MeshGen.Cylinder(r, r, 0.035f, 14), white, new Vector3(0, y, 0), name: "Stripe");
                }
                break;
            case "overalls":
                V(body, MeshGen.Cylinder(0.172f, 0.195f, 0.26f, 14), Std(pants, 0.05f, 0.6f), new Vector3(0, 0.31f, 0), name: "Overalls");
                V(body, MeshGen.Box(0.14f, 0.12f, 0.02f), Std(pants, 0.05f, 0.6f), new Vector3(0, 0.5f, 0.165f), rot: Quaternion.Euler(-5f, 0, 0), name: "Bib");
                foreach (float s in new[] { -1f, 1f })
                    V(body, MeshGen.Box(0.025f, 0.2f, 0.02f), Std(pants, 0.05f, 0.6f), new Vector3(s * 0.06f, 0.62f, 0.15f), rot: Quaternion.Euler(-12f, 0, 0), name: "Strap");
                break;
        }

        // ── 팔 · 손 (장갑) ──
        var gloveM = gloves == "none" ? skinM : gloves == "goldgloves" ? Std("#facc15", 0.85f, 0.25f, "#f59e0b", 0.5f) : Std(glovesCol, 0.05f, 0.6f);
        float handR = gloves == "boxing" ? 0.065f : gloves == "mittens" ? 0.052f : gloves == "goldgloves" ? 0.05f : 0.045f;
        foreach (float s in new[] { -1f, 1f })
        {
            V(body, MeshGen.Cylinder(0.045f, 0.04f, 0.3f, 10), topM, new Vector3(s * 0.205f, 0.57f, 0), rot: Quaternion.Euler(0, 0, s * 10f), name: "Arm");
            V(body, MeshGen.Sphere(handR, 10, 8), gloveM, new Vector3(s * 0.232f, 0.4f, 0.01f), name: "Hand");
            if (gloves == "gloves" || gloves == "goldgloves") V(body, MeshGen.Cylinder(0.05f, 0.05f, 0.04f, 10), gloveM, new Vector3(s * 0.228f, 0.44f, 0.005f), name: "Cuff");
        }

        // ── 다리 · 신발 ──
        var legM = Std(pants, 0.1f, 0.6f);
        var shoeM = Std(shoesCol, 0.1f, 0.5f);
        foreach (float s in new[] { -1f, 1f })
        {
            V(body, MeshGen.Cylinder(0.05f, 0.05f, 0.18f, 8), legM, new Vector3(s * 0.08f, 0.09f, 0), name: "Leg");
            switch (shoes)
            {
                case "sneakers":
                    V(body, MeshGen.Box(0.09f, 0.05f, 0.15f), shoeM, new Vector3(s * 0.08f, 0.025f, 0.03f), name: "Shoe");
                    V(body, MeshGen.Box(0.095f, 0.015f, 0.155f), white, new Vector3(s * 0.08f, 0.006f, 0.03f), name: "Sole");
                    break;
                case "boots":
                    V(body, MeshGen.Cylinder(0.058f, 0.058f, 0.12f, 10), shoeM, new Vector3(s * 0.08f, 0.06f, 0), name: "Boot");
                    V(body, MeshGen.Box(0.09f, 0.04f, 0.13f), shoeM, new Vector3(s * 0.08f, 0.02f, 0.03f), name: "Toe");
                    break;
                case "heels":
                    V(body, MeshGen.Box(0.07f, 0.03f, 0.12f), shoeM, new Vector3(s * 0.08f, 0.03f, 0.03f), rot: Quaternion.Euler(12f, 0, 0), name: "Shoe");
                    V(body, MeshGen.Cylinder(0.008f, 0.012f, 0.05f, 6), shoeM, new Vector3(s * 0.08f, 0.025f, -0.02f), name: "Heel");
                    break;
                case "goldshoes":
                    var gs = Std("#facc15", 0.85f, 0.25f, "#f59e0b", 0.6f);
                    V(body, MeshGen.Box(0.09f, 0.05f, 0.15f), gs, new Vector3(s * 0.08f, 0.025f, 0.03f), name: "Shoe");
                    V(body, MeshGen.Box(0.095f, 0.015f, 0.155f), white, new Vector3(s * 0.08f, 0.006f, 0.03f), name: "Sole");
                    break;
                case "rollerskates":
                    V(body, MeshGen.Box(0.09f, 0.07f, 0.15f), shoeM, new Vector3(s * 0.08f, 0.075f, 0.03f), name: "Skate");
                    V(body, MeshGen.Box(0.07f, 0.012f, 0.16f), Std("#94a3b8", 0.8f, 0.3f), new Vector3(s * 0.08f, 0.035f, 0.03f), name: "Plate");
                    foreach (float wz in new[] { -0.03f, 0.09f })
                        V(body, MeshGen.Cylinder(0.022f, 0.022f, 0.07f, 10), Std("#f472b6", 0.1f, 0.4f, "#f472b6", 0.6f), new Vector3(s * 0.08f, 0.022f, wz), rot: Quaternion.Euler(0, 0, 90f), name: "Wheel");
                    break;
                case "slippers":
                    V(body, MeshGen.Sphere(0.06f, 10, 6), shoeM, new Vector3(s * 0.08f, 0.02f, 0.03f), scale: new Vector3(0.9f, 0.5f, 1.4f), name: "Slipper");
                    break;
                default:
                    V(body, MeshGen.Box(0.085f, 0.04f, 0.12f), Std("#0f172a", 0.1f, 0.5f), new Vector3(s * 0.08f, 0.02f, 0.02f), name: "Shoe");
                    break;
            }
        }

        // ── 머리 ──
        V(body, MeshGen.Sphere(0.16f, 16, 12), skinM, new Vector3(0, 0.9f, 0), name: "Head");
        var hm = Std(hairCol, 0.05f, 0.6f);
        bool hatCovers = hat == "beanie" || hat == "tophat" || hat == "cap";
        if (hairStyle != "bald")
        {
            if (hairStyle == "afro")
                V(body, MeshGen.Sphere(0.23f, 16, 12), hm, new Vector3(0, 0.98f, -0.04f), scale: new Vector3(1f, 0.85f, 1f), name: "Afro");
            else
                V(body, MeshGen.Sphere(0.165f, 16, 8), hm, new Vector3(0, 0.95f, -0.01f), scale: new Vector3(1f, 0.55f, 1f), name: "Hair");
            switch (hairStyle)
            {
                case "long":
                    V(body, MeshGen.Cylinder(0.15f, 0.17f, 0.32f, 14), hm, new Vector3(0, 0.8f, -0.06f), scale: new Vector3(1f, 1f, 0.7f), name: "HairBack");
                    break;
                case "spiky":
                    if (!hatCovers)
                        for (int k = 0; k < 6; k++)
                        {
                            float a = k / 6f * Mathf.PI * 2f;
                            var dir = new Vector3(Mathf.Sin(a) * 0.6f, 1f, Mathf.Cos(a) * 0.6f - 0.15f).normalized;
                            V(body, MeshGen.Cylinder(0f, 0.045f, 0.12f, 6), hm, new Vector3(0, 0.92f, -0.02f) + dir * 0.15f, rot: Quaternion.FromToRotation(Vector3.up, dir), name: "Spike");
                        }
                    break;
                case "bun":
                    V(body, MeshGen.Sphere(0.075f, 12, 8), hm, new Vector3(0, 1.06f, -0.09f), name: "Bun");
                    break;
                case "mohawk":
                    if (!hatCovers) V(body, MeshGen.Box(0.04f, 0.1f, 0.26f), hm, new Vector3(0, 1.08f, -0.02f), name: "Mohawk");
                    break;
                case "twin":
                    foreach (float s in new[] { -1f, 1f })
                        V(body, MeshGen.Sphere(0.06f, 10, 8), hm, new Vector3(s * 0.17f, 0.9f, -0.05f), scale: new Vector3(0.8f, 1.6f, 0.8f), name: "Twin");
                    break;
                case "ponytail":
                    V(body, MeshGen.Sphere(0.05f, 10, 8), hm, new Vector3(0, 0.98f, -0.16f), name: "Tie");
                    V(body, MeshGen.Cylinder(0.025f, 0.05f, 0.22f, 10), hm, new Vector3(0, 0.86f, -0.2f), rot: Quaternion.Euler(-15f, 0, 0), name: "Tail");
                    break;
            }
        }

        // ── 눈 ──
        var eyeM = Std("#0f172a", 0f, 0.3f);
        switch (eyes)
        {
            case "happy":
                foreach (float s in new[] { -1f, 1f })
                    V(body, MeshGen.Sphere(0.026f, 8, 6), eyeM, new Vector3(s * 0.055f, 0.915f, 0.147f), scale: new Vector3(1.2f, 0.35f, 0.6f), name: "Eye");
                break;
            case "sleepy":
                foreach (float s in new[] { -1f, 1f })
                    V(body, MeshGen.Box(0.04f, 0.008f, 0.01f), eyeM, new Vector3(s * 0.055f, 0.905f, 0.15f), name: "Eye");
                break;
            case "wink":
                V(body, MeshGen.Sphere(0.022f, 8, 6), eyeM, new Vector3(-0.055f, 0.91f, 0.145f), name: "Eye");
                V(body, MeshGen.Sphere(0.026f, 8, 6), eyeM, new Vector3(0.055f, 0.912f, 0.147f), scale: new Vector3(1.2f, 0.3f, 0.6f), name: "Eye");
                break;
            case "star":
                var st = Std("#fde047", 0f, 0.3f, "#facc15", 1.6f);
                foreach (float s in new[] { -1f, 1f })
                    V(body, MeshGen.Sphere(0.03f, 8, 6), st, new Vector3(s * 0.055f, 0.91f, 0.145f), name: "Eye");
                break;
            case "heart":
                var hr = Std("#f43f5e", 0f, 0.3f, "#f43f5e", 1.2f);
                foreach (float s in new[] { -1f, 1f })
                {
                    V(body, MeshGen.Sphere(0.014f, 8, 6), hr, new Vector3(s * 0.055f - 0.01f, 0.917f, 0.148f), name: "Eye");
                    V(body, MeshGen.Sphere(0.014f, 8, 6), hr, new Vector3(s * 0.055f + 0.01f, 0.917f, 0.148f), name: "Eye");
                    V(body, MeshGen.Cylinder(0f, 0.02f, 0.025f, 4), hr, new Vector3(s * 0.055f, 0.9f, 0.148f), rot: Quaternion.Euler(180f, 45f, 0), name: "Eye");
                }
                break;
            default:
                foreach (float s in new[] { -1f, 1f })
                    V(body, MeshGen.Sphere(0.022f, 8, 6), eyeM, new Vector3(s * 0.055f, 0.91f, 0.145f), name: "Eye");
                break;
        }

        // ── 얼굴 장식 ──
        switch (face)
        {
            case "blush":
                var bl = Std("#fb7185", 0f, 0.8f);
                foreach (float s in new[] { -1f, 1f })
                    V(body, MeshGen.Sphere(0.022f, 8, 6), bl, new Vector3(s * 0.09f, 0.87f, 0.13f), scale: new Vector3(1.3f, 0.6f, 0.4f), name: "Blush");
                break;
            case "mustache":
                foreach (float s in new[] { -1f, 1f })
                    V(body, MeshGen.Sphere(0.03f, 8, 6), Std(hairCol, 0.05f, 0.6f), new Vector3(s * 0.025f, 0.855f, 0.152f), rot: Quaternion.Euler(0, 0, s * -15f), scale: new Vector3(1.4f, 0.5f, 0.5f), name: "Mustache");
                break;
            case "mask":
                V(body, MeshGen.Sphere(0.12f, 12, 8), white, new Vector3(0, 0.85f, 0.07f), scale: new Vector3(1.05f, 0.55f, 0.75f), name: "Mask");
                break;
            case "bandaid":
                V(body, MeshGen.Box(0.06f, 0.018f, 0.01f), Std("#fcd34d", 0f, 0.7f), new Vector3(0.08f, 0.87f, 0.14f), rot: Quaternion.Euler(0, 25f, 30f), name: "Bandaid");
                break;
            case "smile":
                V(body, MeshGen.Torus(0.03f, 0.006f, 6, 12), eyeM, new Vector3(0, 0.86f, 0.15f), scale: new Vector3(1f, 0.6f, 0.3f), name: "Smile");
                break;
        }

        // ── 안경 ──
        switch (eyewear)
        {
            case "glasses":
                var fm = Std("#1f2937", 0.4f, 0.4f);
                foreach (float s in new[] { -1f, 1f })
                    V(body, MeshGen.Torus(0.038f, 0.007f, 6, 16), fm, new Vector3(s * 0.058f, 0.91f, 0.158f), name: "Glass");
                V(body, MeshGen.Box(0.04f, 0.008f, 0.008f), fm, new Vector3(0, 0.915f, 0.16f), name: "Bridge");
                break;
            case "sunglasses":
                V(body, MeshGen.Box(0.22f, 0.05f, 0.02f), Std("#020617", 0.6f, 0.15f), new Vector3(0, 0.912f, 0.15f), name: "Shades");
                break;
            case "goggles":
                V(body, MeshGen.Cylinder(0.168f, 0.168f, 0.04f, 18), Std("#334155", 0.2f, 0.5f), new Vector3(0, 0.92f, 0), name: "Strap");
                foreach (float s in new[] { -1f, 1f })
                    V(body, MeshGen.Cylinder(0.045f, 0.045f, 0.03f, 14), Std("#38bdf8", 0.5f, 0.1f, "#0ea5e9", 0.5f), new Vector3(s * 0.058f, 0.915f, 0.155f), rot: Quaternion.Euler(90f, 0, 0), name: "Lens");
                break;
            case "vr":
                V(body, MeshGen.Cylinder(0.168f, 0.168f, 0.035f, 18), Std("#1e293b", 0.2f, 0.5f), new Vector3(0, 0.915f, 0), name: "Strap");
                V(body, MeshGen.Box(0.24f, 0.1f, 0.08f), Std("#e2e8f0", 0.3f, 0.4f), new Vector3(0, 0.915f, 0.165f), name: "Visor");
                V(body, MeshGen.Box(0.2f, 0.065f, 0.01f), Std("#22d3ee", 0.1f, 0.2f, "#06b6d4", 1.6f), new Vector3(0, 0.915f, 0.207f), name: "Screen");
                break;
            case "heartglasses":
                var hg = Std("#f472b6", 0.2f, 0.2f, "#ec4899", 0.8f);
                foreach (float s in new[] { -1f, 1f })
                {
                    V(body, MeshGen.Sphere(0.024f, 8, 6), hg, new Vector3(s * 0.058f - 0.017f, 0.925f, 0.16f), scale: new Vector3(1f, 1f, 0.4f), name: "Heart");
                    V(body, MeshGen.Sphere(0.024f, 8, 6), hg, new Vector3(s * 0.058f + 0.017f, 0.925f, 0.16f), scale: new Vector3(1f, 1f, 0.4f), name: "Heart");
                    V(body, MeshGen.Cylinder(0f, 0.036f, 0.045f, 4), hg, new Vector3(s * 0.058f, 0.896f, 0.16f), rot: Quaternion.Euler(180f, 45f, 0), scale: new Vector3(1f, 1f, 0.4f), name: "Heart");
                }
                V(body, MeshGen.Box(0.03f, 0.008f, 0.008f), hg, new Vector3(0, 0.925f, 0.162f), name: "Bridge");
                break;
            case "monocle":
                V(body, MeshGen.Torus(0.04f, 0.007f, 6, 16), Std("#facc15", 0.8f, 0.25f), new Vector3(0.058f, 0.91f, 0.158f), name: "Monocle");
                V(body, MeshGen.Cylinder(0.003f, 0.003f, 0.14f, 4), Std("#facc15", 0.8f, 0.25f), new Vector3(0.09f, 0.84f, 0.15f), name: "Chain");
                break;
        }

        // ── 모자 ──
        float extra = 0f;
        var hatM = Std(hatCol, 0.1f, 0.5f);
        switch (hat)
        {
            case "cap":
                V(body, MeshGen.Sphere(0.172f, 16, 8), hatM, new Vector3(0, 0.97f, -0.01f), scale: new Vector3(1f, 0.62f, 1f), name: "Cap");
                V(body, MeshGen.Cylinder(0.12f, 0.12f, 0.015f, 16), hatM, new Vector3(0, 0.99f, 0.15f), scale: new Vector3(1f, 1f, 0.8f), name: "Brim");
                extra = 0.02f;
                break;
            case "beanie":
                V(body, MeshGen.Sphere(0.175f, 16, 10), hatM, new Vector3(0, 0.98f, -0.005f), scale: new Vector3(1f, 0.75f, 1f), name: "Beanie");
                V(body, MeshGen.Sphere(0.045f, 10, 8), white, new Vector3(0, 1.12f, 0), name: "Pompom");
                extra = 0.08f;
                break;
            case "crown":
                var gold = Std("#facc15", 0.8f, 0.25f, "#f59e0b", 0.4f);
                V(body, MeshGen.Cylinder(0.11f, 0.1f, 0.08f, 16), gold, new Vector3(0, 1.08f, 0), name: "Crown");
                for (int k = 0; k < 5; k++)
                {
                    float a = k / 5f * Mathf.PI * 2f;
                    V(body, MeshGen.Cylinder(0f, 0.03f, 0.06f, 6), gold, new Vector3(Mathf.Sin(a) * 0.1f, 1.15f, Mathf.Cos(a) * 0.1f), name: "Tip");
                }
                V(body, MeshGen.Sphere(0.022f, 8, 6), Std("#ef4444", 0.2f, 0.2f, "#ef4444", 0.8f), new Vector3(0, 1.08f, 0.105f), name: "Gem");
                extra = 0.12f;
                break;
            case "tophat":
                V(body, MeshGen.Cylinder(0.2f, 0.2f, 0.015f, 18), hatM, new Vector3(0, 1.03f, 0), name: "Brim");
                V(body, MeshGen.Cylinder(0.12f, 0.12f, 0.2f, 18), hatM, new Vector3(0, 1.13f, 0), name: "Top");
                V(body, MeshGen.Cylinder(0.122f, 0.122f, 0.03f, 18), white, new Vector3(0, 1.05f, 0), name: "Band");
                extra = 0.2f;
                break;
            case "party":
                V(body, MeshGen.Cylinder(0f, 0.09f, 0.22f, 14), hatM, new Vector3(0.02f, 1.13f, 0), rot: Quaternion.Euler(0, 0, -10f), name: "Party");
                V(body, MeshGen.Sphere(0.03f, 8, 6), Std("#fde047", 0f, 0.5f), new Vector3(0.04f, 1.25f, 0), name: "Pom");
                extra = 0.2f;
                break;
            case "cat":
                foreach (float s in new[] { -1f, 1f })
                {
                    V(body, MeshGen.Cylinder(0f, 0.06f, 0.1f, 4), hatM, new Vector3(s * 0.1f, 1.06f, -0.01f), rot: Quaternion.Euler(0, 45f, s * -18f), name: "Ear");
                    V(body, MeshGen.Cylinder(0f, 0.035f, 0.06f, 4), Std("#fbcfe8", 0f, 0.7f), new Vector3(s * 0.1f, 1.05f, 0.012f), rot: Quaternion.Euler(0, 45f, s * -18f), name: "EarIn");
                }
                extra = 0.06f;
                break;
            case "bunny":
                foreach (float s in new[] { -1f, 1f })
                {
                    V(body, MeshGen.Sphere(0.05f, 10, 8), hatM, new Vector3(s * 0.06f, 1.16f, -0.02f), rot: Quaternion.Euler(0, 0, s * -10f), scale: new Vector3(0.7f, 2.6f, 0.45f), name: "Ear");
                    V(body, MeshGen.Sphere(0.03f, 8, 6), Std("#fbcfe8", 0f, 0.7f), new Vector3(s * 0.06f, 1.16f, 0f), rot: Quaternion.Euler(0, 0, s * -10f), scale: new Vector3(0.7f, 3f, 0.3f), name: "EarIn");
                }
                extra = 0.2f;
                break;
            case "headphones":
                V(body, MeshGen.Torus(0.17f, 0.014f, 6, 20), hatM, new Vector3(0, 0.93f, 0), rot: Quaternion.Euler(0, 90f, 0), name: "Band");
                foreach (float s in new[] { -1f, 1f })
                    V(body, MeshGen.Cylinder(0.055f, 0.055f, 0.04f, 14), hatM, new Vector3(s * 0.165f, 0.9f, 0), rot: Quaternion.Euler(0, 0, 90f), name: "Cup");
                extra = 0.03f;
                break;
            case "ribbon":
                foreach (float s in new[] { -1f, 1f })
                    V(body, MeshGen.Cylinder(0f, 0.05f, 0.09f, 4), hatM, new Vector3(0.08f + s * 0.045f, 1.05f, -0.02f), rot: Quaternion.Euler(0, 0, s * 90f), scale: new Vector3(1f, 1f, 0.5f), name: "Bow");
                V(body, MeshGen.Sphere(0.02f, 8, 6), hatM, new Vector3(0.08f, 1.05f, -0.02f), name: "Knot");
                extra = 0.03f;
                break;
            case "horns":
                foreach (float s in new[] { -1f, 1f })
                    V(body, MeshGen.Cylinder(0f, 0.035f, 0.1f, 8), hatM, new Vector3(s * 0.09f, 1.06f, 0.02f), rot: Quaternion.Euler(0, 0, s * -25f), name: "Horn");
                extra = 0.06f;
                break;
            case "chef":
                V(body, MeshGen.Cylinder(0.135f, 0.135f, 0.16f, 18), white, new Vector3(0, 1.1f, 0), name: "ChefHat");
                V(body, MeshGen.Sphere(0.16f, 14, 10), white, new Vector3(0, 1.21f, 0), scale: new Vector3(1f, 0.6f, 1f), name: "ChefPuff");
                extra = 0.26f;
                break;
            case "goldcrown":
                var gc = Std("#fde047", 0.9f, 0.2f, "#f59e0b", 0.8f);
                V(body, MeshGen.Cylinder(0.13f, 0.12f, 0.11f, 18), gc, new Vector3(0, 1.09f, 0), name: "Crown");
                for (int k = 0; k < 7; k++)
                {
                    float a = k / 7f * Mathf.PI * 2f;
                    V(body, MeshGen.Cylinder(0f, 0.032f, 0.09f, 6), gc, new Vector3(Mathf.Sin(a) * 0.12f, 1.19f, Mathf.Cos(a) * 0.12f), name: "Tip");
                    V(body, MeshGen.Sphere(0.012f, 6, 4), gc, new Vector3(Mathf.Sin(a) * 0.12f, 1.245f, Mathf.Cos(a) * 0.12f), name: "TipBall");
                }
                string[] gcs = { "#ef4444", "#3b82f6", "#22c55e" };
                for (int k = 0; k < 3; k++)
                    V(body, MeshGen.Sphere(0.02f, 8, 6), Std(gcs[k], 0.2f, 0.2f, gcs[k], 1f), new Vector3((k - 1) * 0.06f, 1.09f, 0.125f - Mathf.Abs(k - 1) * 0.015f), name: "Gem");
                extra = 0.18f;
                break;
            case "sprout":
                var lf = Std("#22c55e", 0f, 0.5f, "#16a34a", 0.3f);
                V(body, MeshGen.Cylinder(0.006f, 0.006f, 0.1f, 6), lf, new Vector3(0, 1.1f, 0), name: "Stem");
                foreach (float s in new[] { -1f, 1f })
                    V(body, MeshGen.Sphere(0.04f, 10, 6), lf, new Vector3(s * 0.035f, 1.16f, 0), rot: Quaternion.Euler(0, 0, s * -30f), scale: new Vector3(1f, 0.3f, 0.55f), name: "Leaf");
                extra = 0.1f;
                break;
            case "wizard":
                V(body, MeshGen.Cylinder(0.21f, 0.21f, 0.015f, 20), hatM, new Vector3(0, 1.02f, 0), name: "Brim");
                V(body, MeshGen.Cylinder(0f, 0.13f, 0.36f, 16), hatM, new Vector3(0.02f, 1.2f, 0), rot: Quaternion.Euler(0, 0, -8f), name: "Cone");
                V(body, MeshGen.Sphere(0.025f, 8, 6), Std("#fde047", 0f, 0.3f, "#facc15", 1.6f), new Vector3(0.02f, 1.17f, 0.1f), name: "Star");
                V(body, MeshGen.Sphere(0.018f, 8, 6), Std("#fde047", 0f, 0.3f, "#facc15", 1.6f), new Vector3(-0.05f, 1.1f, 0.115f), name: "Star");
                extra = 0.32f;
                break;
            case "santa":
                var red = Std("#dc2626", 0.05f, 0.6f);
                V(body, MeshGen.Cylinder(0f, 0.15f, 0.28f, 16), red, new Vector3(0.04f, 1.13f, 0), rot: Quaternion.Euler(0, 0, -22f), name: "Santa");
                V(body, MeshGen.Cylinder(0.172f, 0.172f, 0.055f, 18), white, new Vector3(0, 1.0f, 0), name: "Fur");
                V(body, MeshGen.Sphere(0.045f, 10, 8), white, new Vector3(0.12f, 1.24f, 0), name: "Pom");
                extra = 0.2f;
                break;
            case "viking":
                V(body, MeshGen.Sphere(0.178f, 16, 10), Std("#94a3b8", 0.85f, 0.3f), new Vector3(0, 0.97f, -0.005f), scale: new Vector3(1f, 0.72f, 1f), name: "Helm");
                V(body, MeshGen.Cylinder(0.18f, 0.18f, 0.03f, 18), Std("#a16207", 0.6f, 0.4f), new Vector3(0, 0.95f, 0), name: "HelmBand");
                foreach (float s in new[] { -1f, 1f })
                    V(body, MeshGen.Cylinder(0f, 0.038f, 0.16f, 8), Std("#fef3c7", 0.1f, 0.4f), new Vector3(s * 0.19f, 1.07f, 0), rot: Quaternion.Euler(0, 0, s * -55f), name: "Horn");
                extra = 0.1f;
                break;
            case "halo":
                V(body, MeshGen.Torus(0.11f, 0.014f, 8, 24), Std("#fef08a", 0.2f, 0.3f, "#fde047", 1.8f), new Vector3(0, 1.17f, 0), rot: Quaternion.Euler(90f, 0, 0), name: "Halo");
                extra = 0.1f;
                break;
        }

        // ── 목 ──
        var neckM = Std(neckCol, 0.05f, 0.6f);
        switch (neck)
        {
            case "scarf":
                V(body, MeshGen.Torus(0.12f, 0.035f, 8, 18), neckM, new Vector3(0, 0.75f, 0), rot: Quaternion.Euler(90f, 0, 0), name: "Scarf");
                V(body, MeshGen.Box(0.06f, 0.18f, 0.025f), neckM, new Vector3(0.07f, 0.64f, 0.15f), rot: Quaternion.Euler(-10f, 0, 8f), name: "ScarfEnd");
                break;
            case "tie":
                V(body, MeshGen.Cylinder(0.035f, 0f, 0.24f, 4), neckM, new Vector3(0, 0.6f, 0.16f), rot: Quaternion.Euler(-8f, 45f, 0), scale: new Vector3(1f, 1f, 0.3f), name: "Tie");
                break;
            case "bowtie":
                foreach (float s in new[] { -1f, 1f })
                    V(body, MeshGen.Cylinder(0f, 0.04f, 0.07f, 4), neckM, new Vector3(s * 0.035f, 0.72f, 0.15f), rot: Quaternion.Euler(0, 0, s * 90f), scale: new Vector3(1f, 1f, 0.4f), name: "Bow");
                break;
            case "necklace":
                V(body, MeshGen.Torus(0.13f, 0.006f, 6, 20), Std("#facc15", 0.8f, 0.25f), new Vector3(0, 0.7f, 0.02f), rot: Quaternion.Euler(70f, 0, 0), name: "Chain");
                V(body, MeshGen.Sphere(0.02f, 8, 6), Std(neckCol, 0.3f, 0.2f, neckCol, 0.6f), new Vector3(0, 0.62f, 0.16f), name: "Pendant");
                break;
            case "medal":
                V(body, MeshGen.Box(0.03f, 0.14f, 0.01f), neckM, new Vector3(0, 0.66f, 0.16f), rot: Quaternion.Euler(-10f, 0, 0), name: "Ribbon");
                V(body, MeshGen.Cylinder(0.035f, 0.035f, 0.01f, 16), Std("#facc15", 0.8f, 0.25f, "#f59e0b", 0.4f), new Vector3(0, 0.57f, 0.18f), rot: Quaternion.Euler(80f, 0, 0), name: "Medal");
                break;
            case "silvermedal":
                V(body, MeshGen.Box(0.03f, 0.14f, 0.01f), neckM, new Vector3(0, 0.66f, 0.16f), rot: Quaternion.Euler(-10f, 0, 0), name: "Ribbon");
                V(body, MeshGen.Cylinder(0.038f, 0.038f, 0.01f, 16), Std("#e2e8f0", 0.9f, 0.2f, "#cbd5e1", 0.5f), new Vector3(0, 0.57f, 0.18f), rot: Quaternion.Euler(80f, 0, 0), name: "Medal");
                V(body, MeshGen.Sphere(0.012f, 6, 4), Std("#94a3b8", 0.9f, 0.2f), new Vector3(0, 0.572f, 0.188f), name: "Two");
                break;
        }

        // ── 등 ──
        var bm = Std(backCol, 0.05f, 0.6f);
        switch (back)
        {
            case "cape":
                V(body, MeshGen.Box(0.34f, 0.5f, 0.025f), bm, new Vector3(0, 0.47f, -0.2f), rot: Quaternion.Euler(-8f, 0, 0), name: "Cape");
                break;
            case "wings":
                var wm = Std("#f8fafc", 0f, 0.6f, "#e0f2fe", 0.3f);
                foreach (float s in new[] { -1f, 1f })
                    V(body, MeshGen.Sphere(0.16f, 12, 8), wm, new Vector3(s * 0.17f, 0.62f, -0.2f), rot: Quaternion.Euler(0, s * 30f, s * -25f), scale: new Vector3(1f, 0.55f, 0.12f), name: "Wing");
                break;
            case "devilwings":
                foreach (float s in new[] { -1f, 1f })
                    V(body, MeshGen.Cylinder(0f, 0.12f, 0.24f, 3), bm, new Vector3(s * 0.17f, 0.64f, -0.2f), rot: Quaternion.Euler(0, s * 25f, s * 70f), scale: new Vector3(1f, 1f, 0.15f), name: "Wing");
                break;
            case "backpack":
                V(body, MeshGen.Box(0.24f, 0.28f, 0.12f), bm, new Vector3(0, 0.52f, -0.21f), name: "Pack");
                V(body, MeshGen.Box(0.18f, 0.1f, 0.03f), white, new Vector3(0, 0.45f, -0.28f), name: "Pocket");
                break;
            case "tail":
                V(body, MeshGen.Cylinder(0.02f, 0.045f, 0.3f, 8), bm, new Vector3(0, 0.25f, -0.24f), rot: Quaternion.Euler(-55f, 0, 0), name: "Tail");
                V(body, MeshGen.Sphere(0.04f, 8, 6), bm, new Vector3(0, 0.36f, -0.36f), name: "TailTip");
                break;
            case "guitar":
                V(body, MeshGen.Sphere(0.11f, 12, 8), bm, new Vector3(0.05f, 0.38f, -0.22f), rot: Quaternion.Euler(0, 0, -30f), scale: new Vector3(1f, 1.2f, 0.35f), name: "Guitar");
                V(body, MeshGen.Box(0.03f, 0.36f, 0.02f), Std("#78350f", 0.1f, 0.6f), new Vector3(-0.07f, 0.62f, -0.22f), rot: Quaternion.Euler(0, 0, -30f), name: "Neck");
                break;
        }

        switch (back)
        {
            case "rainbowwings":
                string[] rw = { "#f43f5e", "#facc15", "#22c55e", "#3b82f6" };
                foreach (float s in new[] { -1f, 1f })
                    for (int k = 0; k < 4; k++)
                        V(body, MeshGen.Sphere(0.15f - k * 0.02f, 12, 8), Std(rw[k], 0f, 0.5f, rw[k], 0.7f), new Vector3(s * (0.15f + k * 0.035f), 0.64f - k * 0.04f, -0.2f - k * 0.012f), rot: Quaternion.Euler(0, s * 30f, s * (-20f - k * 12f)), scale: new Vector3(1f, 0.5f, 0.1f), name: "Wing");
                break;
            case "pokeball":
                var pb = new Vector3(0, 0.5f, -0.26f);
                V(body, MeshGen.Sphere(0.13f, 16, 12), white, pb, name: "Ball");
                V(body, MeshGen.Sphere(0.133f, 16, 12), Std("#ef4444", 0.1f, 0.3f), pb + new Vector3(0, 0.045f, 0), scale: new Vector3(1f, 0.68f, 1f), name: "BallTop");
                V(body, MeshGen.Cylinder(0.135f, 0.135f, 0.022f, 18), Std("#0f172a", 0.2f, 0.4f), pb, name: "BallBand");
                V(body, MeshGen.Cylinder(0.035f, 0.035f, 0.03f, 14), white, pb + new Vector3(0, 0, -0.125f), rot: Quaternion.Euler(90f, 0, 0), name: "BallBtn");
                break;
            case "jetpack":
                var jm = Std("#94a3b8", 0.85f, 0.3f);
                foreach (float s in new[] { -1f, 1f })
                {
                    V(body, MeshGen.Cylinder(0.06f, 0.06f, 0.3f, 14), jm, new Vector3(s * 0.07f, 0.52f, -0.24f), name: "Tank");
                    V(body, MeshGen.Cylinder(0f, 0.06f, 0.07f, 14), Std("#ef4444", 0.3f, 0.3f), new Vector3(s * 0.07f, 0.705f, -0.24f), name: "TankCap");
                    V(body, MeshGen.Cylinder(0.045f, 0f, 0.14f, 10), Std("#fb923c", 0f, 0.3f, "#f97316", 2.2f), new Vector3(s * 0.07f, 0.3f, -0.24f), name: "Flame");
                }
                break;
            case "dragonwings":
                foreach (float s in new[] { -1f, 1f })
                {
                    V(body, MeshGen.Cylinder(0f, 0.2f, 0.4f, 3), bm, new Vector3(s * 0.25f, 0.7f, -0.22f), rot: Quaternion.Euler(0, s * 25f, s * 65f), scale: new Vector3(1f, 1f, 0.12f), name: "Wing");
                    V(body, MeshGen.Cylinder(0f, 0.13f, 0.28f, 3), Std(backCol, 0.1f, 0.5f, backCol, 0.4f), new Vector3(s * 0.22f, 0.56f, -0.21f), rot: Quaternion.Euler(0, s * 25f, s * 110f), scale: new Vector3(1f, 1f, 0.12f), name: "Wing2");
                    V(body, MeshGen.Cylinder(0f, 0.02f, 0.08f, 6), Std("#fef3c7", 0.1f, 0.4f), new Vector3(s * 0.36f, 0.86f, -0.24f), rot: Quaternion.Euler(0, 0, s * -40f), name: "Claw");
                }
                break;
        }

        // ── 손에 든 것 (오른손 = +x) ── 12-05: HeldR 묶음 (감정표현 때 팔과 같이 움직임)
        var held = new GameObject("HeldR").transform;
        held.SetParent(body, false);
        var hp = new Vector3(0.232f, 0.4f, 0.05f);
        switch (hand)
        {
            case "balloon":
                V(held, MeshGen.Cylinder(0.003f, 0.003f, 0.6f, 4), white, hp + new Vector3(0.02f, 0.3f, 0), name: "String");
                V(held, MeshGen.Sphere(0.11f, 14, 10), Std("#f43f5e", 0.1f, 0.25f, "#f43f5e", 0.25f), hp + new Vector3(0.02f, 0.68f, 0), scale: new Vector3(1f, 1.15f, 1f), name: "Balloon");
                break;
            case "sword":
                V(held, MeshGen.Box(0.025f, 0.42f, 0.008f), Std("#e2e8f0", 0.9f, 0.15f), hp + new Vector3(0, 0.23f, 0.02f), name: "Blade");
                V(held, MeshGen.Box(0.1f, 0.02f, 0.025f), Std("#facc15", 0.8f, 0.25f), hp + new Vector3(0, 0.03f, 0.02f), name: "Guard");
                break;
            case "wand":
                V(held, MeshGen.Cylinder(0.008f, 0.008f, 0.28f, 6), Std("#78350f", 0.1f, 0.6f), hp + new Vector3(0, 0.1f, 0.04f), rot: Quaternion.Euler(30f, 0, 0), name: "Wand");
                V(held, MeshGen.Sphere(0.03f, 8, 6), Std("#fde047", 0f, 0.3f, "#fde047", 2f), hp + new Vector3(0, 0.22f, 0.11f), name: "Star");
                break;
            case "flag":
                V(held, MeshGen.Cylinder(0.007f, 0.007f, 0.5f, 6), Std("#94a3b8", 0.6f, 0.3f), hp + new Vector3(0, 0.2f, 0), name: "Pole");
                V(held, MeshGen.Box(0.005f, 0.13f, 0.2f), Std(hatCol, 0.05f, 0.6f), hp + new Vector3(0, 0.38f, 0.1f), name: "Flag");
                break;
            case "icecream":
                V(held, MeshGen.Cylinder(0.035f, 0f, 0.1f, 10), Std("#d97706", 0.05f, 0.6f), hp + new Vector3(0, 0.06f, 0), name: "Cone");
                V(held, MeshGen.Sphere(0.04f, 10, 8), Std("#fbcfe8", 0f, 0.6f), hp + new Vector3(0, 0.12f, 0), name: "Scoop");
                V(held, MeshGen.Sphere(0.035f, 10, 8), Std("#a16207", 0f, 0.6f), hp + new Vector3(0, 0.18f, 0), name: "Scoop2");
                break;
            case "lightstick":
                V(held, MeshGen.Cylinder(0.012f, 0.012f, 0.14f, 8), Std("#1e293b", 0.3f, 0.4f), hp + new Vector3(0, 0.05f, 0), name: "Grip");
                V(held, MeshGen.Sphere(0.05f, 12, 8), Std(hatCol, 0f, 0.2f, hatCol, 2.2f), hp + new Vector3(0, 0.16f, 0), name: "Light");
                break;
            case "trophy":
                var tg = Std("#fde047", 0.9f, 0.2f, "#f59e0b", 0.6f);
                V(held, MeshGen.Box(0.08f, 0.03f, 0.08f), Std("#78350f", 0.2f, 0.5f), hp + new Vector3(0, 0.03f, 0), name: "Base");
                V(held, MeshGen.Cylinder(0.012f, 0.012f, 0.05f, 8), tg, hp + new Vector3(0, 0.07f, 0), name: "Stem");
                V(held, MeshGen.Cylinder(0.065f, 0.03f, 0.1f, 16), tg, hp + new Vector3(0, 0.14f, 0), name: "Cup");
                foreach (float s in new[] { -1f, 1f })
                    V(held, MeshGen.Torus(0.025f, 0.007f, 6, 12), tg, hp + new Vector3(s * 0.065f, 0.15f, 0), name: "Handle");
                break;
            case "net":
                V(held, MeshGen.Cylinder(0.008f, 0.008f, 0.5f, 6), Std("#a16207", 0.1f, 0.6f), hp + new Vector3(0, 0.2f, 0), name: "Pole");
                V(held, MeshGen.Torus(0.09f, 0.007f, 6, 18), Std("#94a3b8", 0.7f, 0.3f), hp + new Vector3(0, 0.54f, 0), name: "Hoop");
                V(held, MeshGen.Cylinder(0.088f, 0.01f, 0.16f, 12), Trans("#e0f2fe", 0.45f), hp + new Vector3(0, 0.54f, -0.08f), rot: Quaternion.Euler(-90f, 0, 0), name: "Mesh");
                break;
            case "coinbag":
                V(held, MeshGen.Sphere(0.08f, 12, 10), Std("#a16207", 0.05f, 0.7f), hp + new Vector3(0, 0.02f, 0), scale: new Vector3(1f, 1.1f, 1f), name: "Bag");
                V(held, MeshGen.Cylinder(0.03f, 0.04f, 0.04f, 10), Std("#a16207", 0.05f, 0.7f), hp + new Vector3(0, 0.11f, 0), name: "Neck");
                V(held, MeshGen.Cylinder(0.034f, 0.034f, 0.008f, 14), Std("#fde047", 0.9f, 0.2f, "#f59e0b", 0.6f), hp + new Vector3(0, 0.02f, 0.085f), rot: Quaternion.Euler(90f, 0, 0), name: "Coin");
                break;
            case "crystal":
                V(held, MeshGen.Cylinder(0.04f, 0.05f, 0.04f, 12), Std("#fde047", 0.85f, 0.25f), hp + new Vector3(0, 0.05f, 0), name: "Stand");
                V(held, MeshGen.Sphere(0.07f, 16, 12), Std("#c084fc", 0.1f, 0.05f, "#a855f7", 1.4f), hp + new Vector3(0, 0.14f, 0), name: "Orb");
                break;
            case "microphone":
                V(held, MeshGen.Cylinder(0.016f, 0.012f, 0.14f, 10), Std("#0f172a", 0.3f, 0.4f), hp + new Vector3(0, 0.06f, 0), name: "Mic");
                V(held, MeshGen.Sphere(0.036f, 12, 10), Std("#cbd5e1", 0.8f, 0.3f), hp + new Vector3(0, 0.16f, 0), name: "MicHead");
                break;
            case "umbrella":
                V(held, MeshGen.Cylinder(0.007f, 0.007f, 0.7f, 6), Std("#334155", 0.4f, 0.4f), hp + new Vector3(0, 0.32f, 0), name: "Shaft");
                V(held, MeshGen.Cylinder(0f, 0.32f, 0.12f, 12), Std(hatCol, 0.05f, 0.5f), hp + new Vector3(0, 0.7f, 0), name: "Canopy");
                break;
        }

        // ── 🐾 펫 (도감에서 고른 것) — 12-06: 어깨 대신 바닥에서 주인을 따라다님 (LobbyPet.cs 가 매 프레임 위치를 정함)
        string petKind = LkStr(lk, "petKind", "none", "none", "stand", "capsule", "jackpot", "bigdoll");
        string petImg = LkStr(lk, "petImg", "");
        if (!petImg.StartsWith("http")) petImg = ""; // 웹이 절대 주소로 보낸다
        string petCol = LkHex(lk, "petColor", "#10b981");
        if (petKind != "none")
        {
            var petT = new GameObject("Pet").transform;
            petT.SetParent(body, false);
            petT.localPosition = PET_OFFSET;
            petT.localScale = Vector3.one * 1.7f;
            var sp = Vector3.zero;
            if (petKind == "stand")
            {
                V(petT, MeshGen.Cylinder(0.06f, 0.065f, 0.015f, 16), Std("#e2e8f0", 0.2f, 0.2f), sp, name: "PetBase");
                var pm = Trans("#ffffff", 1f);
                pm.SetFloat("_Glossiness", 0f);
                if (!string.IsNullOrEmpty(petImg)) LoadTex(petImg, t => { if (pm) pm.mainTexture = t; });
                V(petT, MeshGen.PlaneDouble(0.2f, 0.26f), pm, sp + new Vector3(0, 0.14f, 0), name: "PetStand");
            }
            else if (petKind == "bigdoll")
            {
                // 🧸 12-06 란기쿠 인형(대형): 다른 펫보다 키 큰 인형이 받침 위에 서서 따라다님
                V(petT, MeshGen.Cylinder(0.08f, 0.085f, 0.018f, 18), Std("#f0abfc", 0.2f, 0.3f, "#e879f9", 0.6f), sp, name: "PetBase");
                BuildBigDollModel(petT, sp + new Vector3(0, 0.012f, 0), 0.44f, petImg, "PetStand");
            }
            else if (petKind == "capsule")
            {
                var pv = new GameObject("PetCapsule").transform;
                pv.SetParent(petT, false);
                pv.localPosition = sp + new Vector3(0, 0.08f, 0);
                pv.localScale = Vector3.one * 0.55f;
                BuildCapsuleVisual(pv, petCol, string.IsNullOrEmpty(petImg) ? null : petImg);
            }
            else if (petKind == "jackpot")
            {
                V(petT, MeshGen.Box(0.16f, 0.1f, 0.06f), Std("#dc2626", 0.4f, 0.3f), sp + new Vector3(0, 0.05f, 0), name: "PetSlot");
                for (int k = 0; k < 3; k++)
                    V(petT, MeshGen.Box(0.035f, 0.05f, 0.005f), Std("#fde047", 0f, 0.3f, "#facc15", 1.4f), sp + new Vector3(-0.045f + k * 0.045f, 0.055f, 0.032f), name: "Seven");
            }
            RegisterPet(petT, body);
        }
        return extra;
    }
}
