using System.Collections.Generic;
using System.IO;
using Cookin.Interaction;
using Cookin.Simulation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace Cookin.Rendering.Editor
{
    /// <summary>Rebuilds the kitchen scene from code. All sizes and positions here are real millimetres.</summary>
    public static class KitchenSceneBuilder
    {
        const string ScenePath = "Assets/Cookin/Scenes/Kitchen.unity";
        const string GeneratedFolder = "Assets/Cookin/Rendering/Generated";
        const float BoardTop = 20f;
        const float HobTop = 12f, BaseThickness = 4f;
        /// <summary>Inside sizes in millimetres; filling in litres.</summary>
        const float PotRadius = 100f, PotDepth = 110f, PotFilling = 2.2f, PanRadius = 130f, PanDepth = 40f, PanFilling = 0.05f;

        static Vector3 PotFloor => Millimetres(-160f, HobTop + BaseThickness, 440f);
        static Vector3 PanFloor => Millimetres(165f, HobTop + BaseThickness, 440f);

        /// <summary>Where food lies in the oven and the air fryer, and the floor of the steamer's pot.</summary>
        static Vector3 OvenShelf => Millimetres(780f, 50f, 440f);
        static Vector3 FryerShelf => Millimetres(1180f, 50f, 440f);
        static Vector3 SteamerFloor => Millimetres(1450f, HobTop + BaseThickness, 440f);

        static Vector3 MicrowaveShelf => Millimetres(1790f, 30f, 440f);
        static Vector3 BathFloor => Millimetres(2110f, HobTop + BaseThickness, 440f);

        static Vector3 TrayCentre => Millimetres(-290f, 0f, 0f);

        [MenuItem("Cooking Simulator/Rebuild Kitchen Scene")]
        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder(GeneratedFolder))
                AssetDatabase.CreateFolder("Assets/Cookin/Rendering", "Generated");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            AddCameraAndLight();
            AddTableAndBoard();
            AddTray();
            AddKnife();
            AddCookAndTools(AddStove());
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
        }

        static void AddCameraAndLight()
        {
            var camera = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
            camera.gameObject.AddComponent<AudioListener>();
            Set(camera.gameObject.AddComponent<KitchenCamera>(), ("focus", Millimetres(0f, 30f, 0f)), ("board", Millimetres(0f, 30f, 0f)), ("stove", Millimetres(0f, 40f, 440f)), ("oven", Millimetres(950f, 50f, 440f)), ("microwave", Millimetres(1930f, 50f, 440f)));
            camera.fieldOfView = 38f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 100f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.50f, 0.55f, 0.58f);

            var light = new GameObject("Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(42f, 10f, 0f);
            light.color = new Color(1f, 0.97f, 0.92f);
            light.intensity = 1.3f;
            light.shadows = LightShadows.Soft;

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.46f, 0.48f, 0.52f);
        }

        static void AddTableAndBoard()
        {
            AddBox("Table", new Vector3(550f, -50f, 0f), new Vector3(3500f, 100f, 1600f), Paint("Table", 0.50f, 0.55f, 0.58f));
            AddBox("Board", new Vector3(0f, BoardTop / 2f, 0f), new Vector3(360f, BoardTop, 240f), Paint("Board", 0.36f, 0.23f, 0.14f));
        }

        /// <summary>Peelings and scoops land here, so everything taken off can still be weighed.</summary>
        static void AddTray()
        {
            Transform tray = new GameObject("Tray").transform;
            tray.position = TrayCentre;
            Material paint = Paint("Tray", 0.70f, 0.73f, 0.76f);
            const float x = 85f, z = 120f, wall = 3f, height = 30f;
            AddBox("Floor", new Vector3(0f, wall / 2f, 0f), new Vector3(2f * x, wall, 2f * z), paint, tray);
            AddBox("Left", new Vector3(-x, height / 2f, 0f), new Vector3(wall, height, 2f * z), paint, tray);
            AddBox("Right", new Vector3(x, height / 2f, 0f), new Vector3(wall, height, 2f * z), paint, tray);
            AddBox("Back", new Vector3(0f, height / 2f, z), new Vector3(2f * x + wall, height, wall), paint, tray);
            AddBox("Front", new Vector3(0f, height / 2f, -z), new Vector3(2f * x + wall, height, wall), paint, tray);
        }

        static (Worktop, Cookery) AddStove()
        {
            var worktop = new GameObject("Worktop").AddComponent<Worktop>();
            var cookery = new GameObject("Stove").AddComponent<Cookery>();
            Set(cookery, ("worktop", worktop), ("potFloor", PotFloor), ("potRadius", PotRadius * 0.001f), ("potDepth", PotDepth * 0.001f), ("potFilling", PotFilling * 0.001f),
                ("panFloor", PanFloor), ("panRadius", PanRadius * 0.001f), ("panDepth", PanDepth * 0.001f), ("panFilling", PanFilling * 0.001f), ("ovenShelf", OvenShelf), ("fryerShelf", FryerShelf), ("steamerFloor", SteamerFloor), ("microwaveShelf", MicrowaveShelf), ("bathFloor", BathFloor));
            Transform stove = cookery.transform;
            AddBox("Hob", new Vector3(0f, HobTop / 2f, 440f), new Vector3(660f, HobTop, 330f), Paint("Hob", 0.06f, 0.06f, 0.07f), stove);
            Material pot = SeeThrough(Paint("Pot", 0.72f, 0.80f, 0.84f, 0.30f)), pan = Paint("Pan", 0.13f, 0.13f, 0.14f);
            AddVessel(false, "Pot", PotFloor, PotRadius, PotDepth, 0f, pot, stove, worktop, cookery);
            AddVessel(true, "Pan", PanFloor, PanRadius, PanDepth, 18f, pan, stove, worktop, cookery);
            AddOvens(stove, worktop, cookery);
            AddBox("Pan Handle", new Vector3(165f + PanRadius + 105f, 46f, 440f), new Vector3(190f, 12f, 24f), pan, stove);
            return (worktop, cookery);
        }

        /// <summary>Plain boxes with a glass front and top, so the food inside can be seen.</summary>
        static void AddOvens(Transform stove, Worktop worktop, Cookery cookery)
        {
            const float metres = 1000f;
            Material body = Paint("Oven Body", 0.20f, 0.21f, 0.23f), metal = Paint("Oven Tray", 0.42f, 0.44f, 0.46f), glass = SeeThrough(Paint("Oven Glass", 0.70f, 0.80f, 0.85f, 0.12f));
            AddHotBox("Oven", 0, OvenShelf, (float)Kitchen.OvenHalfWidth * metres, (float)Kitchen.OvenHalfDepth * metres, (float)Kitchen.OvenHeight * metres);
            AddHotBox("Air Fryer", 1, FryerShelf, (float)Kitchen.FryerHalfWidth * metres, (float)Kitchen.FryerHalfWidth * metres, (float)Kitchen.FryerHeight * metres);
            AddHotBox("Microwave", 3, MicrowaveShelf, (float)Kitchen.MicrowaveHalfWidth * metres, (float)Kitchen.MicrowaveHalfWidth * metres, (float)Kitchen.MicrowaveHeight * metres);

            const float radius = (float)Kitchen.SteamerRadius * metres, shelf = (float)Steamer.ShelfHeight * metres, depth = shelf + (float)Steamer.LidHeight * metres;
            AddBox("Steamer Hob", new Vector3(1450f, HobTop / 2f, 440f), new Vector3(250f, HobTop, 250f), Paint("Steamer Hob", 0.06f, 0.06f, 0.07f), stove);
            GameObject pot = AddMesh("Steamer", VesselMesh("Steamer", radius, depth, 0f), new[] { SeeThrough(Paint("Steamer", 0.72f, 0.80f, 0.84f, 0.25f)) });
            pot.transform.SetParent(stove, false);
            pot.transform.position = SteamerFloor;
            pot.AddComponent<MeshCollider>().sharedMesh = pot.GetComponent<MeshFilter>().sharedMesh;
            GameObject plate = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            plate.name = "Steamer Shelf";
            plate.transform.SetParent(stove, false);
            plate.transform.position = SteamerFloor + Millimetres(0f, shelf - 1.5f, 0f);
            plate.transform.localScale = new Vector3(2f * radius - 2f, 1.5f, 2f * radius - 2f) * SceneScale.UnitsPerMillimetre;
            plate.GetComponent<Renderer>().sharedMaterial = metal;
            Object.DestroyImmediate(plate.GetComponent<Collider>());
            MeshCollider solid = plate.AddComponent<MeshCollider>();
            solid.sharedMesh = plate.GetComponent<MeshFilter>().sharedMesh;
            solid.convex = true;
            Renderer ring = AddDisc("Steamer Ring", radius * 1.12f, Unlit("Steamer Ring", new Color(0.2f, 0.05f, 0.04f)), stove);
            ring.transform.position = Millimetres(1450f, HobTop + 0.6f, 440f);
            Renderer water = AddDisc("Steamer Water", radius - 0.5f, SeeThrough(Paint("Steamer Water", 0.55f, 0.75f, 0.88f, 0.30f)), stove);
            Renderer lid = AddDisc("Steamer Lid", radius + 4f, Paint("Steamer Lid", 0.50f, 0.52f, 0.55f), stove);
            lid.transform.position = SteamerFloor + Millimetres(0f, depth + 1f, 0f);
            AddView("Steamer", 2, ring, water, radius * 0.7f, SteamerFloor + Millimetres(0f, depth, 0f), lid);

            const float bathRadius = (float)Kitchen.BathRadius * metres, bathDepth = (float)Kitchen.BathDepth * metres;
            AddBox("Bath Hob", new Vector3(2110f, HobTop / 2f, 440f), new Vector3(270f, HobTop, 270f), Paint("Bath Hob", 0.06f, 0.06f, 0.07f), stove);
            GameObject bath = AddMesh("Bath", VesselMesh("Bath", bathRadius, bathDepth, 0f), new[] { SeeThrough(Paint("Bath", 0.66f, 0.76f, 0.86f, 0.25f)) });
            bath.transform.SetParent(stove, false);
            bath.transform.position = BathFloor;
            bath.AddComponent<MeshCollider>().sharedMesh = bath.GetComponent<MeshFilter>().sharedMesh;
            Renderer bathRing = AddDisc("Bath Ring", bathRadius * 1.12f, Unlit("Bath Ring", new Color(0.2f, 0.05f, 0.04f)), stove);
            bathRing.transform.position = Millimetres(2110f, HobTop + 0.6f, 440f);
            Renderer bathWater = AddDisc("Bath Water", bathRadius - 0.5f, SeeThrough(Paint("Bath Water", 0.50f, 0.72f, 0.90f, 0.30f)), stove);
            AddView("Bath", 4, bathRing, bathWater, bathRadius * 0.7f, BathFloor + Millimetres(0f, bathDepth, 0f));

            void AddHotBox(string name, int which, Vector3 floor, float x, float z, float height)
            {
                Transform box = new GameObject(name).transform;
                box.SetParent(stove, false);
                box.position = floor;
                const float wall = 12f, tray = 3f;
                float below = floor.y / SceneScale.UnitsPerMillimetre;
                AddBox(name + " Tray", new Vector3(0f, -tray / 2f, 0f), new Vector3(2f * x, tray, 2f * z), metal, box);
                AddBox(name + " Base", new Vector3(0f, -below + 15f, 0f), new Vector3(2f * (x + wall), 30f, 2f * (z + wall)), body, box);
                AddBox(name + " Left", new Vector3(-x - wall / 2f, (height - below) / 2f, 0f), new Vector3(wall, height + below, 2f * (z + wall)), body, box);
                AddBox(name + " Right", new Vector3(x + wall / 2f, (height - below) / 2f, 0f), new Vector3(wall, height + below, 2f * (z + wall)), body, box);
                AddBox(name + " Back", new Vector3(0f, (height - below) / 2f, z + wall / 2f), new Vector3(2f * x, height + below, wall), body, box);
                // The front keeps food in, but food may be put in through the top.
                AddBox(name + " Front", new Vector3(0f, (height - below) / 2f, -z - wall / 2f), new Vector3(2f * x, height + below, wall), glass, box);
                GameObject top = AddBox(name + " Top", new Vector3(0f, height + 2f, 0f), new Vector3(2f * (x + wall), 4f, 2f * (z + wall)), glass, box);
                Object.DestroyImmediate(top.GetComponent<Collider>());
                GameObject glow = AddBox(name + " Heat", new Vector3(0f, height - 14f, z - 5f), new Vector3(1.8f * x, 6f, 6f), Unlit(name + " Heat", new Color(0.2f, 0.05f, 0.04f)), box);
                Object.DestroyImmediate(glow.GetComponent<Collider>());
                AddView(name, which, glow.GetComponent<Renderer>(), null, 0.5f * z, floor + Millimetres(0f, height, 0f));
            }

            void AddView(string name, int which, Renderer glow, Renderer liquid, float spread, Vector3 top, Renderer lid = null)
            {
                ParticleSystem steam = AddParticles(name + " Steam", spread, 25f, 60f, 1.6f, 1.6f, new Color(1f, 1f, 1f, 0.07f), stove);
                steam.transform.position = top;
                Set(new GameObject(name + " View").AddComponent<OvenView>(), ("cookery", cookery), ("worktop", worktop), ("which", which), ("glow", glow), ("liquid", liquid), ("lid", lid), ("steam", steam),
                    ("cold", new Color(0.10f, 0.10f, 0.11f)), ("hot", which == 3 ? new Color(1f, 0.92f, 0.55f) : new Color(1f, 0.20f, 0.06f)));
            }
        }

        static void AddVessel(bool isPan, string name, Vector3 floor, float radius, float depth, float flare, Material paint, Transform stove, Worktop worktop, Cookery cookery)
        {
            GameObject body = AddMesh(name, VesselMesh(name, radius, depth, flare), new[] { paint });
            body.transform.SetParent(stove, false);
            body.transform.position = floor;
            body.AddComponent<MeshCollider>().sharedMesh = body.GetComponent<MeshFilter>().sharedMesh;

            Renderer ring = AddDisc(name + " Ring", radius * 0.93f, Unlit(name + " Ring", new Color(0.2f, 0.05f, 0.04f)), stove);
            ring.transform.position = new Vector3(floor.x, (HobTop + 0.6f) * SceneScale.UnitsPerMillimetre, floor.z);
            Renderer liquid = AddDisc(name + " Liquid", radius - 0.5f, SeeThrough(Paint(name + " Liquid", 0.6f, 0.75f, 0.85f, 0.35f)), stove);
            liquid.transform.position = floor;

            Set(new GameObject(name + " View").AddComponent<StoveView>(), ("cookery", cookery), ("worktop", worktop), ("isPan", isPan), ("liquid", liquid), ("ring", ring),
                ("bubbles", AddParticles(name + " Bubbles", radius * 0.9f, 3f, 7f, 0.35f, 0f, new Color(1f, 1f, 1f, 0.55f), stove)),
                ("steam", AddParticles(name + " Steam", radius * 0.6f, 25f, 60f, 1.6f, 1.6f, new Color(1f, 1f, 1f, 0.07f), stove)),
                ("water", new Color(0.55f, 0.75f, 0.88f, 0.30f)), ("oil", new Color(0.92f, 0.68f, 0.14f, isPan ? 0.35f : 0.42f)),
                ("cold", new Color(0.10f, 0.10f, 0.11f)), ("hot", new Color(1f, 0.20f, 0.06f)));
        }

        static ParticleSystem AddParticles(string name, float spread, float smallest, float largest, float lifetime, float rise, Color colour, Transform parent)
        {
            var particles = new GameObject(name).AddComponent<ParticleSystem>();
            particles.transform.SetParent(parent, false);
            particles.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            ParticleSystem.MainModule main = particles.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f * lifetime, lifetime);
            main.startSpeed = rise;
            main.startSize = new ParticleSystem.MinMaxCurve(smallest * SceneScale.UnitsPerMillimetre, largest * SceneScale.UnitsPerMillimetre);
            main.startColor = colour;
            main.maxParticles = 600;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            ParticleSystem.EmissionModule emission = particles.emission;
            emission.rateOverTime = 0f;
            ParticleSystem.ShapeModule shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = spread * SceneScale.UnitsPerMillimetre;
            // Without this, particles from a circle fly outwards instead of up.
            ParticleSystem.VelocityOverLifetimeModule drift = particles.velocityOverLifetime;
            main.startSpeed = 0f;
            drift.enabled = true;
            drift.space = ParticleSystemSimulationSpace.World;
            drift.x = drift.z = 0f;
            drift.y = rise;
            ParticleSystem.SizeOverLifetimeModule size = particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.4f, 1f, rise > 0f ? 2f : 1f));
            ParticleSystem.ColorOverLifetimeModule fade = particles.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = SoftDots();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return particles;
        }

        /// <summary>A round, soft-edged dot for bubbles and steam.</summary>
        static Material SoftDots()
        {
            const string path = GeneratedFolder + "/Dots.mat", picture = GeneratedFolder + "/Dot.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing && existing.mainTexture) return existing;
            const int size = 64;
            var dot = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float away = new Vector2(x - size / 2f + 0.5f, y - size / 2f + 0.5f).magnitude / (size / 2f);
                    dot.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.SmoothStep(1f, 0f, away)));
                }
            dot.Apply();
            AssetDatabase.CreateAsset(dot, picture);
            var material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            material.SetFloat("_Surface", 1f);
            SeeThrough(material);
            material.SetTexture("_BaseMap", dot);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static Material Unlit(string name, Color colour)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = colour };
            AssetDatabase.CreateAsset(material, $"{GeneratedFolder}/{name}.mat");
            return material;
        }

        static Renderer AddDisc(string name, float radius, Material material, Transform parent)
        {
            const int sides = 64;
            var vertices = new Vector3[sides + 1];
            var normals = new Vector3[sides + 1];
            var triangles = new int[3 * sides];
            normals[sides] = Vector3.up;
            for (int i = 0; i < sides; i++)
            {
                float angle = 2f * Mathf.PI * i / sides;
                vertices[i] = Millimetres(radius * Mathf.Cos(angle), 0f, radius * Mathf.Sin(angle));
                normals[i] = Vector3.up;
                triangles[3 * i] = sides;
                triangles[3 * i + 1] = (i + 1) % sides;
                triangles[3 * i + 2] = i;
            }
            GameObject disc = AddMesh(name, new Mesh { name = name, vertices = vertices, normals = normals, triangles = triangles }, new[] { material });
            disc.transform.SetParent(parent, false);
            var renderer = disc.GetComponent<Renderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return renderer;
        }

        /// <summary>An open round vessel, turned on a lathe from its outline. Its inside floor is at y = 0.</summary>
        static Mesh VesselMesh(string name, float radius, float depth, float flare)
        {
            const int sides = 64;
            const float wall = 3f;
            var outline = new[]
            {
                new Vector2(0f, 0f), new Vector2(radius, 0f), new Vector2(radius + flare, depth),
                new Vector2(radius + flare + wall, depth), new Vector2(radius + wall, -BaseThickness), new Vector2(0f, -BaseThickness)
            };
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (int part = 0; part + 1 < outline.Length; part++)
            {
                int first = vertices.Count;
                for (int i = 0; i <= sides; i++)
                {
                    float angle = 2f * Mathf.PI * i / sides;
                    for (int end = 0; end < 2; end++)
                        vertices.Add(Millimetres(outline[part + end].x * Mathf.Cos(angle), outline[part + end].y, outline[part + end].x * Mathf.Sin(angle)));
                }
                for (int i = 0; i < sides; i++)
                {
                    int a = first + 2 * i;
                    triangles.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 });
                }
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            return mesh;
        }

        static void AddCookAndTools((Worktop worktop, Cookery cookery) kitchen)
        {
            (Worktop worktop, Cookery cookery) = kitchen;
            Set(worktop,
                ("cookery", cookery),
                ("skin", FoodPaint("Potato Skin", 0.62f, 0.47f, 0.31f)),
                ("flesh", FoodPaint("Potato Flesh", 0.95f, 0.90f, 0.70f)),
                ("startPosition", Millimetres(0f, 120f, 0f)),
                ("trayCentre", TrayCentre),
                ("trayReach", new Vector2(110f, 180f) * SceneScale.UnitsPerMillimetre),
                ("scaleCentre", Millimetres(290f, 32f, 30f)), ("scaleReach", new Vector2(75f, 70f) * SceneScale.UnitsPerMillimetre),
                ("boardReach", new Vector2(165f, 105f) * SceneScale.UnitsPerMillimetre));
            AddScale(worktop);

            GameObject preview = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            preview.name = "Scoop Preview";
            Object.DestroyImmediate(preview.GetComponent<Collider>());
            var renderer = preview.GetComponent<Renderer>();
            renderer.sharedMaterial = SeeThrough(Paint("Scoop Preview", 0.85f, 0.25f, 0.15f, 0.4f));
            renderer.shadowCastingMode = ShadowCastingMode.Off;

            var screen = new GameObject("Screen").AddComponent<PanelRenderer>();
            Set(screen, ("m_PanelSettings", Screen()), ("sourceAsset", AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/Cookin/Interaction/KitchenHud.uxml")));
            var hud = screen.gameObject.AddComponent<KitchenHud>();
            var cook = new GameObject("Cook").AddComponent<Cook>();
            var view = Object.FindAnyObjectByType<KitchenCamera>();

            var viewer = new GameObject("Food Viewer").AddComponent<FoodViewer>();
            var slice = new Material(Shader.Find("Cookin/Food Slice"));
            AssetDatabase.CreateAsset(slice, GeneratedFolder + "/Food Slice.mat");
            Set(viewer, ("worktop", worktop), ("cookery", cookery), ("eye", view.GetComponent<Camera>()), ("slice", slice), ("skin", AssetDatabase.LoadAssetAtPath<Material>(GeneratedFolder + "/Potato Skin.mat")), ("inside", AssetDatabase.LoadAssetAtPath<Material>(GeneratedFolder + "/Potato Flesh.mat")), ("flesh", new Color(0.95f, 0.90f, 0.70f)));

            var notebook = new GameObject("Notebook").AddComponent<Notebook>();
            Set(notebook, ("worktop", worktop), ("cookery", cookery), ("markerModel", ThermometerModel(notebook.transform)));
            SetColours(notebook, "slotColours", "#257de0", "#f47230", "#00b894", "#f2a600", "#ee7fac", "#008a17");

            var challenges = new GameObject("Challenges").AddComponent<Challenges>();
            Set(challenges, ("worktop", worktop), ("cookery", cookery));
            var sound = view.gameObject.AddComponent<KitchenSound>();
            Set(sound, ("worktop", worktop), ("cookery", cookery), ("pot", GameObject.Find("Pot View").GetComponent<StoveView>()), ("pan", GameObject.Find("Pan View").GetComponent<StoveView>()));
            Set(new GameObject("Autosave").AddComponent<Autosave>(), ("worktop", worktop), ("hud", hud));

            Set(hud, ("worktop", worktop), ("cook", cook), ("cookery", cookery), ("viewer", viewer), ("notebook", notebook), ("challenges", challenges), ("sound", sound), ("view", view));
            Set(cook, ("worktop", worktop), ("view", view), ("hud", hud), ("scoopPreview", preview.transform), ("cookery", cookery), ("notebook", notebook), ("viewer", viewer));
        }

        /// <summary>A thin needle standing in the food, with its measuring tip at the origin.</summary>
        static GameObject ThermometerModel(Transform parent)
        {
            var model = new GameObject("Thermometer");
            model.transform.SetParent(parent, false);
            Material paint = Unlit("Thermometer", Color.white);
            foreach ((string name, float height, float width, float middle) in new[] { ("Needle", 60f, 1.2f, 30f), ("Head", 7f, 7f, 62f) })
            {
                GameObject part = GameObject.CreatePrimitive(name == "Head" ? PrimitiveType.Sphere : PrimitiveType.Cylinder);
                part.name = name;
                Object.DestroyImmediate(part.GetComponent<Collider>());
                part.transform.SetParent(model.transform, false);
                part.transform.localPosition = Millimetres(0f, middle, 0f);
                part.transform.localScale = new Vector3(width, name == "Head" ? height : 0.5f * height, width) * SceneScale.UnitsPerMillimetre;
                part.GetComponent<Renderer>().sharedMaterial = paint;
                part.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            model.SetActive(false);
            return model;
        }

        static void SetColours(Component component, string field, params string[] colours)
        {
            var target = new SerializedObject(component);
            SerializedProperty list = target.FindProperty(field);
            list.arraySize = colours.Length;
            for (int i = 0; i < colours.Length; i++)
            {
                ColorUtility.TryParseHtmlString(colours[i], out Color colour);
                list.GetArrayElementAtIndex(i).colorValue = colour;
            }
            target.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// Bakes every letter the interface uses into a texture. Letting Unity draw letters while the game runs
        /// sometimes left the text blank or scrambled.
        /// </summary>
        static void BakeFont()
        {
            const string path = GeneratedFolder + "/Interface Font.asset";
            var letters = new System.Text.StringBuilder("°²³×–…·é");
            for (char letter = ' '; letter <= '~'; letter++) letters.Append(letter);

            var source = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            FontAsset font = FontAsset.CreateFontAsset(source, 64, 6, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, false);
            if (!font.TryAddCharacters(letters.ToString(), out string missing))
                Debug.LogError($"The interface font has no letters for: {missing}");
            font.atlasPopulationMode = AtlasPopulationMode.Static;
            font.name = "Interface Font";
            AssetDatabase.CreateAsset(font, path);
            font.material.name = "Interface Font Material";
            font.atlasTexture.name = "Interface Font Atlas";
            AssetDatabase.AddObjectToAsset(font.material, font);
            AssetDatabase.AddObjectToAsset(font.atlasTexture, font);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(path);
            // The style sheet names the font, and only finds it if it is read after the font exists.
            AssetDatabase.ImportAsset("Assets/Cookin/Interaction/KitchenHud.uss", ImportAssetOptions.ForceUpdate);
        }

        static PanelSettings Screen()
        {
            BakeFont();
            const string theme = GeneratedFolder + "/Theme.tss";
            File.WriteAllText(theme, "@import url(\"unity-theme://default\");\n");
            AssetDatabase.ImportAsset(theme);
            var settings = ScriptableObject.CreateInstance<PanelSettings>();
            settings.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(theme);
            settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            settings.referenceResolution = new Vector2Int(1920, 1080);
            // In a narrow window everything gets smaller, so the bars never overlap.
            settings.screenMatchMode = PanelScreenMatchMode.Expand;
            AssetDatabase.CreateAsset(settings, GeneratedFolder + "/Screen.asset");
            return settings;
        }

        static Material SeeThrough(Material material)
        {
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
            return material;
        }

        /// <summary>Fills in the fields a component shows in Unity's inspector.</summary>
        static void Set(Component component, params (string field, object value)[] fields)
        {
            var target = new SerializedObject(component);
            foreach ((string field, object value) in fields)
            {
                SerializedProperty property = target.FindProperty(field);
                if (value is Vector3 point) property.vector3Value = point;
                else if (value is Vector2 pair) property.vector2Value = pair;
                else if (value is Color colour) property.colorValue = colour;
                else if (value is float number) property.floatValue = number;
                else if (value is bool yes) property.boolValue = yes;
                else if (value is int whole) property.intValue = whole;
                else property.objectReferenceValue = (Object)value;
            }
            target.ApplyModifiedPropertiesWithoutUndo();
        }

        static void AddKnife()
        {
            var knife = new GameObject("Chef's Knife").transform;
            GameObject blade = AddMesh("Blade", BladeMesh(), new[] { Paint("Steel", 0.80f, 0.82f, 0.85f) });
            blade.transform.SetParent(knife, false);
            AddBox("Handle", new Vector3(-60f, -12f, 0f), new Vector3(120f, 25f, 18f), Paint("Handle", 0.10f, 0.10f, 0.11f), knife);

            // Lying on its side behind the board.
            blade.AddComponent<BoxCollider>();
            knife.SetPositionAndRotation(Millimetres(-40f, 9f, 160f), Quaternion.Euler(90f, 0f, 0f));
        }

        /// <summary>A 200 mm blade with its spine at y = 0, tapering to a sharp edge below.</summary>
        static Mesh BladeMesh()
        {
            const int stations = 32;
            const float length = 200f, height = 45f, halfSpine = 1.25f;
            var vertices = new List<Vector3>();

            for (int i = 0; i < stations; i++)
            {
                Station(i, out Vector3 left0, out Vector3 right0, out Vector3 edge0);
                Station(i + 1, out Vector3 left1, out Vector3 right1, out Vector3 edge1);
                AddQuad(left0, left1, edge1, edge0, Vector3.back);
                AddQuad(right0, right1, edge1, edge0, Vector3.forward);
                AddQuad(left0, left1, right1, right0, Vector3.up);
            }
            Station(0, out Vector3 left, out Vector3 right, out Vector3 edge);
            AddTriangle(left, right, edge, Vector3.left);

            var triangles = new int[vertices.Count];
            for (int i = 0; i < triangles.Length; i++) triangles[i] = i;
            var mesh = new Mesh { name = "Blade" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            return mesh;

            void Station(int index, out Vector3 leftSpine, out Vector3 rightSpine, out Vector3 cuttingEdge)
            {
                float t = Mathf.Sin(0.5f * Mathf.PI * index / stations);
                float spine = -8f * t * t * t;
                float depth = height * Mathf.Pow(1f - Mathf.Pow(t, 2.6f), 0.8f);
                float half = halfSpine * (1f - 0.7f * t);
                leftSpine = Millimetres(length * t, spine, -half);
                rightSpine = Millimetres(length * t, spine, half);
                cuttingEdge = Millimetres(length * t, spine - depth, 0f);
            }

            void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
            {
                AddTriangle(a, b, c, outward);
                AddTriangle(a, c, d, outward);
            }

            void AddTriangle(Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
            {
                bool facesOut = Vector3.Dot(Vector3.Cross(b - a, c - a), outward) >= 0f;
                vertices.Add(a);
                vertices.Add(facesOut ? b : c);
                vertices.Add(facesOut ? c : b);
            }
        }

        static void AddScale(Worktop worktop)
        {
            var scale = new GameObject("Digital Scale").transform;
            scale.position = Millimetres(290f, 0f, 0f);
            Material body = Paint("Scale Body", 0.88f, 0.89f, 0.90f);
            AddBox("Body", new Vector3(0f, 12f, 0f), new Vector3(170f, 24f, 220f), body, scale);
            GameObject plate = AddBox("Plate", new Vector3(0f, 29f, 30f), new Vector3(150f, 6f, 140f), Paint("Scale Plate", 0.62f, 0.65f, 0.68f), scale);
            AddBox("Display", new Vector3(0f, 24.5f, -78f), new Vector3(100f, 1f, 34f), Paint("Scale Display", 0.07f, 0.10f, 0.09f), scale);

            GameObject screen = GameObject.CreatePrimitive(PrimitiveType.Quad);
            screen.name = "Readout";
            Object.DestroyImmediate(screen.GetComponent<Collider>());
            screen.transform.SetParent(scale, false);
            screen.transform.localPosition = Millimetres(0f, 25.2f, -78f);
            screen.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            screen.transform.localScale = new Vector3(92.5f, 27.5f, 1f) * SceneScale.UnitsPerMillimetre;
            var glow = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            AssetDatabase.CreateAsset(glow, $"{GeneratedFolder}/Scale Readout.mat");
            screen.GetComponent<Renderer>().sharedMaterial = glow;
            Set(scale.gameObject.AddComponent<KitchenScale>(), ("worktop", worktop), ("plate", plate.GetComponent<Renderer>()),
                ("display", screen.GetComponent<Renderer>()), ("lit", new Color(0.55f, 1f, 0.70f)), ("dark", new Color(0.07f, 0.10f, 0.09f)));
        }

        static GameObject AddBox(string name, Vector3 centre, Vector3 size, Material material, Transform parent = null)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = centre * SceneScale.UnitsPerMillimetre;
            box.transform.localScale = size * SceneScale.UnitsPerMillimetre;
            box.GetComponent<Renderer>().sharedMaterial = material;
            return box;
        }

        static GameObject AddMesh(string name, Mesh mesh, Material[] materials)
        {
            AssetDatabase.CreateAsset(mesh, $"{GeneratedFolder}/{name}.asset");
            var piece = new GameObject(name);
            piece.AddComponent<MeshFilter>().sharedMesh = mesh;
            piece.AddComponent<MeshRenderer>().sharedMaterials = materials;
            return piece;
        }

        static Material Paint(string name, float red, float green, float blue, float alpha = 1f)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Simple Lit")) { color = new Color(red, green, blue, alpha) };
            AssetDatabase.CreateAsset(material, $"{GeneratedFolder}/{name}.mat");
            return material;
        }

        /// <summary>Food is coloured by its simulated state, starting from this raw colour.</summary>
        static Material FoodPaint(string name, float red, float green, float blue)
        {
            var material = new Material(Shader.Find("Cookin/Food"));
            material.SetColor("_BaseColor", new Color(red, green, blue));
            AssetDatabase.CreateAsset(material, $"{GeneratedFolder}/{name}.mat");
            return material;
        }

        static Vector3 Millimetres(float x, float y, float z)
        {
            return new Vector3(x, y, z) * SceneScale.UnitsPerMillimetre;
        }
    }
}
