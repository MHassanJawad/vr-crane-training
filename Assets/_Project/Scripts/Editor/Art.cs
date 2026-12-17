using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace PortCrane.EditorTools
{
    /// <summary>Generates every texture, material and sound effect locally, so the project needs no downloaded art. Models come from BlenderModels.</summary>
    public static class Art
    {
        public const string Root = "Assets/_Project/";

        public static Material Palette, Ground, Asphalt, Water, Glass, Cable, Fade, LampTodo, LampHazard, LampDone, ZoneFill, ZoneDone, Stripes, Arrow, Arc;

        static readonly string[] Hex =
        {
            "F2B21B", "C98A12", "8A939B", "4A5259", "1B1E21", "F4F6F7", "D8D4C8", "9A9C9B",
            "C8382E", "8E2A24", "2F6DB5", "1F3F6B", "3E8E57", "29573A", "E0762B", "2A8C8C",
            "A8705A", "5B6670", "7FA8BF", "9C7448", "8A4B2A", "1E2F45", "8C2B2B", "6B4A40",
            "55585A", "E8EAEA", "F0C233", "D23B30", "25282A", "777D82", "B7BDC2", "9FB0BF"
        };

        public static void Build()
        {
            foreach (var d in new[] { "Textures", "Materials", "Models", "Prefabs", "Data", "Resources/Audio/Voice", "Resources/UI", "Scenes/Development" })
                Directory.CreateDirectory(Root + d);

            // Palette: one flat colour per 8 px cell.
            var pal = new Texture2D(64, 64);
            for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                int cell = y / 8 * 8 + x / 8;
                ColorUtility.TryParseHtmlString("#" + (cell < Hex.Length ? Hex[cell] : "FF00FF"), out var c);
                pal.SetPixel(x, y, c);
            }
            var palette = Png("Textures/palette.png", pal, t => { t.mipmapEnabled = false; t.filterMode = FilterMode.Point; t.textureCompression = TextureImporterCompression.Uncompressed; });

            var concrete = Png("Textures/concrete.png", Slab(new Color(.66f, .655f, .63f), .10f, true), null);
            var asphalt = Png("Textures/asphalt.png", Slab(new Color(.36f, .37f, .38f), .12f, false), null);
            var ripple = Png("Textures/water_normal.png", Ripples(), t => t.textureType = TextureImporterType.NormalMap);
            var stripe = Png("Textures/stripes.png", StripeTexture(), null);
            Png("Resources/UI/rounded.png", Rounded(), t =>
            {
                t.textureType = TextureImporterType.Sprite;
                t.spriteImportMode = SpriteImportMode.Single;
                t.spriteBorder = Vector4.one * 20f;
                t.mipmapEnabled = false;
                t.textureCompression = TextureImporterCompression.Uncompressed;
            });

            Palette = Lit("Palette", Color.white, .22f, palette);
            Ground = Lit("Concrete", Color.white, .12f, concrete);
            Asphalt = Lit("Asphalt", Color.white, .1f, asphalt);
            Water = Lit("Water", new Color(.12f, .36f, .44f), .9f, null);
            Water.SetTexture("_BumpMap", ripple);
            Water.SetFloat("_BumpScale", .7f);
            Water.SetTextureScale("_BaseMap", new Vector2(1.6f, 1.6f));
            Water.EnableKeyword("_NORMALMAP");
            Stripes = Lit("HazardStripes", Color.white, .2f, stripe);
            Glass = Transparent("Glass", new Color(.55f, .75f, .85f, .10f));
            ZoneFill = Transparent("ZoneFill", new Color(.35f, .95f, .58f, .22f));
            ZoneDone = Unlit("ZoneDone", new Color(.25f, .85f, .45f));
            LampTodo = Unlit("LampTodo", new Color(1f, .72f, .2f));
            LampHazard = Unlit("LampHazard", new Color(1f, .25f, .2f));
            LampDone = Unlit("LampDone", new Color(.25f, .9f, .45f));
            Arrow = Unlit("Arrow", new Color(.15f, .8f, 1f));
            Cable = Unlit("Cable", new Color(.08f, .08f, .09f));
            Arc = Asset("Arc", Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            Fade = Asset("Fade", Shader.Find("PortCrane/Fade"));

            BlenderModels.ShareMaterials();
            Sounds();
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------ materials

        static Material Asset(string name, Shader shader)
        {
            string path = Root + "Materials/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) AssetDatabase.CreateAsset(m = new Material(shader), path);
            m.shader = shader;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Lit(string name, Color c, float smooth, Texture2D map)
        {
            var m = Asset(name, Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", 0f);
            m.SetTexture("_BaseMap", map);
            m.enableInstancing = true;
            return m;
        }

        static Material Unlit(string name, Color c)
        {
            var m = Asset(name, Shader.Find("Universal Render Pipeline/Unlit"));
            m.SetColor("_BaseColor", c);
            return m;
        }

        static Material Transparent(string name, Color c)
        {
            var m = Unlit(name, c);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_Cull", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
            return m;
        }

        public static Material Sky(string name, Color tint, float exposure, float atmosphere, float sunSize)
        {
            var m = Asset("Sky_" + name, Shader.Find("Skybox/Procedural"));
            m.SetColor("_SkyTint", tint);
            m.SetColor("_GroundColor", new Color(.42f, .46f, .5f));
            m.SetFloat("_Exposure", exposure);
            m.SetFloat("_AtmosphereThickness", atmosphere);
            m.SetFloat("_SunSize", sunSize);
            return m;
        }

        // ------------------------------------------------------------ textures

        static Texture2D Png(string path, Texture2D tex, Action<TextureImporter> setup)
        {
            path = Root + path;
            byte[] bytes = tex.EncodeToPNG();
            if (!File.Exists(path) || !EqualBytes(File.ReadAllBytes(path), bytes))
            {
                File.WriteAllBytes(path, bytes);
                AssetDatabase.ImportAsset(path);
            }
            UnityEngine.Object.DestroyImmediate(tex);
            if (setup != null)
            {
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                setup(imp);
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static bool EqualBytes(byte[] a, byte[] b) => a.Length == b.Length && ((ReadOnlySpan<byte>)a).SequenceEqual(b);

        /// <summary>Tileable noise: the same Perlin field blended across the wrap.</summary>
        static float Tile(float x, float y, float size, float freq)
        {
            float N(float u, float w) => Mathf.PerlinNoise(u * freq / size + 50f, w * freq / size + 50f);
            float fx = x / size, fy = y / size;
            return Mathf.Lerp(Mathf.Lerp(N(x, y), N(x - size, y), fx), Mathf.Lerp(N(x, y - size), N(x - size, y - size), fx), fy);
        }

        static Texture2D Slab(Color tone, float contrast, bool joints)
        {
            const int s = 512;
            var t = new Texture2D(s, s);
            var rng = new System.Random(11);
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float k = 1f + contrast * ((Tile(x, y, s, 5) - .5f) * 1.4f + (Tile(x, y, s, 22) - .5f) * .8f + ((float)rng.NextDouble() - .5f) * .5f);
                if (joints && (x < 3 || y < 3)) k *= .72f;
                var c = tone * k;
                c.a = 1f;
                t.SetPixel(x, y, c);
            }
            return t;
        }

        static Texture2D Ripples()
        {
            const int s = 256;
            float H(int x, int y)
            {
                float u = x * Mathf.PI * 2f / s, w = y * Mathf.PI * 2f / s;
                return Mathf.Sin(u * 3 + w * 2) * .5f + Mathf.Sin(u * 5 - w * 4 + 1f) * .3f + Mathf.Sin(-u * 7 + w * 9 + 2f) * .2f + Mathf.Sin(u * 13 + w * 11) * .12f;
            }
            var t = new Texture2D(s, s);
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                var nrm = new Vector3(H(x - 1, y) - H(x + 1, y), H(x, y - 1) - H(x, y + 1), .55f).normalized;
                t.SetPixel(x, y, new Color(nrm.x * .5f + .5f, nrm.y * .5f + .5f, nrm.z * .5f + .5f, 1f));
            }
            return t;
        }

        static Texture2D StripeTexture()
        {
            const int s = 64;
            var t = new Texture2D(s, s);
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
                t.SetPixel(x, y, (x + y) % s < s / 2 ? new Color(.95f, .72f, .1f) : new Color(.1f, .1f, .1f));
            return t;
        }

        static Texture2D Rounded()
        {
            const int s = 64;
            const float r = 16f;
            var t = new Texture2D(s, s, TextureFormat.RGBA32, false);
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float dx = Mathf.Max(0, r - x - .5f, x + .5f - (s - r)), dy = Mathf.Max(0, r - y - .5f, y + .5f - (s - r));
                t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(r - Mathf.Sqrt(dx * dx + dy * dy) + .5f)));
            }
            return t;
        }

        // ------------------------------------------------------------ audio

        const int Rate = 22050;

        static void Sounds()
        {
            var rng = new System.Random(5);
            float Noise() => (float)rng.NextDouble() * 2f - 1f;
            float Sin(float f, float t) => Mathf.Sin(2f * Mathf.PI * f * t);

            Wav("click", .06f, t => Sin(1400, t) * Mathf.Exp(-t * 70) * .5f);
            Wav("success", .45f, t => (Sin(t < .14f ? 660 : 880, t)) * Mathf.Exp(-(t % .14f) * 6f) * Mathf.Exp(-t * 3f) * .4f);
            Wav("warning", .4f, t => Sin(t % .2f < .1f ? 520 : 390, t) * .35f * Mathf.Clamp01((.4f - t) * 12f));
            Wav("lock", .5f, t => (Noise() * Mathf.Exp(-t * 45) + Sin(180, t) * Mathf.Exp(-t * 14) + Sin(2300, t) * Mathf.Exp(-t * 25) * .3f) * .6f);
            Wav("impact", .9f, t => (Noise() * Mathf.Exp(-t * 22) + Sin(62, t) * Mathf.Exp(-t * 6) + Sin(415, t) * Mathf.Exp(-t * 9) * .35f) * .7f);
            Wav("alarm", 1.6f, t => (Sin(700 + 250 * Mathf.Sign(Sin(2.5f, t)), t)) * .35f);

            // Seamless loops: whole numbers of cycles, and noise cross-faded onto its own start.
            Wav("motor", 2f, t => (Sin(55, t) + .6f * Sin(110, t) + .35f * Sin(165, t) + .2f * Sin(330, t)) * (.8f + .2f * Sin(8, t)) * .28f);
            float low = 0f;
            const int len = Rate * 8, fade = Rate;
            var raw = new float[len + fade];
            for (int i = 0; i < raw.Length; i++)
            {
                low = Mathf.Lerp(low, Noise(), .03f);
                raw[i] = low;
            }
            Wav("ambience", 8f, t =>
            {
                int i = Mathf.Min(len - 1, (int)(t * Rate));
                float s = i < fade ? Mathf.Lerp(raw[len + i], raw[i], i / (float)fade) : raw[i];
                return s * (1.6f + .7f * Sin(.25f, t) + .4f * Sin(.375f, t));
            });
        }

        static void Wav(string name, float seconds, Func<float, float> f)
        {
            string path = Root + "Resources/Audio/" + name + ".wav";
            if (File.Exists(path)) return; // keep any replacement the team drops in
            int n = (int)(seconds * Rate);
            using (var w = new BinaryWriter(File.Create(path)))
            {
                w.Write("RIFF".ToCharArray());
                w.Write(36 + n * 2);
                w.Write("WAVEfmt ".ToCharArray());
                w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16);
                w.Write("data".ToCharArray());
                w.Write(n * 2);
                for (int i = 0; i < n; i++) w.Write((short)(Mathf.Clamp(f(i / (float)Rate), -1f, 1f) * 32000f));
            }
            AssetDatabase.ImportAsset(path);
        }
    }
}
