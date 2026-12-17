using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace PortCrane.EditorTools
{
    /// <summary>Assembles the menu, the three levels and the sandbox from the prefabs plus merged scenery meshes.</summary>
    public static class SceneFactory
    {
        struct Cargo { public string id, zone; public Vector2 from, to; public Cargo(string i, string z, float fx, float fz, float tx, float tz) { id = i; zone = z; from = new Vector2(fx, fz); to = new Vector2(tx, tz); } }

        static readonly string[] Colours = { "Blue", "Red", "Green", "Orange" };

        // Current scene under construction.
        static PortMesh scenery, paint;
        static Transform world;
        static string sceneName;
        static System.Random rng;

        // ------------------------------------------------------------ common

        static void Begin(string name)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            sceneName = name;
            rng = new System.Random(name.Length * 31 + name[name.Length - 1]);
            scenery = new PortMesh();
            paint = new PortMesh();
            world = new GameObject("World").transform;
        }

        static void End()
        {
            Static(PrefabFactory.Mesh(world, sceneName + "_Scenery", scenery, Art.Palette));
            var p = PrefabFactory.Mesh(world, sceneName + "_Paint", paint, Art.Palette);
            p.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            Static(p);
            string path = Art.Root + "Scenes/" + (sceneName == "CraneSandbox" ? "Development/" : "") + sceneName + ".unity";
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), path);
        }

        static void Static(GameObject g) => GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);

        static GameObject Place(GameObject prefab, Vector3 pos, float yaw = 0f, Transform parent = null)
        {
            var g = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            g.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            if (parent != null) g.transform.SetParent(parent, true);
            return g;
        }

        /// <summary>A static Blender model standing in the scene.</summary>
        static GameObject Prop(string model, float x, float z, float yaw = 0f, float y = 0f)
        {
            var g = BlenderModels.Place(model, world, new Vector3(x, y, z), yaw);
            foreach (var t in g.GetComponentsInChildren<Transform>()) Static(t.gameObject);
            return g;
        }

        static void Solid(string name, Vector3 c, Vector3 size, int layer = Layers.Obstacle) => PrefabFactory.Box(world, name, c, size, layer);

        static void Sun(Vector3 euler, Color color, float intensity, Color sky, Color horizon, Color ground, Color fog, float fogStart, float fogEnd, Material skybox)
        {
            var l = new GameObject("Sun").AddComponent<Light>();
            l.type = LightType.Directional;
            l.color = color;
            l.intensity = intensity;
            l.shadows = LightShadows.Soft;
            l.shadowStrength = .85f;
            l.transform.rotation = Quaternion.Euler(euler);
            RenderSettings.sun = l;
            RenderSettings.skybox = skybox;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = sky;
            RenderSettings.ambientEquatorColor = horizon;
            RenderSettings.ambientGroundColor = ground;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = fog;
            RenderSettings.fogStartDistance = fogStart;
            RenderSettings.fogEndDistance = fogEnd;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;

            var v = new GameObject("PostProcessing").AddComponent<Volume>();
            v.isGlobal = true;
            v.sharedProfile = Post();
        }

        static VolumeProfile Post()
        {
            string path = Art.Root + "Settings/DesktopPost.asset";
            var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (p != null) return p;
            p = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(p, path);
            T Add<T>() where T : VolumeComponent
            {
                var c = p.Add<T>(true);
                AssetDatabase.AddObjectToAsset(c, p);
                return c;
            }
            Add<Tonemapping>().mode.Override(TonemappingMode.Neutral);
            var color = Add<ColorAdjustments>();
            color.SetAllOverridesTo(false);
            color.contrast.Override(10f);
            color.saturation.Override(8f);
            color.postExposure.Override(.15f);
            var bloom = Add<Bloom>();
            bloom.SetAllOverridesTo(false);
            bloom.threshold.Override(1.1f);
            bloom.intensity.Override(.25f);
            EditorUtility.SetDirty(p);
            return p;
        }

        // ------------------------------------------------------------ ground and sea

        /// <summary>A flat paved rectangle. Land outside the playable site needs no collider.</summary>
        static void GroundPlane(float west, float east, float south, float north, Material mat, float y = 0f, bool solid = true)
        {
            var mesh = new Mesh { name = sceneName + "_Ground" };
            mesh.vertices = new[] { new Vector3(west, y, south), new Vector3(west, y, north), new Vector3(east, y, north), new Vector3(east, y, south) };
            mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            mesh.tangents = new[] { new Vector4(1, 0, 0, -1), new Vector4(1, 0, 0, -1), new Vector4(1, 0, 0, -1), new Vector4(1, 0, 0, -1) };
            const float tile = 8f;
            mesh.uv = new[] { new Vector2(west, south) / tile, new Vector2(west, north) / tile, new Vector2(east, north) / tile, new Vector2(east, south) / tile };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            var g = PrefabFactory.Child(world, "Ground", Vector3.zero, Layers.Ground);
            g.AddComponent<MeshFilter>().sharedMesh = SaveMesh(mesh, Art.Root + "Models/" + sceneName + "_Ground.asset");
            g.AddComponent<MeshRenderer>().sharedMaterial = mat;
            Static(g);
            if (solid) Solid("Ground collider", new Vector3((west + east) / 2, -.5f, (south + north) / 2), new Vector3(east - west, 1f, north - south), Layers.Ground);
        }

        /// <summary>The quay as laid out in Blender: dock, water, markings, crane rails, bollards, lamps, ship and warehouse.</summary>
        static void Berth(string sign)
        {
            Prop("Port_Dock", 0, 0);
            Solid("Ground collider", new Vector3(-20, -.5f, 0), new Vector3(120, 1, 160), Layers.Ground);
            GroundPlane(-420, 40, -420, 420, Art.Asphalt, -.06f, false); // land beyond the modelled dock
            var sea = Prop("Port_Water", 480, 0, 0, -2);
            sea.transform.localScale = new Vector3(4, 1, 4);
            sea.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            for (float z = -75; z <= 75; z += 15) { Prop("Prop_Bollard", 39, z); Solid("Bollard", new Vector3(39, .4f, z), new Vector3(.7f, .8f, .7f)); }
            Prop("Port_CargoShip", 52, 0, 0, -8);
            foreach (float z in new[] { -30f, 0f, 30f }) scenery.At(0, 0, 0).Bar(new Vector3(39, .6f, z), new Vector3(44.3f, 2.1f, z + 6f), .07f, Pal.Wood); // mooring lines
            LampTower(36, 45); LampTower(36, -45);
            Warehouse(-55, 0, 0, sign);
            Yard();
        }

        /// <summary>Crane rails, painted lanes and the four lamps around the crane.</summary>
        static void Yard()
        {
            Prop("Port_GroundMarkings", 0, 0);
            var crane = BlenderModels.Place("MemberA_Crane", null, Vector3.zero);
            PrefabUtility.UnpackPrefabInstance(crane, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            var rails = crane.transform.Find("Crane_Rails");
            rails.SetParent(world, true);
            Static(rails.gameObject);
            UnityEngine.Object.DestroyImmediate(crane);
            foreach (int s in new[] { -1, 1 })
                foreach (int e in new[] { -1, 1 }) scenery.At(0, 0, 0).Box(12f * s, .6f, 49.5f * e, .8f, 1.2f, .5f, Pal.Red); // end stops
            LampTower(-16, -30); LampTower(-16, 30); LampTower(16, -30); LampTower(16, 30);
        }

        static Mesh SaveMesh(Mesh m, string path)
        {
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old == null) { AssetDatabase.CreateAsset(m, path); return m; }
            EditorUtility.CopySerialized(m, old);
            return old;
        }

        /// <summary>Invisible walls so nobody can walk off the site or into the water.</summary>
        static void Walls(float west, float east, float south, float north)
        {
            float cx = (west + east) / 2, cz = (south + north) / 2, sx = east - west, sz = north - south;
            Solid("Site boundary W", new Vector3(west, 2, cz), new Vector3(.5f, 4, sz), 0);
            Solid("Site boundary E", new Vector3(east, 2, cz), new Vector3(.5f, 4, sz), 0);
            Solid("Site boundary S", new Vector3(cx, 2, south), new Vector3(sx, 4, .5f), 0);
            Solid("Site boundary N", new Vector3(cx, 2, north), new Vector3(sx, 4, .5f), 0);
        }

        static void Fence(Vector3 a, Vector3 b)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(Vector3.Distance(a, b) / 3f)); // 3 m panels
            float yaw = Mathf.Atan2(-(b - a).z, (b - a).x) * Mathf.Rad2Deg;
            for (int i = 0; i < n; i++)
            {
                Vector3 p = Vector3.Lerp(a, b, (i + .5f) / n);
                Prop("Prop_FencePanel", p.x, p.z, yaw);
            }
        }

        // ------------------------------------------------------------ props

        static int boxes; // static containers placed in this scene

        /// <summary>Parked containers along Z. Some tiers hold two 20-foot boxes instead of one 40-foot.</summary>
        static void Stack(float x, float z, int high)
        {
            Vector3 s = PrefabFactory.ContainerSize;
            for (int i = 0; i < high; i++)
            {
                if (rng.Next(4) == 0)
                    foreach (int e in new[] { -1, 1 }) Prop("Container_20ft_" + Colours[rng.Next(4)], x, z + 3.1f * e, 0, i * s.y);
                else Prop("Container_40ft_" + Colours[rng.Next(4)], x, z, 0, i * s.y);
                boxes++;
            }
            Solid($"Parked stack {x:0} {z:0}", new Vector3(x, s.y * high / 2f, z), new Vector3(s.x, s.y * high, s.z));
        }

        /// <summary>The model's doors face local +X.</summary>
        static void Warehouse(float x, float z, float yaw, string sign)
        {
            var w = Prop("Port_Warehouse", x, z, yaw);
            // The position goes in before TextMeshPro adds its RectTransform; set afterwards, x and y are lost on save.
            var sg = PrefabFactory.Label(world, sign, w.transform.TransformPoint(new Vector3(12.3f, 8.9f, 0)), Quaternion.Euler(0, yaw - 90, 0), 14f, new Color(.12f, .2f, .32f));
            sg.rectTransform.sizeDelta = new Vector2(34, 4);
            bool turn = Mathf.Abs(Mathf.Sin(yaw * Mathf.Deg2Rad)) > .5f;
            Solid("Warehouse " + sign, new Vector3(x, 6, z), turn ? new Vector3(40, 12, 24) : new Vector3(24, 12, 40));
        }

        static void Truck(float x, float z, float yaw)
        {
            scenery.At(x, 0, z, yaw);
            scenery.Box(0, .95f, -1.5f, 1.1f, .25f, 9f, Pal.Black);
            scenery.Box(0, 1.2f, -2.6f, 2.4f, .25f, 7.2f, Pal.DarkSteel);
            scenery.Box(0, 1.9f, 3.1f, 2.4f, 2.2f, 2.2f, Pal.White).Box(0, 2.35f, 4.22f, 2.1f, .9f, .06f, Pal.DarkBlue).Box(0, 1.15f, 4.25f, 2.3f, .5f, .12f, Pal.Black);
            scenery.Box(0, 3.15f, 2.9f, 2.2f, .35f, 1.5f, Pal.White);
            foreach (float s in new[] { -1f, 1f })
            {
                scenery.Box(1.21f * s, 2.3f, 3.2f, .03f, .7f, 1f, Pal.DarkBlue);
                foreach (float wz in new[] { 3.1f, -.2f, -4.2f, -5.3f }) scenery.Cylinder(new Vector3(s * 1.15f - .16f, .52f, wz), new Vector3(s * 1.15f + .16f, .52f, wz), .52f, 14, Pal.Rubber);
            }
            Vector3 bed = scenery.M.MultiplyPoint3x4(new Vector3(0, 1.33f, -2.9f));
            Prop("Container_20ft_Blue", bed.x, bed.z, yaw, bed.y);
            boxes++;
            Solid("Truck", new Vector3(x, 2f, z), Mathf.Abs(Mathf.Sin(yaw * Mathf.Deg2Rad)) > .5f ? new Vector3(11, 4, 2.6f) : new Vector3(2.6f, 4, 11));
            scenery.At(0, 0, 0);
        }

        /// <summary>One 2 m concrete barrier, long side along Z at yaw 0.</summary>
        static void Barrier(float x, float z, float yaw)
        {
            Prop("Prop_JerseyBarrier", x, z, yaw);
            Solid("Barrier", new Vector3(x, .4f, z), Mathf.Abs(Mathf.Sin(yaw * Mathf.Deg2Rad)) > .5f ? new Vector3(2f, .8f, .6f) : new Vector3(.6f, .8f, 2f));
        }

        static void Cone(float x, float z) => Prop("Prop_TrafficCone", x, z);

        /// <summary>The lamp arm points at the crane lane.</summary>
        static void LampTower(float x, float z)
        {
            Prop("Prop_LightPole", x, z, x > 0 ? 180 : 0);
            Solid("Lamp tower", new Vector3(x, 1.5f, z), new Vector3(.8f, 3f, .8f));
        }

        static void Skyline(float x, float z0, float z1, float y, int count, bool alongX = false)
        {
            for (int i = 0; i < count; i++)
            {
                float t = Mathf.Lerp(z0, z1, i / (float)count) + (float)rng.NextDouble() * 6f, h = 8f + (float)rng.NextDouble() * 26f, w = 9f + (float)rng.NextDouble() * 12f;
                if (alongX) scenery.At(t, y, x).Box(0, h / 2, 0, w, h, 10, Pal.Skyline); else scenery.At(x, y, t).Box(0, h / 2, 0, 10, h, w, Pal.Skyline);
            }
            scenery.At(0, 0, 0);
        }

        static void QuayCrane(float x, float z)
        {
            scenery.At(x, 0, z);
            foreach (float lx in new[] { -6f, 6f }) foreach (float lz in new[] { -5f, 5f }) scenery.Box(lx, 13, lz, .9f, 26, .9f, Pal.DarkBlue);
            foreach (float lz in new[] { -5f, 5f }) scenery.Box(0, 26, lz, 13, 1f, 1f, Pal.DarkBlue);
            scenery.Box(8, 27.2f, 0, 52, 1.4f, 2.6f, Pal.DarkBlue).Box(-4, 30, 0, 5, 3.5f, 4, Pal.White);
            scenery.Bar(new Vector3(0, 27, 0), new Vector3(0, 40, 0), .8f, Pal.DarkBlue);
            scenery.Bar(new Vector3(0, 39.5f, 0), new Vector3(30, 28, 0), .3f, Pal.DarkSteel);
            scenery.Bar(new Vector3(0, 39.5f, 0), new Vector3(-16, 28, 0), .3f, Pal.DarkSteel);
            scenery.At(0, 0, 0);
        }

        static void Restricted(string name, float x, float z, float w, float d, string text)
        {
            var g = PrefabFactory.Child(world, name, new Vector3(x, 0, z));
            g.AddComponent<RestrictedZone>().size = new Vector2(w, d);
            paint.At(0, 0, 0).PaintFrame(x, z, w, d, .22f, Pal.PaintRed);
            for (float k = -w / 2 + 1f; k < w / 2 - .4f; k += 1.2f) paint.Paint(x + k, z, .16f, d - .8f, Pal.PaintRed);
            Cone(x - w / 2, z - d / 2); Cone(x + w / 2, z - d / 2); Cone(x - w / 2, z + d / 2); Cone(x + w / 2, z + d / 2);
            PrefabFactory.Label(g.transform, text, new Vector3(0, .05f, 0), Quaternion.Euler(90, 0, 0), 5f, new Color(1f, .9f, .85f));
            scenery.At(0, 0, 0);
        }

        // ------------------------------------------------------------ gameplay objects

        static InspectionPoint Post(string title, float x, float z, float yaw, string observation, string hazard = null, string resolution = null, string resolveLabel = null, GameObject hazardObject = null)
        {
            var g = Place(PrefabFactory.Post, new Vector3(x, 0, z), yaw, world);
            g.name = "Inspect " + title;
            var p = g.GetComponent<InspectionPoint>();
            p.title = title;
            p.observation = observation;
            p.hasHazard = hazard != null;
            p.hazardObservation = hazard;
            p.resolution = resolution;
            p.resolveLabel = resolveLabel;
            p.hazardObject = hazardObject;
            PrefabFactory.Label(g.transform, "INSPECT", new Vector3(0, 1.42f, -.05f), Quaternion.identity, .9f, new Color(.75f, .45f, .05f));
            PrefabFactory.Label(g.transform, title, new Vector3(0, 1.22f, -.05f), Quaternion.identity, .8f, new Color(.1f, .15f, .2f));
            EditorUtility.SetDirty(p);
            return p;
        }

        /// <summary>A hazard to find. The visual faces the player on local -Z; pass removeVisual when resolving it clears the object away.</summary>
        static InspectionPoint YardHazard(string title, float x, float z, float yaw, GameObject visual, bool removeVisual, Vector3 size, string hazard, string resolution, string resolveLabel)
        {
            var g = PrefabFactory.Child(world, "Hazard " + title, new Vector3(x, 0, z), Layers.Obstacle);
            g.transform.rotation = Quaternion.Euler(0, yaw, 0);
            visual.transform.SetParent(g.transform, false);
            var lamp = PrefabFactory.Mesh(g.transform, "HazardTag", new PortMesh().Box(0, 0, 0, .28f, .28f, .03f, Pal.White), Art.LampTodo);
            lamp.transform.localPosition = new Vector3(0, size.y * .55f, -size.z / 2f - .05f);
            var box = g.AddComponent<BoxCollider>();
            box.center = new Vector3(0, size.y / 2f, 0);
            box.size = size;
            var p = g.AddComponent<InspectionPoint>();
            p.title = title;
            p.isStandaloneHazard = p.hasHazard = true;
            p.hazardObservation = hazard;
            p.resolution = resolution;
            p.resolveLabel = resolveLabel;
            p.hazardObject = removeVisual ? visual : null;
            p.lamp = lamp.GetComponent<Renderer>();
            p.lampTodo = Art.LampTodo;
            p.lampHazard = Art.LampHazard;
            p.lampDone = Art.LampDone;
            return p;
        }

        static GameObject Debris(string name, float x, float z, PortMesh mesh)
        {
            var g = PrefabFactory.Mesh(world, name, mesh, Art.Palette);
            g.transform.position = new Vector3(x, 0, z);
            return g;
        }

        static PortMesh Pallets()
        {
            var m = new PortMesh();
            for (int k = 0; k < 3; k++) m.Box(0, .08f + k * .17f, 0, 1.2f, .14f, 1f, Pal.Wood);
            m.Box(.1f, .85f, 0, .9f, .7f, .8f, Pal.Wood);
            m.Cylinder(new Vector3(1.2f, 0, .5f), new Vector3(1.2f, .9f, .5f), .3f, 12, Pal.Blue).Cylinder(new Vector3(-1.1f, .3f, -1f), new Vector3(-.3f, .3f, -1.3f), .3f, 12, Pal.Rust);
            return m;
        }

        static T Create<T>(string name) where T : Component => new GameObject(name).AddComponent<T>();

        static LevelConfig Config(int index, Action<LevelConfig> fill)
        {
            string path = Art.Root + $"Data/Level{index}.asset";
            var c = AssetDatabase.LoadAssetAtPath<LevelConfig>(path);
            if (c == null) AssetDatabase.CreateAsset(c = ScriptableObject.CreateInstance<LevelConfig>(), path);
            c.levelIndex = index;
            fill(c);
            EditorUtility.SetDirty(c);
            return c;
        }

        /// <summary>Places the crane, cargo, players and managers, and wires every reference.</summary>
        static Level Wire(LevelConfig cfg, Vector2 park, Vector3 spawn, float spawnYaw, Vector3 finalPos, float finalYaw, Cargo[] cargos, params InspectionPoint[] points)
        {
            var level = Create<Level>("Level");
            level.config = cfg;

            var craneGo = Place(PrefabFactory.Crane, Vector3.zero);
            var crane = craneGo.GetComponent<CraneController>();
            crane.parkPosition = park;
            crane.gantryVisual.localPosition = new Vector3(0, 0, park.y);
            crane.trolleyVisual.localPosition = new Vector3(park.x, crane.anchorHeight, 0);
            crane.anchor.transform.localPosition = new Vector3(park.x, crane.anchorHeight, park.y);
            var sp = crane.spreader.transform;
            sp.localPosition = new Vector3(park.x, sp.localPosition.y, park.y);
            paint.At(0, 0, 0).PaintFrame(0, park.y, 28f, 13.5f, .2f, Pal.Blue);
            PrefabFactory.Label(world, "CRANE PARK", new Vector3(-15f, .04f, park.y - 4.8f), Quaternion.Euler(90, 90, 0), 5f, new Color(.2f, .5f, .95f));

            var zones = new List<LandingZone>();
            var boxesToMove = new List<CargoContainer>();
            foreach (var c in cargos)
            {
                var g = Place(PrefabFactory.Cargo, new Vector3(c.from.x, 1.3f, c.from.y));
                g.name = "Cargo " + c.id;
                var cc = g.GetComponent<CargoContainer>();
                cc.id = c.id;
                boxesToMove.Add(cc);
                var white = new Color(1f, .97f, .9f);
                PrefabFactory.Label(g.transform, c.id, new Vector3(0, 1.31f, 0), Quaternion.Euler(90, 0, 0), 14f, white);
                foreach (int s in new[] { -1, 1 })
                    PrefabFactory.Label(g.transform, c.id, new Vector3(1.29f * s, .2f, 0), Quaternion.Euler(0, -90f * s, 0), 11f, white);

                var z = Place(PrefabFactory.Zone, new Vector3(c.to.x, 0, c.to.y), 0f, world);
                z.name = "Zone " + c.zone;
                var lz = z.GetComponent<LandingZone>();
                lz.id = c.zone;
                lz.cargoId = c.id;
                zones.Add(lz);
                PrefabFactory.Label(z.transform, c.zone, new Vector3(0, .05f, -4.5f), Quaternion.Euler(90, 0, 0), 10f, new Color(1f, .8f, .2f));
            }
            cfg.transfers = Array.ConvertAll(cargos, c => new LevelConfig.Transfer { cargoId = c.id, zoneId = c.zone });
            EditorUtility.SetDirty(cfg);

            var modes = Create<PlayerModeController>("Player");
            modes.desktopRig = Place(PrefabFactory.Desktop, spawn, spawnYaw).GetComponent<PlayerRig>();
            modes.xrRig = Place(PrefabFactory.Xr, spawn, spawnYaw).GetComponent<PlayerRig>();
            modes.xrRig.gameObject.SetActive(false);
            var sg = new GameObject("SpawnPoint").transform;
            sg.SetPositionAndRotation(spawn, Quaternion.Euler(0, spawnYaw, 0));
            modes.spawn = sg;
            modes.seat = Find(craneGo, "SeatAnchor");
            modes.exitPoint = Find(craneGo, "ExitPoint");
            modes.access = craneGo.GetComponentInChildren<CabinAccess>();

            var input = Create<InputRouter>("Input");
            input.actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(ProjectSetup.InputPath);
            input.travelLever = Find(craneGo, "TravelLever").GetComponent<CraneLever>();
            input.hoistLever = Find(craneGo, "HoistLever").GetComponent<CraneLever>();

            // final check board
            var board = PrefabFactory.Child(world, "FinalCheckBoard", finalPos);
            board.transform.rotation = Quaternion.Euler(0, finalYaw, 0);
            var bm = new PortMesh();
            foreach (float x in new[] { -.9f, .9f }) bm.Box(x, 1f, .06f, .1f, 2f, .1f, Pal.Steel);
            bm.Box(0, 1.5f, 0, 2f, 1.1f, .08f, Pal.DarkGreen).Box(0, 1.5f, -.045f, 1.86f, .96f, .01f, Pal.White);
            PrefabFactory.Mesh(board.transform, "FinalBoardMesh", bm, Art.Palette);
            PrefabFactory.Label(board.transform, "FINAL CHECK", new Vector3(0, 1.7f, -.06f), Quaternion.identity, 1.8f, new Color(.1f, .4f, .2f));
            PrefabFactory.Label(board.transform, "Sign off after parking", new Vector3(0, 1.35f, -.06f), Quaternion.identity, 1.1f, new Color(.15f, .2f, .25f));
            var bc = board.AddComponent<BoxCollider>();
            bc.center = new Vector3(0, 1f, 0);
            bc.size = new Vector3(2f, 2.1f, .4f);

            var systems = new GameObject("Systems");
            level.input = input;
            level.crane = crane;
            level.spreader = crane.spreader;
            level.player = modes;
            level.inspections = systems.AddComponent<InspectionManager>();
            level.inspections.points = points;
            level.tasks = systems.AddComponent<TaskManager>();
            level.tasks.finalCheck = board.AddComponent<FinalCheckPoint>();
            level.score = systems.AddComponent<ScoreManager>();
            level.safety = systems.AddComponent<SafetyManager>();
            level.wind = systems.AddComponent<WindController>();
            level.ui = systems.AddComponent<UIController>();
            level.ui.player = modes;
            level.cargos = boxesToMove.ToArray();
            level.zones = zones.ToArray();
            if (cfg.hints == HintMode.Full) systems.AddComponent<VoiceGuide>();

            var arrow = new GameObject("GuideArrow").AddComponent<GuideArrow>();
            var am = new PortMesh();
            am.Cylinder(new Vector3(0, .5f, 0), Vector3.zero, .28f, 4, Pal.Teal, .01f).Cylinder(new Vector3(0, .5f, 0), new Vector3(0, 1f, 0), .1f, 4, Pal.Teal);
            arrow.visual = PrefabFactory.Mesh(arrow.transform, "ArrowMesh", am, Art.Arrow);

            Ambience();
            new GameObject("XRInteractionManager").AddComponent<UnityEngine.XR.Interaction.Toolkit.XRInteractionManager>();
            foreach (var go in new UnityEngine.Object[] { crane, modes, input }) PrefabUtility.RecordPrefabInstancePropertyModifications(go);
            foreach (var t in new[] { crane.gantryVisual, crane.trolleyVisual, crane.anchor.transform, sp }) PrefabUtility.RecordPrefabInstancePropertyModifications(t);
            PrefabUtility.RecordPrefabInstancePropertyModifications(modes.xrRig.gameObject);
            return level;
        }

        static void Ambience()
        {
            var a = new GameObject("Ambience").AddComponent<AudioSource>();
            a.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(Art.Root + "Resources/Audio/ambience.wav");
            a.loop = true;
            a.playOnAwake = true;
            a.volume = .35f;
        }

        static Transform Find(GameObject root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            throw new Exception("Missing child " + name);
        }

        // ------------------------------------------------------------ scenes

        static readonly Color Haze = new Color(.72f, .8f, .87f);

        static void Daylight() => Sun(new Vector3(52, -38, 0), new Color(1f, .96f, .88f), 1.35f, new Color(.56f, .66f, .78f), new Color(.5f, .53f, .56f), new Color(.3f, .29f, .27f),
            Haze, 90, 420, Art.Sky("Day", new Color(.5f, .55f, .6f), 1.15f, .9f, .04f));

        // Container slots follow the painted grid of the Blender yard: x = ±5.5 and ±8.5, every 13 m along the rails.

        public static void Level1()
        {
            Begin("Level01_Basic");
            boxes = 0;
            Daylight();
            Berth("TRAINING BERTH 1");
            Walls(-24, 38.6f, -46, 46);
            Fence(new Vector3(-24, 0, -46), new Vector3(-24, 0, 46));
            Fence(new Vector3(-24, 0, -46), new Vector3(36, 0, -46));
            Fence(new Vector3(-24, 0, 46), new Vector3(36, 0, 46));
            Stack(-28, 4, 2); Stack(-28, 18, 1);
            Stack(8.5f, 26, 2); Stack(-8.5f, 26, 1); Stack(-5.5f, 26, 1);
            foreach (float z in new[] { 0f, 6f, 12f }) Cone(-17.5f, z);
            QuayCrane(0, 130); QuayCrane(-4, -140);
            Skyline(-190, -200, 220, 0, 22); Skyline(230, -190, 10, 0, 14, true); Skyline(-230, -190, 10, 0, 14, true);

            var cfg = Config(1, c =>
            {
                c.displayName = "Basic Training"; c.sceneName = "Level01_Basic"; c.hints = HintMode.Full;
                c.placementTolerance = .75f; c.swingWarning = 15f; c.passScore = 70; c.wind = false;
                c.briefing = "Clear daylight berth. One container to move.\n\n1. On foot: inspect the spreader, the cargo and the landing area.\n2. Enter the crane cabin from the access post.\n3. Lift container A1 and set it down in zone A1.\n4. Park the crane, exit, and sign the final check board.\n\nFollow the blue arrow. Place within 0.75 m. Pass mark 70.";
            });
            Wire(cfg, new Vector2(0, -26), new Vector3(-21, 0, -20), 100, new Vector3(-15.8f, 0, -12), 90,
                new[] { new Cargo("A1", "A1", -5.5f, -13, 5.5f, 0) },
                Post("Spreader", -3, -26, 90, "The four twistlocks turn freely. Cables run straight, with no broken strands. The headblock pins are in place."),
                Post("Cargo A1", -7.8f, -13, 90, "Doors sealed, corner castings sound, weight plate reads 1.6 t. Nothing is loose on the roof."),
                Post("Landing area", 2.4f, 0, 90, "The painted zone is level, dry and empty. Nobody is inside the rails."));
            End();
            Count(cfg);
        }

        public static void Level2()
        {
            Begin("Level02_Operational");
            boxes = 0;
            Sun(new Vector3(32, 62, 0), new Color(1f, .86f, .68f), 1.35f, new Color(.5f, .58f, .7f), new Color(.52f, .48f, .44f), new Color(.28f, .25f, .22f),
                new Color(.82f, .77f, .7f), 90, 380, Art.Sky("Afternoon", new Color(.55f, .5f, .45f), 1.1f, 1.25f, .05f));
            GroundPlane(-220, 220, -220, 220, Art.Asphalt);
            Yard();
            Walls(-24, 22, -46, 46);
            // in-span obstacles
            Stack(-8.5f, 0, 2); Stack(-5.5f, 0, 1); Stack(8.5f, 0, 2); Stack(8.5f, 13, 1); Stack(-8.5f, 13, 2);
            Stack(8.5f, -13, 2); Stack(8.5f, -26, 1); Stack(-8.5f, -26, 2);
            // yard rows
            Stack(-28, -24, 2); Stack(-28, -10, 2); Stack(-28, 4, 1); Stack(-28, 18, 2);
            Warehouse(-55, 0, 0, "STORAGE YARD 2");
            Warehouse(50, 0, 180, "BONDED WAREHOUSE");
            Warehouse(0, 72, 90, "MAINTENANCE");
            Truck(-19, -38, 90);
            foreach (float z in new[] { -18f, -16f, -14f, 5f, 7f }) Barrier(-15.8f, z, 0);
            foreach (float x in new[] { -8f, -6f, -4f, 4f, 6f }) Barrier(x, 40, 90);
            Fence(new Vector3(-24, 0, -46), new Vector3(22, 0, -46));
            Fence(new Vector3(22, 0, -46), new Vector3(22, 0, 46));
            Restricted("Restricted maintenance bay", 0, 9.5f, 4.4f, 3.5f, "KEEP OUT");
            Skyline(-170, -160, 160, 0, 16); Skyline(170, -160, 160, 0, 16); Skyline(180, -160, 160, 0, 16, true); Skyline(-180, -160, 160, 0, 16, true);

            var cfg = Config(2, c =>
            {
                c.displayName = "Operational Training"; c.sceneName = "Level02_Operational"; c.hints = HintMode.Limited;
                c.placementTolerance = .5f; c.swingWarning = 10f; c.passScore = 75; c.wind = false;
                c.briefing = "Cluttered storage yard. Three containers to move around parked stacks.\n\n• Inspect the spreader, cargo and landing area. Something is not right: find it, report it, resolve it.\n• There is one more safety hazard somewhere in the yard.\n• Keep yourself and every load out of the red restricted area.\n\nPlace within 0.5 m. Swing limit 10°. Pass mark 75.";
            });
            var spill = new PortMesh();
            spill.Cylinder(new Vector3(0, .004f, 0), new Vector3(0, .012f, 0), 1.3f, 18, Pal.Black).Cylinder(new Vector3(-.4f, .3f, .1f), new Vector3(.45f, .3f, -.1f), .3f, 14, Pal.Blue).Box(0, .3f, -.31f, .4f, .2f, .02f, Pal.Yellow);
            Wire(cfg, new Vector2(0, 26), new Vector3(-21, 0, 20), 80, new Vector3(-15.8f, 0, 13), 90,
                new[] { new Cargo("B1", "B1", -5.5f, -13, 5.5f, 13), new Cargo("B2", "B2", 5.5f, -13, -5.5f, 13), new Cargo("B3", "B3", -8.5f, -13, 5.5f, 0) },
                Post("Spreader", -3, 26, 90, "Twistlocks move freely and the frame is straight. No cable damage."),
                Post("Cargo B1", -3.2f, -13, -90, "Doors sealed and castings sound. Container B1 is ready to lift."),
                Post("Landing area B1", 2.6f, 14.5f, 90, "", "Pallets and drums have been left inside landing zone B1. A container set down here would crush them and tip.",
                    "Yard control can send a forklift to clear zone B1.", "Clear the obstruction", Debris("Landing obstruction", 5.5f, 14, Pallets())),
                YardHazard("Fuel spill", -19, -4, 200, PrefabFactory.Mesh(null, sceneName + "_YardHazard", spill, Art.Palette), true, new Vector3(1.4f, 1f, 1.1f),
                    "A drum has tipped over and is leaking fuel across the walkway. Slip and fire risk.",
                    "The spill team can absorb the fuel and remove the drum.", "Call the spill team"));
            End();
            Count(cfg);
        }

        public static void Level3()
        {
            Begin("Level03_Assessment");
            boxes = 0;
            Sun(new Vector3(38, -60, 0), new Color(.86f, .9f, .96f), .95f, new Color(.46f, .52f, .6f), new Color(.44f, .47f, .5f), new Color(.24f, .25f, .26f),
                new Color(.6f, .66f, .71f), 60, 300, Art.Sky("Overcast", new Color(.45f, .47f, .5f), .85f, .6f, 0f));
            Berth("BERTH 3");
            Walls(-24, 38.6f, -46, 46);
            // narrow bays: the destinations lie between these stacks, 0.5 m clear on each side
            Stack(-8.5f, 13, 2); Stack(-2.5f, 13, 1); Stack(2.5f, 13, 1); Stack(8.5f, 13, 2);
            Stack(-8.5f, 26, 2); Stack(2.5f, 26, 1); Stack(8.5f, 26, 2);
            Stack(8.5f, -13, 2); Stack(8.5f, 0, 1);
            Stack(-28, -24, 2); Stack(-28, -10, 3); Stack(-28, 18, 2); Stack(-28, 32, 1);
            QuayCrane(4, 130); QuayCrane(4, -130);
            Fence(new Vector3(-24, 0, -46), new Vector3(-24, 0, 46));
            foreach (float z in new[] { -8f, -6f, -4f, 10f, 12f }) Barrier(18, z, 0);
            Restricted("Restricted maintenance area", 0, 1, 4.4f, 4, "KEEP OUT");
            Skyline(-190, -200, 200, 0, 18);

            // Port_WindFlag_Pole; its cloth shows the live wind and is drawn larger so the cabin can read it.
            var pole = BlenderModels.Place("Port_WindFlag_Pole", world, new Vector3(-15.5f, 0, 3));
            var cloth = pole.transform.Find("Port_WindFlag_Cloth");
            cloth.localScale = Vector3.one * 1.8f;
            cloth.gameObject.AddComponent<FlagVisual>().filter = cloth.GetComponent<MeshFilter>();

            var cfg = Config(3, c =>
            {
                c.displayName = "Readiness Assessment"; c.sceneName = "Level03_Assessment"; c.hints = HintMode.Minimal;
                c.placementTolerance = .25f; c.swingWarning = 8f; c.passScore = 80;
                c.wind = true; c.windDirection = new Vector3(1f, 0f, .25f); c.windMean = .09f; c.windGust = .07f; c.windSeed = 7; // the long cable makes each unit of wind push further
                c.briefing = "Wind-exposed berth. Four containers into narrow bays beside stacked cargo. No arrows.\n\n• Complete all inspections. Expect more than one hazard.\n• Watch the wind flag and the load. Correct for drift before lowering.\n• Stay clear of the red restricted area.\n\nPlace within 0.25 m. Swing limit 8°. Pass mark 80.";
            });
            var damaged = BlenderModels.Place("Container_40ft_Damaged", null, Vector3.zero, 90f, Layers.Obstacle);
            boxes++;
            var door = new PortMesh();
            door.At(-5.5f, 0, -19.2f, 0).Box(-1.2f, 1.3f, -.55f, .06f, 2.3f, 1.1f, Pal.Orange).Box(-1.2f, 1.3f, -.55f, .1f, 2.3f, .06f, Pal.LightGrey);
            Wire(cfg, new Vector2(0, -26), new Vector3(-21, 0, -20), 100, new Vector3(-15.8f, 0, -12), 90,
                new[] { new Cargo("C1", "C1", -5.5f, -13, -5.5f, 13), new Cargo("C2", "C2", 5.5f, -13, 5.5f, 13), new Cargo("C3", "C3", -8.5f, -13, -5.5f, 26), new Cargo("C4", "C4", 5.5f, 0, 5.5f, 26) },
                Post("Spreader", -3, -27.5f, 90, "Twistlocks, frame and cables are in good order. The wind is moving the headblock slightly; that is expected."),
                Post("Cargo C1", -3.2f, -13, -90, "", "A door on container C1 is unlatched and swinging in the wind. It could tear off during the lift.",
                    "The yard crew can latch and reseal the door.", "Reseal the door", Debris("Open door", 0, 0, door)),
                Post("Landing area C1", -5.5f, 5.6f, 0, "", "Loose pallets and drums have blown into landing zone C1.",
                    "The yard crew can remove the debris from zone C1.", "Clear the zone", Debris("Landing obstruction", -5.5f, 9, Pallets())),
                YardHazard("Damaged container", -20, 12, -90, damaged, false, new Vector3(12.2f, 2.59f, 2.54f),
                    "This container has a crushed side wall and deep rust along the frame. It could fold if anyone lifts it or stacks on it.",
                    "The yard crew can tag it out of service, so nobody lifts it.", "Tag out of service"));
            End();
            Count(cfg);
        }

        static void Count(LevelConfig c) => Debug.Log($"[Generator] {c.sceneName}: {boxes + c.transfers.Length} containers on the ground, {c.transfers.Length} transfers");

        public static void Sandbox()
        {
            Begin("CraneSandbox");
            boxes = 0;
            Daylight();
            GroundPlane(-60, 60, -60, 60, Art.Ground);
            Yard();
            Walls(-45, 45, -45, 45);
            Stack(6, 0, 1);
            var cfg = Config(0, c =>
            {
                c.displayName = "Crane Sandbox"; c.sceneName = "CraneSandbox"; c.hints = HintMode.Full;
                c.placementTolerance = .75f; c.swingWarning = 15f; c.passScore = 0; c.briefing = "Physics test area.";
            });
            Wire(cfg, new Vector2(0, -14), new Vector3(-20, 0, -20), 60, new Vector3(-15.8f, 0, 2), 90,
                new[] { new Cargo("T1", "T1", 0, 0, 0, 14), new Cargo("T2", "T2", -5, 0, -5, 14) },
                Post("Spreader", -3.4f, -14, 90, "Test."), Post("Cargo", -8.5f, 0, 90, "Test."), Post("Landing area", 3.4f, 14, -90, "Test."));
            End();
        }

        public static void Menu()
        {
            Begin("MainMenu");
            Sun(new Vector3(24, -48, 0), new Color(1f, .84f, .66f), 1.4f, new Color(.5f, .58f, .72f), new Color(.55f, .5f, .48f), new Color(.28f, .26f, .25f),
                new Color(.84f, .78f, .74f), 80, 400, Art.Sky("Morning", new Color(.5f, .5f, .55f), 1.15f, 1.1f, .05f));
            Berth("PORT CRANE VR");
            Stack(-5.5f, 13, 2); Stack(-8.5f, 13, 1); Stack(8.5f, 13, 2); Stack(5.5f, 13, 1); Stack(-5.5f, 26, 1); Stack(8.5f, 26, 2); Stack(-8.5f, -13, 1); Stack(8.5f, -13, 1);
            Stack(-28, 4, 2); Stack(-28, 18, 3);
            QuayCrane(0, 130);
            Skyline(-190, -200, 220, 0, 22); Skyline(230, -190, 10, 0, 14, true);

            // A posed crane for the backdrop: visuals only.
            var crane = BlenderModels.Place("MemberA_Crane", world, Vector3.zero);
            crane.name = "BackdropCrane";
            crane.transform.Find("Crane_Rails").gameObject.SetActive(false); // Yard() laid them already
            Prop("Container_40ft_Orange", 0, 0, 0, 11.65f - PrefabFactory.ContainerSize.y);

            var modes = Create<PlayerModeController>("Player");
            Vector3 spawn = new Vector3(-25, 0, -29);
            modes.desktopRig = Place(PrefabFactory.Desktop, spawn, 24).GetComponent<PlayerRig>();
            modes.xrRig = Place(PrefabFactory.Xr, spawn, 24).GetComponent<PlayerRig>();
            modes.xrRig.gameObject.SetActive(false);
            modes.spawn = new GameObject("SpawnPoint").transform;
            modes.spawn.SetPositionAndRotation(spawn, Quaternion.Euler(0, 20, 0));
            var ui = Create<UIController>("UI");
            ui.player = modes;
            ui.dockLeft = true;
            ui.gameObject.AddComponent<MenuController>().ui = ui;
            Ambience();
            new GameObject("XRInteractionManager").AddComponent<UnityEngine.XR.Interaction.Toolkit.XRInteractionManager>();
            End();
        }

        public static void RegisterScenes()
        {
            var list = new List<EditorBuildSettingsScene>();
            foreach (string s in new[] { "MainMenu", "Level01_Basic", "Level02_Operational", "Level03_Assessment" })
                list.Add(new EditorBuildSettingsScene(Art.Root + "Scenes/" + s + ".unity", true));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
