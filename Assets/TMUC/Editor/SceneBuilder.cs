using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace TMUC
{
    /// <summary>
    /// Builds Assets/TMUC/Scenes/PoolHall_L1.unity from the Blender FBX, driven by each object's tmuc_role:
    /// URP materials (PBR maps, decals, glass, water), colliders, grabbable items, task logic, lights,
    /// spatial audio, skybox, reflection probe, dust and the XR rig. Safe to re-run: the scene is rebuilt.
    /// Menu: TMUC > Build Level 1 Scene. Batch: -executeMethod TMUC.SceneBuilder.Build
    /// </summary>
    public static class SceneBuilder
    {
        const string Root = "Assets/TMUC";
        const string Fbx = Root + "/Models/PoolHall_01_Normal.fbx";
        const string ScenePath = Root + "/Scenes/PoolHall_L1.unity";
        const string MatDir = Root + "/Materials/Level1";
        const string TexDir = Root + "/Textures/Level1";
        const string PbrDir = Root + "/Textures/PBR";

        [Serializable] class MatDef
        {
            public string name, tex, pbr;
            public float[] color, emit, tint;
            public float rough, metal, strength, transmission, alpha, film;
            public bool emit_tex, vcol;
        }
        [Serializable] class MatTable { public MatDef[] materials; }

        // Smoothness / metal for the ambientCG materials (their roughness maps are not wired in URP/Lit).
        static readonly Dictionary<string, (float smooth, float metal)> PbrFinish = new Dictionary<string, (float, float)>
        {
            { "MAT_PoolMosaic", (0.75f, 0f) }, { "MAT_WallTile_White", (0.8f, 0f) }, { "MAT_WallTile_Blue", (0.8f, 0f) },
            { "MAT_DeckTile", (0.6f, 0f) }, { "MAT_CopingTile", (0.6f, 0f) }, { "MAT_Plaster", (0.1f, 0f) },
            { "MAT_BrushedMetal", (0.7f, 1f) },
        };

        static Shader Lit => Shader.Find("Universal Render Pipeline/Lit");
        static Shader Unlit => Shader.Find("Universal Render Pipeline/Unlit");

        [MenuItem("TMUC/Build Level 1 Scene")]
        public static void Build()
        {
            try { BuildInner(); }
            catch (Exception e) { Debug.LogException(e); if (Application.isBatchMode) EditorApplication.Exit(1); throw; }
        }

        /// <summary>Batch entry point: scene, OpenXR settings, then check screenshots.</summary>
        public static void BuildAll()
        {
            Build();
            if (!EditorApplication.ExecuteMenuItem("TMUC/Configure OpenXR for Quest"))
                Debug.LogWarning("[TMUC] XR setup menu item missing (TMUC.Editor.XR did not compile?)");
            Screenshots();
        }

        static void BuildInner()
        {
            Log("start");
            Directory.CreateDirectory(MatDir);
            Directory.CreateDirectory(Root + "/Scenes");
            SetupTextures();
            var mats = BuildMaterials();
            RemapModel(mats);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Fbx));
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            model.name = "PoolHall_01_Normal";

            var roles = model.GetComponentsInChildren<TMUCRole>(true);
            Log($"{roles.Length} objects with tmuc_role");
            if (roles.Length == 0) throw new Exception("No TMUCRole components: the FBX was imported without RolePostprocessor");
            var byName = roles.ToDictionary(r => r.name, r => r);

            // The Blender FBX comes in with Blender's Z still on Unity's Z (room lying on its side).
            // The water is a flat plane, so its thin axis tells us which way is up; stand the room up
            // so that Unity = (-x, z, -y) of Blender, matching manifest.json.
            var waterRend = byName["Water_Surface"].GetComponent<Renderer>();
            Log($"imported root rotation {model.transform.eulerAngles}, water bounds {waterRend.bounds}");
            if (waterRend.bounds.extents.z < waterRend.bounds.extents.y)
                model.transform.rotation = Quaternion.Euler(-90, 0, 0) * model.transform.rotation;

            Bounds water = waterRend.bounds;
            if (water.extents.y > 0.01f || water.center.y > 0) throw new Exception("Room orientation still wrong: water " + water);
            Log($"water bounds {water}");
            var tasks = new GameObject("ShiftTasks").AddComponent<ShiftTasks>();
            var lights = new SortedDictionary<string, IndicatorPulse>();

            foreach (var r in roles) SetupObject(r, byName, mats, water, tasks, lights);
            tasks.lights = lights.Values.ToList();

            SetupClock(byName);
            SetupLighting(byName, mats);
            SetupAudio(byName, tasks);
            SetupAtmosphere(water);
            var ripples = new GameObject("WaterRipples").AddComponent<WaterRipples>();
            ripples.water = water;
            SetupPlayer(byName, ripples);

            EditorSceneManager.SaveScene(scene, ScenePath);
            var probe = Object.FindFirstObjectByType<ReflectionProbe>();
            if (probe && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
                Lightmapping.BakeReflectionProbe(probe, Root + "/Scenes/PoolHall_L1_Reflection.exr");
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings();
            Log("saved " + ScenePath);
        }

        // ---------------------------------------------------------------- textures and materials

        static void SetupTextures()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Root + "/Textures" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(p) is TextureImporter ti)) continue;
                string f = Path.GetFileNameWithoutExtension(p);
                bool changed = false;
                void Set<T>(Func<T> get, Action<T> set, T v) { if (!EqualityComparer<T>.Default.Equals(get(), v)) { set(v); changed = true; } }

                if (f.EndsWith("_NormalGL") || f == "T_WaterNormal")
                    Set(() => ti.textureType, v => ti.textureType = v, TextureImporterType.NormalMap);
                if (f.EndsWith("_Roughness") || f.EndsWith("_Metalness") || f.EndsWith("_Displacement") || f.EndsWith("_AmbientOcclusion"))
                    Set(() => ti.sRGBTexture, v => ti.sRGBTexture = v, false);
                if (f.StartsWith("T_Sky_"))
                {
                    Set(() => ti.maxTextureSize, v => ti.maxTextureSize = v, 4096);
                    Set(() => ti.mipmapEnabled, v => ti.mipmapEnabled = v, false);
                    Set(() => ti.wrapModeV, v => ti.wrapModeV = v, TextureWrapMode.Clamp);
                }
                if (f.StartsWith("T_WindowSilhouettes") || f == "T_DustMote")
                    Set(() => ti.alphaIsTransparency, v => ti.alphaIsTransparency = v, true);
                if (f == "T_DustMote")
                    Set(() => ti.wrapMode, v => ti.wrapMode = v, TextureWrapMode.Clamp);
                if (changed) ti.SaveAndReimport();
            }
        }

        static Texture2D Tex(string file) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/{file}");
        static Texture2D Pbr(string id, string map) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{PbrDir}/{id}/{id}_1K-JPG_{map}.jpg");
        // Blender colours are linear; Material.SetColor expects sRGB values in a linear-space project.
        static Color Col(float[] c, float a = 1) => c == null ? Color.white : new Color(c[0], c[1], c[2], a).gamma;

        static Dictionary<string, Material> BuildMaterials()
        {
            var table = JsonUtility.FromJson<MatTable>(File.ReadAllText(Root + "/Editor/TMUC_Materials.json"));
            var defs = table.materials.ToDictionary(d => d.name, d => d);
            // Embedded materials on the first run; after RemapModel they are listed in the importer's remap table instead.
            var fbxNames = AssetDatabase.LoadAllAssetsAtPath(Fbx).OfType<Material>().Select(m => m.name)
                .Concat(AssetImporter.GetAtPath(Fbx).GetExternalObjectMap().Keys.Where(k => k.type == typeof(Material)).Select(k => k.name))
                .Distinct().ToList();
            var wanted = new HashSet<string>(fbxNames) { "MAT_Indicator_On" };   // not referenced by any mesh, so not in the FBX
            var result = new Dictionary<string, Material>();
            foreach (string name in wanted)
            {
                defs.TryGetValue(name, out MatDef d);
                if (d == null) Debug.LogWarning($"[TMUC] {name} is in the FBX but not in TMUC_Materials.json");
                result[name] = MakeMaterial(name, d);
            }
            AssetDatabase.SaveAssets();
            Log($"{result.Count} materials in {MatDir}");
            return result;
        }

        static Material MakeMaterial(string name, MatDef d)
        {
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Lit); AssetDatabase.CreateAsset(m, path); }

            if (name.StartsWith("MAT_Water_"))                  // not MAT_WaterBoard, which is a printed sign
            {
                m.shader = Shader.Find("TMUC/Water");
                m.CopyPropertiesFromMaterial(new Material(m.shader));   // drop values left over from URP/Lit
                m.SetTexture("_NormalMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Textures/T_WaterNormal.png"));
                m.renderQueue = 3000;
                EditorUtility.SetDirty(m);
                return m;
            }
            if (name.StartsWith("MAT_WindowSilhouettes"))
            {
                m.shader = Unlit;
                m.SetTexture("_BaseMap", Tex("T_WindowSilhouettes_L1.png"));
                m.SetColor("_BaseColor", Color.white);
                AlphaClip(m);
                EditorUtility.SetDirty(m);
                return m;
            }

            m.shader = Lit;
            ResetLit(m);
            if (d == null) { EditorUtility.SetDirty(m); return m; }

            m.SetColor("_BaseColor", Col(d.color, d.transmission > 0 ? 1 - d.transmission * 0.85f : d.alpha < 0.98f ? d.alpha : 1));
            m.SetFloat("_Smoothness", 1 - d.rough);
            m.SetFloat("_Metallic", d.metal);

            if (!string.IsNullOrEmpty(d.pbr))
            {
                m.SetTexture("_BaseMap", Pbr(d.pbr, "Color"));
                m.SetColor("_BaseColor", Col(d.tint ?? new float[] { 1, 1, 1 }));
                var nrm = Pbr(d.pbr, "NormalGL");
                if (nrm) { m.SetTexture("_BumpMap", nrm); m.SetFloat("_BumpScale", 1); m.EnableKeyword("_NORMALMAP"); }
                if (PbrFinish.TryGetValue(name, out var fin)) { m.SetFloat("_Smoothness", fin.smooth); m.SetFloat("_Metallic", fin.metal); }
            }
            else if (!string.IsNullOrEmpty(d.tex))
            {
                var t = Tex(d.tex);
                if (t == null) Debug.LogWarning($"[TMUC] {name}: texture {d.tex} not found in {TexDir}");
                m.SetTexture("_BaseMap", t);
                m.SetColor("_BaseColor", Color.white);
            }

            bool emissive = d.emit != null || d.emit_tex;
            if (emissive && d.strength > 0)
            {
                Color e = d.emit_tex ? Color.white : Col(d.emit);
                m.SetColor("_EmissionColor", e * Mathf.Max(0.5f, d.strength));
                if (d.emit_tex) m.SetTexture("_EmissionMap", m.GetTexture("_BaseMap"));
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            }

            if (d.transmission > 0 || (d.alpha < 0.98f && string.IsNullOrEmpty(d.tex)))
                Transparent(m, shadows: false);                           // glass, frosted glass, debug triggers
            else if (d.alpha < 1 && !string.IsNullOrEmpty(d.tex))
            {
                Transparent(m, shadows: false);                           // decals: grime, wear, puddles, floor marks
                m.renderQueue = 2550;                                     // before other transparents, after opaque
            }
            if (name == "MAT_FloatBall_Silver") { m.SetFloat("_Smoothness", 0.94f); m.SetFloat("_Metallic", 1); }
            EditorUtility.SetDirty(m);
            return m;
        }

        static void ResetLit(Material m)
        {
            m.SetFloat("_Surface", 0); m.SetFloat("_AlphaClip", 0); m.SetFloat("_ZWrite", 1);
            m.SetFloat("_SrcBlend", (float)BlendMode.One); m.SetFloat("_DstBlend", (float)BlendMode.Zero);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One); m.SetFloat("_DstBlendAlpha", (float)BlendMode.Zero);
            m.SetOverrideTag("RenderType", "Opaque");
            foreach (var k in new[] { "_SURFACE_TYPE_TRANSPARENT", "_ALPHATEST_ON", "_NORMALMAP", "_EMISSION" }) m.DisableKeyword(k);
            m.SetTexture("_BaseMap", null); m.SetTexture("_BumpMap", null); m.SetTexture("_EmissionMap", null);
            m.SetColor("_EmissionColor", Color.black);
            m.SetShaderPassEnabled("ShadowCaster", true);
            m.SetShaderPassEnabled("DepthOnly", true);
            m.renderQueue = -1;
        }

        static void Transparent(Material m, bool shadows)
        {
            m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetFloat("_ZWrite", 0);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One); m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetShaderPassEnabled("ShadowCaster", shadows);
            m.SetShaderPassEnabled("DepthOnly", false);
            m.renderQueue = 3000;
        }

        static void AlphaClip(Material m)
        {
            m.SetFloat("_AlphaClip", 1); m.SetFloat("_Cutoff", 0.5f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.renderQueue = 2450;
        }

        static void RemapModel(Dictionary<string, Material> mats)
        {
            var mi = (ModelImporter)AssetImporter.GetAtPath(Fbx);
            foreach (var kv in mats)
                mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
            mi.SaveAndReimport();
        }

        // ---------------------------------------------------------------- per-object setup from tmuc_role

        static readonly string[] Solid = { "static", "static_transparent", "decor", "kickboard_cabinet", "lost_and_found_box", "banner", "poster_swappable" };

        static void SetupObject(TMUCRole r, Dictionary<string, TMUCRole> byName, Dictionary<string, Material> mats,
                                Bounds water, ShiftTasks tasks, SortedDictionary<string, IndicatorPulse> lights)
        {
            var go = r.gameObject;
            string role = r.role ?? "";
            var rend = go.GetComponent<Renderer>();
            bool moving = role.StartsWith("grab_") || role.StartsWith("door") || role == "clock_hand" ||
                          role == "decor_float" || role.StartsWith("indicator_light");
            if (!moving && rend) GameObjectUtility.SetStaticEditorFlags(go, (StaticEditorFlags)~0);
            if (rend && (role == "decal" || role == "exterior_cards" || role == "water"))
                rend.shadowCastingMode = ShadowCastingMode.Off;

            if (Solid.Contains(role) && go.GetComponent<MeshFilter>()) go.AddComponent<MeshCollider>();

            if (role.StartsWith("trigger_"))
            {
                var box = go.AddComponent<BoxCollider>();
                box.isTrigger = true;
                if (role == "trigger_return_zone") tasks.returnZone = rend.bounds;
                if (role == "trigger_lost_and_found") tasks.lostAndFound = rend.bounds;
                rend.enabled = false;
            }
            else if (role == "teleport_area")
            {
                go.AddComponent<MeshCollider>();
                rend.enabled = false;
                AddXri(go, "UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation.TeleportationArea");
            }
            else if (role.StartsWith("grab_"))
            {
                var rb = go.AddComponent<Rigidbody>();
                rb.mass = role == "grab_lost_item" ? 0.1f : 0.3f;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
                    mf.gameObject.AddComponent<MeshCollider>().convex = true;
                if (role != "grab_lost_item") go.AddComponent<WaterBuoyancy>().water = water;
                AddXri(go, "UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable");
                byName.TryGetValue("Home_" + go.name, out var home);
                tasks.items.Add(new ShiftTasks.Item { body = rb, role = role, home = home ? home.transform : null });
            }
            else if (role == "xr_socket_kickboard") tasks.sockets.Add(go.transform);
            else if (role == "decor_float") go.AddComponent<FloatBob>();
            else if (role.StartsWith("door_hinge"))
            {
                go.AddComponent<MeshCollider>();
                tasks.door = go.AddComponent<DoorSwing>();
            }
            else if (role.StartsWith("indicator_light"))
            {
                var ip = go.AddComponent<IndicatorPulse>();
                ip.offMaterial = rend.sharedMaterial;
                ip.onMaterial = mats["MAT_Indicator_On"];
                var l = new GameObject("Glow").AddComponent<Light>();
                l.transform.SetParent(go.transform, false);
                l.transform.position = rend.bounds.center + Vector3.forward * 0.12f;    // in front of the wall, into the room
                l.type = LightType.Point; l.color = new Color(0.45f, 1f, 0.6f); l.range = 1.5f; l.shadows = LightShadows.None;
                l.enabled = false;                                          // IndicatorPulse turns it on
                ip.glow = l;
                lights[go.name] = ip;
            }
        }

        static Component AddXri(GameObject go, string typeName)
        {
            var t = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(typeName)).FirstOrDefault(x => x != null);
            if (t == null) { Debug.LogWarning($"[TMUC] XRI type {typeName} not found; skipped on {go.name}"); return null; }
            return go.AddComponent(t);
        }

        static void SetupClock(Dictionary<string, TMUCRole> byName)
        {
            if (!byName.TryGetValue("Clock_Body", out var body)) return;
            var c = body.gameObject.AddComponent<ClockHands>();
            c.hourHand = byName["Clock_HourHand"].transform;
            c.minuteHand = byName["Clock_MinuteHand"].transform;
            c.faceNormal = Vector3.forward;                 // clock hangs on the far wall (Blender +Y) facing into the room
        }

        // ---------------------------------------------------------------- lights, audio, atmosphere

        static void SetupLighting(Dictionary<string, TMUCRole> byName, Dictionary<string, Material> mats)
        {
            var root = new GameObject("Lighting").transform;

            // Blue hour: no sun, a weak cold sky light slanting in from the window side (Blender +X = Unity -X).
            var dusk = new GameObject("Directional_Dusk").AddComponent<Light>();
            dusk.transform.SetParent(root);
            dusk.type = LightType.Directional;
            dusk.transform.rotation = Quaternion.Euler(28, 95, 0);
            dusk.shadows = LightShadows.Soft;
            dusk.lightmapBakeType = LightmapBakeType.Mixed;

            // Ceiling panels: Blender x = +-3.5, y = 5 / 12 / 19, just under the 6 m ceiling.
            foreach (float bx in new[] { -3.5f, 3.5f })
                foreach (float by in new[] { 5f, 12f, 19f })
                {
                    var l = new GameObject($"Point_CeilingPanel_{bx:+0.0;-0.0}_{by:0}").AddComponent<Light>();
                    l.transform.SetParent(root);
                    l.transform.position = new Vector3(-bx, 4.9f, -by);   // low enough to avoid hot spots on the ceiling
                    l.type = LightType.Point;
                    l.shadows = by == 12f ? LightShadows.Soft : LightShadows.None;   // two shadow casters keep Quest cheap
                    l.lightmapBakeType = LightmapBakeType.Mixed;
                }

            var sky = new Material(Shader.Find("Skybox/Panoramic"));
            sky.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Textures/Sky/T_Sky_L1_Dusk.png"));
            sky.SetFloat("_Mapping", 1);        // latitude-longitude
            sky.SetFloat("_ImageType", 0);      // 360
            sky.SetFloat("_Exposure", 1);
            AssetDatabase.CreateAsset(sky, MatDir + "/SKY_L1_Dusk.mat");
            RenderSettings.skybox = sky;                    // seen through the windows; ambient comes from PoolHallLook
            RenderSettings.sun = dusk;
            // Colours, intensities, ambient fill and haze live in one place so runtime and bake agree.
            PoolHallLook.ApplyLighting();
            new GameObject("PoolHallLook").AddComponent<PoolHallLook>().transform.SetParent(root);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;

            var probe = new GameObject("ReflectionProbe_Hall").AddComponent<ReflectionProbe>();
            probe.transform.SetParent(root);
            probe.transform.position = new Vector3(0, 1.6f, -12f);
            probe.size = new Vector3(14.2f, 6.2f, 24.2f);
            probe.center = new Vector3(0, 1.4f, 0);         // box covers floor to ceiling
            probe.boxProjection = true;
            probe.mode = ReflectionProbeMode.Baked;
            probe.resolution = 512;                         // the water mirrors it, so keep the ceiling crisp
            probe.hdr = true;
        }

        static AudioSource Source(GameObject at, string clip, bool loop, float vol, float min, float max, bool play)
        {
            var a = at.AddComponent<AudioSource>();
            a.clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{Root}/Audio/{clip}");
            a.loop = loop; a.volume = vol; a.playOnAwake = play;
            a.spatialBlend = 1f;                                    // fully 3D
            a.rolloffMode = AudioRolloffMode.Logarithmic;
            a.minDistance = min; a.maxDistance = max;
            a.dopplerLevel = 0;
            return a;
        }

        static void SetupAudio(Dictionary<string, TMUCRole> byName, ShiftTasks tasks)
        {
            foreach (var r in byName.Values)
            {
                if (r.role == "audio_source_ambience") Source(r.gameObject, "A_PoolAmbience_Loop.wav", true, 0.6f, 3f, 30f, true);
                if (r.role == "audio_source_pa")
                {
                    var a = Source(r.gameObject, "A_PA_Chime.wav", false, 0.9f, 2f, 40f, r.name == "Audio_PA_1");
                    if (r.name == "Audio_PA_2") tasks.paChime = a;
                }
            }
            // Hum from one ceiling panel, audible only when you stand under it.
            var hum = new GameObject("Audio_LightHum");
            hum.transform.position = new Vector3(-3.5f, 5.8f, -12f);
            Source(hum, "A_LightHum_Loop.wav", true, 0.25f, 0.8f, 7f, true);
        }

        static void SetupAtmosphere(Bounds water)
        {
            // Dust motes drifting in the window light along the +X (Blender) window wall.
            var go = new GameObject("FX_DustMotes");
            go.transform.position = new Vector3(-5.2f, 3.2f, -12f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.duration = 10;
            main.startLifetime = 14; main.startSpeed = 0.02f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.02f);
            main.startColor = new Color(1f, 0.97f, 0.9f, 0.35f);
            main.maxParticles = 300; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.prewarm = true;
            var em = ps.emission; em.rateOverTime = 18;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(3.5f, 4.5f, 20f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.05f; noise.frequency = 0.3f; noise.scrollSpeed = 0.05f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                      new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.3f), new GradientAlphaKey(1, 0.7f), new GradientAlphaKey(0, 1) });
            col.color = g;
            var pm = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            pm.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Textures/T_DustMote.png"));
            Transparent(pm, false);
            AssetDatabase.CreateAsset(pm, MatDir + "/FX_DustMote.mat");
            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = pm;
            pr.shadowCastingMode = ShadowCastingMode.Off;
        }

        // ---------------------------------------------------------------- player

        static void SetupPlayer(Dictionary<string, TMUCRole> byName, WaterRipples ripples)
        {
            var start = byName["PlayerStart"].transform;
            var pos = start.position;
            var rot = Quaternion.Euler(0, 180, 0);              // face down the hall (Blender +Y = Unity -Z)

            string rigGuid = AssetDatabase.FindAssets("\"XR Origin (XR Rig)\" t:Prefab").FirstOrDefault();
            if (rigGuid != null)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(rigGuid));
                var rig = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                rig.transform.SetPositionAndRotation(pos, rot);
                foreach (var t in rig.GetComponentsInChildren<Transform>(true))
                    if (t.name.EndsWith("Controller") && (t.name.StartsWith("Left") || t.name.StartsWith("Right")))
                        ripples.probes.Add(t);
                Log($"XR Origin placed; {ripples.probes.Count} controllers feed water ripples");

                string simGuid = AssetDatabase.FindAssets("\"XR Interaction Simulator\" t:Prefab").FirstOrDefault();
                if (simGuid != null)
                {
                    var sim = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(simGuid)));
                    sim.SetActive(false);                       // turn on to test in the editor without a headset
                }
            }
            else
            {
                Debug.LogWarning("[TMUC] XR Origin prefab not found (import XRI Starter Assets); using the desktop rig only");
                var body = new GameObject("DesktopRig");
                body.transform.SetPositionAndRotation(pos + Vector3.up * 0.9f, rot);
                var cc = body.AddComponent<CharacterController>();
                cc.height = 1.7f; cc.radius = 0.25f;
                var cam = new GameObject("Head").AddComponent<Camera>();
                cam.transform.SetParent(body.transform, false);
                cam.transform.localPosition = Vector3.up * 0.7f;
                cam.nearClipPlane = 0.05f;
                cam.tag = "MainCamera";
                cam.gameObject.AddComponent<AudioListener>();
                body.AddComponent<DesktopRig>().head = cam.transform;
                ripples.probes.Add(cam.transform);
            }
        }

        static void AddToBuildSettings()
        {
            var list = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            list.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        static void Log(string s) => Debug.Log("[TMUC] " + s);

        // ---------------------------------------------------------------- verification screenshots

        [MenuItem("TMUC/Render Check Screenshots")]
        public static void Screenshots()
        {
            EditorSceneManager.OpenScene(ScenePath);
            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../TMUC_Screenshots"));
            Directory.CreateDirectory(outDir);
            var shots = new (string name, Vector3 pos, Vector3 euler)[]
            {
                ("01_start_eye", new Vector3(4.8f, 1.6f, -1.2f), new Vector3(8, 200, 0)),
                ("02_deck_toward_exit", new Vector3(5.5f, 1.6f, -6f), new Vector3(6, 185, 0)),
                ("03_pool_overview", new Vector3(5.8f, 4.6f, -1.0f), new Vector3(28, 205, 0)),
                ("04_water_closeup", new Vector3(-0.5f, 0.9f, -8f), new Vector3(30, 160, 0)),
                ("05_exit_door", new Vector3(3.5f, 1.6f, -19.5f), new Vector3(0, 165, 0)),
                ("06_back_toward_entrance", new Vector3(-1f, 2.0f, -22f), new Vector3(8, 15, 0)),
            };
            var go = new GameObject("ShotCam");
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 80; cam.nearClipPlane = 0.05f; cam.farClipPlane = 400;
            var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var img = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            foreach (var s in shots)
            {
                go.transform.SetPositionAndRotation(s.pos, Quaternion.Euler(s.euler));
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                img.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
                img.Apply();
                File.WriteAllBytes(Path.Combine(outDir, s.name + ".png"), img.EncodeToPNG());
                Log("screenshot " + s.name);
            }
            RenderTexture.active = null;
            Object.DestroyImmediate(go);
        }
    }
}
