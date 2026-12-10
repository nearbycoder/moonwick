using System.IO;
using UnityEditor;
using UnityEngine;

namespace MW.EditorTools
{
    /// Turns art/blender palette entries into MW/Prop materials and remaps every imported FBX onto them.
    public class Palette : AssetPostprocessor
    {
        [System.Serializable]
        public class Item
        {
            public string name, hex;
            public float metal, smooth, emit;
        }
        [System.Serializable]
        public class Set
        {
            public Item[] items;
        }
        const string Dir = "Assets/Art/Materials/";
        public static Set Load() => JsonUtility.FromJson<Set>(File.ReadAllText("Assets/Art/palette.json"));

        static Texture2D T(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/" + n + ".png");
        public static void Cli()
        {
            Build();
            Debug.Log("MW palette " + Load().items.Length);
        }
        /// Phones and browsers keep a smaller copy of a texture; says whether anything changed.
        static bool Cap(TextureImporter ti, int size)
        {
            bool changed = false;
            foreach (var plat in new[] { "Android", "iPhone", "WebGL" })
            {
                var ps = ti.GetPlatformTextureSettings(plat);
                if (ps.overridden && ps.maxTextureSize == size) continue;
                if (!ps.overridden) ps.format = TextureImporterFormat.Automatic;
                ps.overridden = true;
                ps.maxTextureSize = size;
                ti.SetPlatformTextureSettings(ps);
                changed = true;
            }
            return changed;
        }
        [MenuItem("Moonwick/Rebuild Palette")]
        public static void Build()
        {
            // detail maps are drawn at 2048 for computers; phones and browsers get half that, which they would mip to anyway
            foreach (var n in new[] { "StoneN", "MetalN", "LeatherN", "KnitN", "WoodN", "PlasterN", "PaintN", "Grunge" })
            {
                var ti = (TextureImporter)AssetImporter.GetAtPath("Assets/Art/Textures/" + n + ".png");
                if (!ti) continue;
                bool dirty = false;
                if (n == "Grunge")
                {
                    if (ti.sRGBTexture || ti.textureCompression != TextureImporterCompression.CompressedHQ)
                    {
                        ti.sRGBTexture = false;
                        ti.alphaIsTransparency = false;
                        ti.textureCompression = TextureImporterCompression.CompressedHQ;
                        dirty = true;
                    }
                }
                else if (ti.textureType != TextureImporterType.NormalMap)
                {
                    ti.textureType = TextureImporterType.NormalMap;
                    dirty = true;
                }
                if (ti.anisoLevel != 8 || ti.maxTextureSize != 2048)
                {
                    ti.anisoLevel = 8;
                    ti.maxTextureSize = 2048;
                    dirty = true;
                }
                dirty |= Cap(ti, 1024);
                if (dirty) ti.SaveAndReimport();
            }
            var bi = (TextureImporter)AssetImporter.GetAtPath("Assets/Art/Textures/BillAtlas.png");
            if (bi && (bi.maxTextureSize != 4096 || bi.anisoLevel != 8 | Cap(bi, 2048)))
            {
                bi.maxTextureSize = 4096;
                bi.anisoLevel = 8;
                Cap(bi, 2048);
                bi.SaveAndReimport();
            }
            Directory.CreateDirectory(Dir);
            foreach (var it in Load().items)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(Dir + it.name + ".mat");
                bool isNew = !m;
                if (isNew) m = new Material(Shader.Find("MW/Prop"));
                bool glass = it.name == "Glass" || it.name.EndsWith("_Glass") && it.name != "Moth_Glass";
                m.shader = Shader.Find(it.name == "Moth_Glass" ? "MW/MothGlass" : glass ? "MW/Glass" : "MW/Prop") ?? Shader.Find("MW/Prop");
                m.enableInstancing = true;
                ColorUtility.TryParseHtmlString(it.hex, out var c);
                m.SetColor("_Color", c);
                m.SetFloat("_Metallic", it.metal);
                m.SetFloat("_Smooth", it.smooth);
                m.SetColor("_Emission", it.emit > 0 ? c.linear * it.emit : Color.black);
                m.SetFloat("_Local", 1);
                m.SetFloat("_Vary", .04f);
                m.SetTexture("_Bump", null);
                m.SetFloat("_BumpAmt", 0);
                m.SetFloat("_Tile", 1f);
                m.SetFloat("_Grunge", .12f);
                m.SetFloat("_Wear", .25f);
                m.SetColor("_WearColor", Color.Lerp(c, Color.white, .35f));
                void D(string t, float amt, float tile, float gr, float wear, float vary, bool local = true)
                {
                    m.SetTexture("_Bump", T(t));
                    m.SetFloat("_BumpAmt", amt);
                    m.SetFloat("_Tile", tile);
                    m.SetFloat("_Grunge", gr);
                    m.SetFloat("_Wear", wear);
                    m.SetFloat("_Vary", vary);
                    m.SetFloat("_Local", local ? 1 : 0);
                }
                if (it.name == "Plaster")
                    D("PlasterN", .10f, .55f, .45f, .4f, .08f, false);
                else if (Has(it.name, "Stone", "Brick", "Rock", "Plaster"))
                    D("StoneN", .10f, .42f, .55f, .55f, .12f, false);
                else if (Has(it.name, "Knit", "Velvet", "Fabric", "Tweed", "Cloth", "Sheet", "Silk", "Wool"))
                    D("KnitN", .55f, 3.2f, .18f, 0, .03f);
                else if (Has(it.name, "Leather", "Glove", "Rubber", "Cork", "Soil", "Bark"))
                    D("LeatherN", .22f, 3.5f, .30f, .28f, .03f);
                else if (it.metal > .5f)
                {
                    D("MetalN", .05f, 1.6f, .38f, .7f, .07f);
                    m.SetColor("_WearColor", Color.Lerp(c, Color.white, .45f));
                }
                else if (Has(it.name, "Marble", "Porcelain", "Ice", "Crystal"))
                {
                    m.SetFloat("_Grunge", .12f);
                    m.SetFloat("_Wear", .15f);
                }
                else if (Has(it.name, "Enamel", "Plastic", "Paint"))
                {
                    // a faint orange peel, so big painted panels catch the light unevenly instead of reading as flat colour
                    D("PaintN", it.name.Contains("Plastic") ? .025f : .04f, 1.4f, .22f, .5f, .04f);
                }
                else if (Has(it.name, "Wood", "Oak", "Plank", "Bamboo"))
                    D("WoodN", .30f, .9f, .45f, .4f, .06f);
                else if (Has(it.name, "Canvas", "Rope", "Cardboard", "Wicker", "Straw", "Hay", "Net"))
                    D("KnitN", .25f, 5f, .4f, .2f, .04f);
                else if (Has(it.name, "Fur", "Feather"))
                    D("KnitN", .0f, 2f, .25f, 0, .02f);
                if (isNew)
                    AssetDatabase.CreateAsset(m, Dir + it.name + ".mat");
                else
                    EditorUtility.SetDirty(m);
            }
            AssetDatabase.SaveAssets();
            foreach (var g in AssetDatabase.FindAssets("t:Model", new[] { "Assets/Resources/Models" }))
                AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(g), ImportAssetOptions.ForceUpdate);
        }
        static bool Has(string n, params string[] keys)
        {
            foreach (var k in keys)
                if (n.Contains(k)) return true;
            return false;
        }
        void OnPreprocessModel()
        {
            var mi = (ModelImporter)assetImporter;
            if (!assetPath.StartsWith("Assets/Resources/Models")) return;
            mi.importCameras = mi.importLights = false;
            mi.isReadable = true;
            mi.importNormals = ModelImporterNormals.Import;
            mi.importTangents = ModelImporterTangents.None;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            mi.importBlendShapes = true;
            mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.animationType = ModelImporterAnimationType.None;
            mi.addCollider = false; // Kit.cs adds colliders where the game needs them
            foreach (var it in Load().items)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(Dir + it.name + ".mat");
                if (m) mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), it.name), m);
            }
        }
    }
}
