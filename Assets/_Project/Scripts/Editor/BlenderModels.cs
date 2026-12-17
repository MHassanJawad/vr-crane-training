using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace PortCrane.EditorTools
{
    /// <summary>
    /// Import rules for the team's Blender models in Models/Blender. Replace an FBX with a new export of the same name
    /// and every prefab and scene follows.
    /// </summary>
    public class BlenderModels : AssetPostprocessor
    {
        public const string Folder = Art.Root + "Models/Blender/";

        bool Ours => assetPath.StartsWith(Folder);

        void OnPreprocessModel()
        {
            if (!Ours) return;
            var m = (ModelImporter)assetImporter;
            m.bakeAxisConversion = true;
            m.importCameras = m.importLights = m.importAnimation = false;
            m.animationType = ModelImporterAnimationType.None;
            m.isReadable = assetPath.Contains("WindFlag"); // FlagVisual bends the cloth at run time
        }

        void OnPostprocessModel(GameObject g)
        {
            if (!Ours) return;
            string file = Path.GetFileNameWithoutExtension(assetPath);
            if (file == "MemberA_Crane") RepairCrane(g);
            if (file != "Port_Dock" && file != "Port_Water") return;
            // Exported without UVs; project from above so the surface textures tile every 8 m.
            foreach (var mf in g.GetComponentsInChildren<MeshFilter>())
            {
                mf.sharedMesh.uv = Array.ConvertAll(mf.sharedMesh.vertices, v => new Vector2(v.x, v.z) / 8f);
                mf.sharedMesh.RecalculateTangents();
            }
        }

        /// <summary>
        /// Blender's "Apply Transform" export option leaves nested children in Blender axes: the cabin ends up underground
        /// and the seat, glass and levers apart from it. Turn those parts upright. A clean export is left alone.
        /// </summary>
        static void RepairCrane(GameObject g)
        {
            var parts = g.GetComponentsInChildren<Transform>();
            var trolley = parts.First(t => t.name == "Crane_Trolley");
            var cabin = parts.First(t => t.name == "Crane_Cabin");
            if (cabin.position.y > 10f) return;
            float h = trolley.position.y;
            var nested = trolley.GetComponentsInChildren<Transform>().Where(t => t != trolley).ToArray();
            var fixedPose = nested.Select(t => (
                p: Quaternion.Euler(90, 0, 0) * t.position + (t.parent == cabin ? new Vector3(0, h, -h) : Vector3.zero),
                r: Quaternion.Euler(90, 0, 0) * t.rotation)).ToArray();
            for (int i = 0; i < nested.Length; i++) nested[i].SetPositionAndRotation(fixedPose[i].p, fixedPose[i].r); // parents come first
        }

        /// <summary>One shared, editable material per Blender material name, instead of a locked copy inside every FBX.</summary>
        public static void ShareMaterials()
        {
            string dir = Art.Root + "Materials/Blender/";
            Directory.CreateDirectory(dir);
            foreach (string file in Directory.GetFiles(Folder, "*.fbx"))
            {
                string path = file.Replace('\\', '/');
                var embedded = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>().ToArray();
                if (embedded.Length == 0) continue; // already remapped
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                foreach (var src in embedded)
                {
                    Material mat = src.name switch
                    {
                        "Crane_Glass" => Art.Glass,
                        "LandingZone_Fill" => Art.ZoneFill,
                        "Port_Water" => Art.Water,
                        "Port_Asphalt" => Art.Asphalt,
                        "Port_Concrete" when path.EndsWith("Port_Dock.fbx") => Art.Ground,
                        _ => AssetDatabase.LoadAssetAtPath<Material>(dir + src.name + ".mat")
                    };
                    if (mat == null) AssetDatabase.CreateAsset(mat = new Material(src), dir + src.name + ".mat");
                    importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), src.name), mat);
                }
                importer.SaveAndReimport();
            }
        }

        public static GameObject Place(string model, Transform parent, Vector3 local, float yaw = 0f, int layer = 0)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + model + ".fbx");
            if (asset == null) throw new FileNotFoundException("Blender model missing: " + Folder + model + ".fbx");
            var g = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
            g.transform.localPosition = local;
            g.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            foreach (var t in g.GetComponentsInChildren<Transform>()) t.gameObject.layer = layer;
            return g;
        }
    }
}
