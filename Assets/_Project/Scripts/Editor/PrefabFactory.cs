using System;
using System.IO;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;

namespace PortCrane.EditorTools
{
    /// <summary>Builds the reusable prefabs: crane, container, landing zone, inspection post, players.</summary>
    public static class PrefabFactory
    {
        public static GameObject Crane, Cargo, Zone, Post, Desktop, Xr;
        public static readonly Vector3 ContainerSize = new Vector3(2.44f, 2.59f, 12.19f); // 40 ft, as modelled

        public static void Build()
        {
            Crane = Save("Crane", BuildCrane());
            Cargo = Save("CargoContainer", BuildCargo());
            Zone = Save("LandingZone", BuildZone());
            Post = Save("InspectionPost", BuildPost());
            Desktop = Save("DesktopRig", BuildDesktop());
            Xr = Save("XRRig", BuildXr());
        }

        static GameObject Save(string name, GameObject go)
        {
            go.name = name;
            string path = Art.Root + "Prefabs/" + name + ".prefab";
            var p = PrefabUtility.SaveAsPrefabAsset(go, path);
            UnityEngine.Object.DestroyImmediate(go);
            return p;
        }

        // ------------------------------------------------------------ helpers

        public static GameObject Child(Transform parent, string name, Vector3 local, int layer = 0)
        {
            var g = new GameObject(name) { layer = layer };
            g.transform.SetParent(parent, false);
            g.transform.localPosition = local;
            return g;
        }

        public static GameObject Mesh(Transform parent, string name, PortMesh mesh, Material mat, int layer = 0)
        {
            var g = Child(parent, name, Vector3.zero, layer);
            g.AddComponent<MeshFilter>().sharedMesh = mesh.Save(Art.Root + "Models/" + name + ".asset");
            g.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return g;
        }

        public static BoxCollider Box(Transform parent, string name, Vector3 centre, Vector3 size, int layer, bool trigger = false)
        {
            var b = Child(parent, name, centre, layer).AddComponent<BoxCollider>();
            b.size = size;
            b.isTrigger = trigger;
            return b;
        }

        public static TextMeshPro Label(Transform parent, string text, Vector3 local, Quaternion rot, float size, Color color)
        {
            var g = Child(parent, "Label " + text, local);
            g.transform.localRotation = rot;
            var t = g.AddComponent<TextMeshPro>();
            t.rectTransform.sizeDelta = new Vector2(6f, 2f);
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAlignmentOptions.Center;
            t.fontStyle = FontStyles.Bold;
            return t;
        }

        static LineRenderer Line(Transform parent, string name, Material m, float width, int count)
        {
            var l = Child(parent, name, Vector3.zero).AddComponent<LineRenderer>();
            l.sharedMaterial = m;
            l.startWidth = l.endWidth = width;
            l.positionCount = count;
            l.useWorldSpace = true;
            l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return l;
        }

        // ------------------------------------------------------------ crane

        static GameObject BuildCrane()
        {
            var root = new GameObject("Crane");
            var crane = root.AddComponent<CraneController>();
            var hoist = root.AddComponent<HoistController>();
            var cable = root.AddComponent<CableVisual>();
            var audio = root.AddComponent<CraneAudio>();

            // The Blender crane is one hierarchy; its parts move on to the objects that drive them.
            var model = BlenderModels.Place("MemberA_Crane", null, Vector3.zero);
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            var parts = model.GetComponentsInChildren<Transform>();
            foreach (var t in parts) t.SetParent(null, true);
            Transform Part(string name, Transform parent, int layer = Layers.Crane)
            {
                var t = Array.Find(parts, x => x.name == name);
                if (t == null) throw new Exception("The crane model has no part named " + name);
                t.gameObject.layer = layer;
                t.SetParent(parent, true);
                return t;
            }

            // gantry ------------------------------------------------------
            var gantry = Child(root.transform, "Gantry", Vector3.zero, Layers.Crane);
            var grb = gantry.AddComponent<Rigidbody>();
            grb.isKinematic = true;
            Part("Crane_Gantry", gantry.transform);
            foreach (int s in new[] { -1, 1 })
            {
                Box(gantry.transform, "Crane sill", new Vector3(12f * s, 2.6f, 0f), new Vector3(.8f, .8f, 7f), Layers.Crane);
                foreach (int z in new[] { -1, 1 })
                {
                    Box(gantry.transform, "Crane bogie", new Vector3(12f * s, .8f, 4f * z), new Vector3(1.4f, 1.5f, 3.2f), Layers.Crane);
                    Box(gantry.transform, "Crane leg", new Vector3(12f * s, 10.75f, 4f * z), new Vector3(1f, 18.5f, 1f), Layers.Crane);
                }
            }

            // trolley + cabin --------------------------------------------
            var trolley = Child(gantry.transform, "Trolley", new Vector3(0f, crane.anchorHeight, 0f), Layers.Crane);
            Part("Crane_Trolley", trolley.transform);
            var shell = Array.Find(parts, x => x.name == "Crane_Cabin");
            var cabin = Child(trolley.transform, "Cabin", shell.position - trolley.transform.position, Layers.Crane);
            foreach (string n in new[] { "Crane_Cabin", "Crane_Cabin_Glass", "Crane_Console", "Crane_Screen", "Crane_Seat" }) Part(n, cabin.transform);
            cabin.transform.Find("Crane_Cabin_Glass").GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var seat = Child(cabin.transform, "SeatAnchor", new Vector3(0f, 1.36f, -.15f));
            var console = Child(cabin.transform, "Console", new Vector3(-.55f, 1.035f, .82f)); // on the face of Crane_Screen
            console.transform.localRotation = Quaternion.Euler(15f, 0f, 0f);
            console.AddComponent<CabinConsole>();

            Lever(Part("Crane_Lever_Left", cabin.transform), "TravelLever", true, "TRAVEL");
            Lever(Part("Crane_Lever_Right", cabin.transform), "HoistLever", false, "HOIST");
            var stop = Part("Crane_EStop_Button", cabin.transform);
            Button(cabin.transform, CabinButton.Kind.EmergencyStop, stop.localPosition, Pal.Red, .045f, "STOP", stop);
            Button(cabin.transform, CabinButton.Kind.LockRelease, new Vector3(.2f, .83f, .8f), Pal.Green, .045f, "LOCK");
            Button(cabin.transform, CabinButton.Kind.ResetStop, new Vector3(.42f, .83f, .8f), Pal.Blue, .045f, "RESET");
            Button(cabin.transform, CabinButton.Kind.Exit, new Vector3(.64f, .83f, .8f), Pal.White, .045f, "EXIT");

            var motor = Child(trolley.transform, "Motor", new Vector3(0f, 1.5f, 0f));
            var src = motor.AddComponent<AudioSource>();
            src.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(Art.Root + "Resources/Audio/motor.wav");
            src.loop = true;
            src.volume = 0f;
            src.spatialBlend = 1f;
            src.minDistance = 8f;
            src.maxDistance = 70f;
            audio.motor = src;
            audio.muffle = motor.AddComponent<AudioLowPassFilter>();

            // ground access ----------------------------------------------
            var post = Child(gantry.transform, "AccessPost", new Vector3(-14.2f, 0f, -1f));
            post.transform.localRotation = Quaternion.Euler(0f, 90f, 0f); // read from outside the crane
            var pm = new PortMesh();
            pm.Box(0, .55f, 0, .12f, 1.1f, .12f, Pal.DarkSteel).Box(0, 1.35f, 0, .9f, .55f, .08f, Pal.Yellow).Box(0, 1.35f, -.045f, .8f, .45f, .02f, Pal.Black);
            Mesh(post.transform, "AccessPostMesh", pm, Art.Palette);
            Label(post.transform, "CRANE ACCESS", new Vector3(0f, 1.42f, -.06f), Quaternion.identity, .9f, new Color(1f, .78f, .2f));
            Label(post.transform, "Enter cabin", new Vector3(0f, 1.25f, -.06f), Quaternion.identity, .7f, Color.white);
            post.AddComponent<BoxCollider>().size = new Vector3(1f, 1.7f, .5f);
            post.GetComponent<BoxCollider>().center = new Vector3(0f, .85f, 0f);
            post.AddComponent<CabinAccess>();
            var exit = Child(gantry.transform, "ExitPoint", new Vector3(-16.6f, 0f, -1f));
            exit.transform.localRotation = Quaternion.Euler(0f, -60f, 0f);

            // hanging assembly -------------------------------------------
            var anchor = Child(root.transform, "HoistAnchor", new Vector3(0f, crane.anchorHeight, 0f));
            var arb = anchor.AddComponent<Rigidbody>();
            arb.isKinematic = true;
            arb.interpolation = RigidbodyInterpolation.Interpolate;

            var sp = Child(root.transform, "Spreader", Vector3.zero, Layers.Load);
            var spreader = sp.AddComponent<SpreaderController>();
            sp.transform.localPosition = new Vector3(0f, crane.anchorHeight - hoist.startLength - spreader.topOffset, 0f);
            Part("Crane_Spreader", sp.transform, Layers.Load).localPosition = new Vector3(0f, spreader.topOffset, 0f); // its origin is the headblock top
            var body = sp.AddComponent<Rigidbody>();
            body.mass = 800f;
            body.linearDamping = .2f;
            body.angularDamping = 1f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.sleepThreshold = 0f;
            body.solverIterations = 24;
            body.solverVelocityIterations = 8;
            var col = sp.AddComponent<BoxCollider>();
            col.size = new Vector3(2.44f, .45f, 12.2f); // the frame; twistlocks reach into the container corners
            var joint = sp.AddComponent<ConfigurableJoint>();
            joint.connectedBody = arb;
            joint.autoConfigureConnectedAnchor = false;
            joint.anchor = new Vector3(0f, spreader.topOffset, 0f);
            joint.connectedAnchor = Vector3.zero;
            joint.xMotion = joint.yMotion = joint.zMotion = ConfigurableJointMotion.Limited;
            joint.linearLimit = new SoftJointLimit { limit = hoist.startLength };
            // Four parallel falls keep a real spreader level and square to the crane: it swings without turning.
            joint.angularXMotion = joint.angularYMotion = joint.angularZMotion = ConfigurableJointMotion.Locked;
            joint.enableCollision = false;
            spreader.body = body;
            spreader.box = col;
            sp.AddComponent<LoadCollision>();

            cable.trolley = trolley.transform;
            cable.spreader = sp.transform;
            cable.lines = new LineRenderer[4];
            for (int i = 0; i < 4; i++) cable.lines[i] = Line(root.transform, "Cable" + i, Art.Cable, .05f, 2);

            hoist.joint = joint;
            hoist.anchor = arb;
            hoist.spreader = spreader;
            crane.anchor = arb;
            crane.gantryVisual = gantry.transform;
            crane.trolleyVisual = trolley.transform;
            crane.hoist = hoist;
            crane.spreader = spreader;
            foreach (var t in parts) if (t != null && t.parent == null) UnityEngine.Object.DestroyImmediate(t.gameObject); // root, ground rails, static cables
            return root;
        }

        static void Lever(Transform model, string name, bool twoAxis, string label)
        {
            var g = Child(model.parent, name, model.localPosition, Layers.Crane);
            var c = g.AddComponent<SphereCollider>();
            c.isTrigger = true;
            c.center = new Vector3(0, .14f, 0);
            c.radius = .1f;
            var lever = g.AddComponent<CraneLever>();
            lever.twoAxis = twoAxis;
            lever.stick = Child(g.transform, "Stick", Vector3.zero).transform;
            model.SetParent(lever.stick, true);
            Label(g.transform, label, new Vector3(0, -.02f, -.12f), Quaternion.Euler(90, 0, 0), .35f, Color.white);
        }

        static void Button(Transform cabin, CabinButton.Kind kind, Vector3 pos, Pal color, float radius, string label, Transform model = null)
        {
            var g = Child(cabin, "Button" + kind, pos, Layers.Crane);
            var c = g.AddComponent<BoxCollider>();
            c.isTrigger = true;
            c.size = new Vector3(radius * 2.4f, .08f, radius * 2.4f);
            var cap = Child(g.transform, "Cap", Vector3.zero);
            if (model != null) model.SetParent(cap.transform, true);
            else Mesh(cap.transform, "Button" + kind + "Mesh", new PortMesh().Cylinder(new Vector3(0, -.01f, 0), new Vector3(0, .03f, 0), radius, 14, color), Art.Palette);
            var b = g.AddComponent<CabinButton>();
            b.kind = kind;
            b.cap = cap.transform;
            b.range = 2f;
            Label(g.transform, label, model != null ? new Vector3(0, -.02f, .09f) : new Vector3(0, -.005f, -radius - .03f), Quaternion.Euler(90, 0, 0), .4f, Color.white); // always on the operator's side or beside the box
        }

        // ------------------------------------------------------------ level objects

        static GameObject BuildCargo()
        {
            var g = new GameObject("Cargo") { layer = Layers.Load };
            BlenderModels.Place("Container_40ft_Orange", g.transform, new Vector3(0f, -ContainerSize.y / 2f, 0f), 0f, Layers.Load);
            var rb = g.AddComponent<Rigidbody>();
            rb.mass = 1600f;
            rb.isKinematic = true;
            rb.linearDamping = .2f;
            rb.angularDamping = .5f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.solverIterations = 24;
            rb.solverVelocityIterations = 8;
            var box = g.AddComponent<BoxCollider>();
            box.size = ContainerSize;
            var c = g.AddComponent<CargoContainer>();
            c.body = rb;
            c.box = box;
            g.AddComponent<LoadCollision>();
            return g;
        }

        static GameObject BuildZone()
        {
            var g = new GameObject("Zone");
            var z = g.AddComponent<LandingZone>();
            var v = BlenderModels.Place("Port_LandingZone", g.transform, new Vector3(0f, .015f, 0f));
            foreach (var r in v.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            z.outline = new Renderer[] { v.GetComponent<MeshRenderer>() };
            z.doneMaterial = Art.ZoneDone;
            return g;
        }

        static GameObject BuildPost()
        {
            var g = new GameObject("Post");
            var m = new PortMesh();
            m.Box(0, .03f, 0, .5f, .06f, .5f, Pal.DarkSteel).Box(0, .6f, 0, .08f, 1.2f, .08f, Pal.Steel);
            m.Box(0, 1.3f, 0, .95f, .6f, .06f, Pal.DarkBlue).Box(0, 1.3f, -.035f, .87f, .52f, .01f, Pal.White);
            Mesh(g.transform, "PostMesh", m, Art.Palette);
            var lamp = Mesh(g.transform, "PostLamp", new PortMesh().Cylinder(new Vector3(0, 1.62f, 0), new Vector3(0, 1.82f, 0), .1f, 10, Pal.White), Art.LampTodo);
            var box = g.AddComponent<BoxCollider>();
            box.center = new Vector3(0, .95f, 0);
            box.size = new Vector3(1f, 1.9f, .5f);
            var p = g.AddComponent<InspectionPoint>();
            p.lamp = lamp.GetComponent<Renderer>();
            p.lampTodo = Art.LampTodo;
            p.lampHazard = Art.LampHazard;
            p.lampDone = Art.LampDone;
            return g;
        }

        // ------------------------------------------------------------ players

        static void Fader(Transform cam)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            UnityEngine.Object.DestroyImmediate(q.GetComponent<Collider>());
            q.name = "Fader";
            q.transform.SetParent(cam, false);
            q.transform.localPosition = new Vector3(0, 0, .09f);
            q.transform.localScale = Vector3.one * .8f;
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = Art.Fade;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            q.AddComponent<ScreenFader>().quad = r;
        }

        static Camera Cam(GameObject g)
        {
            var cam = g.AddComponent<Camera>();
            cam.nearClipPlane = .05f;
            cam.farClipPlane = 600f;
            cam.fieldOfView = 65f;
            g.AddComponent<AudioListener>();
            g.AddComponent<UniversalAdditionalCameraData>();
            g.tag = "MainCamera";
            Fader(g.transform);
            return cam;
        }

        static GameObject BuildDesktop()
        {
            var g = new GameObject("Desktop") { layer = Layers.Player };
            var cc = g.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = .3f;
            cc.center = new Vector3(0, .9f, 0);
            var rig = g.AddComponent<DesktopRig>();
            var cg = Child(g.transform, "Camera", new Vector3(0, 1.65f, 0));
            rig.cam = Cam(cg);
            cg.GetComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            rig.body = cc;
            return g;
        }

        static InputActionProperty Act(string name, string type, params string[] paths)
        {
            var a = new InputAction(name, type == "Button" ? InputActionType.Button : InputActionType.Value, expectedControlType: type);
            foreach (var p in paths) a.AddBinding(p);
            return new InputActionProperty(a);
        }

        static void Pose(GameObject g, string device)
        {
            var d = g.AddComponent<TrackedPoseDriver>();
            bool head = device.Contains("HMD");
            d.positionInput = Act("Position", "Vector3", device + (head ? "/centerEyePosition" : "/devicePosition"));
            d.rotationInput = Act("Rotation", "Quaternion", device + (head ? "/centerEyeRotation" : "/deviceRotation"));
            d.trackingStateInput = Act("State", "Integer", device + "/trackingState");
            d.ignoreTrackingState = head;
        }

        static void Read(XRInputButtonReader r, string hand, string control)
        {
            r.inputSourceMode = XRInputButtonReader.InputSourceMode.InputAction;
            r.inputActionPerformed = new InputAction(control, InputActionType.Button, $"<XRController>{{{hand}}}/{{{control}}}");
            r.inputActionValue = new InputAction(control + "Value", InputActionType.Value, $"<XRController>{{{hand}}}/{{{control}}}", expectedControlType: "Axis");
        }

        static GameObject BuildXr()
        {
            var g = new GameObject("XR");
            var rig = g.AddComponent<XRRig>();
            var origin = g.AddComponent<XROrigin>();
            var offset = Child(g.transform, "Camera Offset", Vector3.zero);
            var cg = Child(offset.transform, "Camera", Vector3.zero);
            var cam = Cam(cg);
            Pose(cg, "<XRHMD>");
            origin.Camera = cam;
            origin.CameraFloorOffsetObject = offset;
            origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Floor;
            origin.CameraYOffset = 0f;
            rig.origin = origin;
            rig.cam = cam;

            var mediator = g.AddComponent<LocomotionMediator>(); // brings its XRBodyTransformer
            g.GetComponent<XRBodyTransformer>().xrOrigin = origin;
            rig.teleport = g.AddComponent<TeleportationProvider>();
            rig.teleport.mediator = mediator;
            rig.snapTurn = g.AddComponent<SnapTurnProvider>();
            rig.snapTurn.mediator = mediator;
            rig.snapTurn.turnAmount = 30f;
            rig.snapTurn.enableTurnAround = false;
            rig.snapTurn.leftHandTurnInput.inputSourceMode = XRInputValueReader.InputSourceMode.Unused;
            rig.snapTurn.rightHandTurnInput.inputSourceMode = XRInputValueReader.InputSourceMode.InputAction;
            rig.snapTurn.rightHandTurnInput.inputAction = new InputAction("SnapTurn", InputActionType.Value, "<XRController>{RightHand}/{Primary2DAxis}", expectedControlType: "Vector2");

            foreach (string hand in new[] { "LeftHand", "RightHand" })
            {
                var h = Child(offset.transform, hand, Vector3.zero);
                Pose(h, $"<XRController>{{{hand}}}");
                var body = new PortMesh();
                body.Box(0, -.01f, -.03f, .045f, .035f, .14f, Pal.DarkSteel).Cylinder(new Vector3(0, .01f, .03f), new Vector3(0, .02f, .03f), .035f, 14, Pal.Grey);
                Mesh(h.transform, "Controller", body, Art.Palette);

                var ray = Child(h.transform, "Ray", Vector3.zero);
                var ri = ray.AddComponent<XRRayInteractor>();
                ri.lineType = XRRayInteractor.LineType.StraightLine;
                ri.maxRaycastDistance = 10f;
                ri.raycastTriggerInteraction = QueryTriggerInteraction.Collide; // cabin buttons are triggers
                ri.enableUIInteraction = true;
                Read(ri.selectInput, hand, "TriggerButton");
                Read(ri.uiPressInput, hand, "TriggerButton");
                var lv = ray.AddComponent<XRInteractorLineVisual>(); // adds its LineRenderer
                ray.GetComponent<LineRenderer>().sharedMaterial = Art.Arc;
                lv.lineWidth = .004f;
                lv.lineLength = 8f;
                lv.validColorGradient = Solid(new Color(.3f, .9f, 1f, 1f));
                lv.invalidColorGradient = Solid(new Color(1f, 1f, 1f, .35f));

                var direct = Child(h.transform, "Direct", Vector3.zero);
                var sc = direct.AddComponent<SphereCollider>();
                sc.isTrigger = true;
                sc.radius = .08f;
                var drb = direct.AddComponent<Rigidbody>();
                drb.isKinematic = true;
                drb.useGravity = false;
                var di = direct.AddComponent<XRDirectInteractor>();
                Read(di.selectInput, hand, "GripButton");

                if (hand == "RightHand") rig.rightHand = h.transform;
                else
                {
                    var wrist = Child(h.transform, "Wrist", new Vector3(.02f, .1f, -.02f));
                    wrist.transform.localRotation = Quaternion.Euler(35f, 0f, 0f);
                    rig.wristAnchor = wrist.transform;
                }
            }

            rig.arc = Line(g.transform, "TeleportArc", Art.Arc, .02f, 2);
            rig.arc.enabled = false;
            var ret = Mesh(g.transform, "Reticle", new PortMesh().Cylinder(Vector3.zero, new Vector3(0, .02f, 0), .35f, 24, Pal.Green), Art.ZoneDone);
            rig.reticle = ret.transform;
            ret.SetActive(false);
            return g;
        }

        static Gradient Solid(Color c)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(c, 0f), new GradientColorKey(c, 1f) }, new[] { new GradientAlphaKey(c.a, 0f), new GradientAlphaKey(c.a, 1f) });
            return g;
        }
    }
}
