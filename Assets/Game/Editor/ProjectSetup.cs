using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static DungeonShooter.EditorTools.SetupUtil;

namespace DungeonShooter.EditorTools
{
    // Воспроизводимая сборка проекта из кода: слои, материалы, префабы, характеристики, UI, пост-обработка, сцена.
    // Префабы, материалы и сцена перезаписываются; ассеты характеристик (Settings/Stats) создаются один раз и не трогаются.
    public static class ProjectSetup
    {
        const string Imported = "Assets/Imported";
        const string Kenney = Imported + "/kenney_factory-kit_3.0/Models/FBX format";
        const string Bots = Imported + "/Robot Enemy/LOD";   // модели с тремя уровнями детализации (_LOD0.._LOD2)
        const string Jammo = Imported + "/inScope_Turret/Character/Models/Jammo_LowPoly.fbx";
        const string JammoAnims = Imported + "/inScope_Turret/Animations/Jammo";
        const string JammoTextures = Imported + "/inScope_Turret/Character/Textures";
        const string TurretModel = Imported + "/inScope_Turret/Models/Turret.fbx";
        const string Stats = Root + "/Settings/Stats";
        const string Prefabs = Root + "/Prefabs";

        // Роботы в исходной сцене Blender смотрят вдоль +X (после импорта — −X); +90° разворачивает их лицом к +Z.
        const float BotModelYaw = 90f;

        static readonly string[] BlockingPropModels =
            { "box-large", "box-wide", "machine", "hopper-round", "hopper-square", "robot-arm-a", "scanner-high", "piston-round", "machine-fortified" };
        static readonly string[] DecalPropModels =
            { "indicator-special-cross", "indicator-special-lines", "indicator-special-arrow", "button-floor-square" };
        static readonly string[] WallTopPropModels =
            { "pipe-large-long", "pipe-large-bend", "box-small", "cog-b", "machine-connection-pipe" };
        // Модель смотрит вдоль Kenney −Y; в Unity это оказывается +Z или −Z — угол подбирается в CreateWallFaceProp.
        static readonly string[] WallFacePropModels =
            { "screen-panel-wide", "screen-panel-small", "screen-wide", "warning-orange" };
        const float WallFaceYaw = 0f;

        [MenuItem("DungeonShooter/Setup Project")]
        public static void RunAll()
        {
            EnsureFolder($"{Root}/Materials");
            EnsureFolder($"{Root}/Animation");
            EnsureFolder(Stats);
            EnsureLayers();
            ConvertStandardMaterials(Imported + "/inScope_Turret");
            var mats = CreateMaterials();
            var stats = CreateStats();
            var prefabs = CreatePrefabs(mats, stats);
            var settings = CreateOrLoad<OptimizationSettings>($"{Root}/Settings/OptimizationSettings.asset");
            var config = CreateOrLoad<GameConfig>($"{Root}/Settings/GameConfig.asset");
            FillConfig(config, prefabs, mats);
            var postFx = CreatePostFx();
            CreateEffects(config, mats);
            EditorUtility.SetDirty(settings);
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
            CreateGameScene(postFx);
            SceneBuilders.BuildAll();   // меню, стенды ЛР 3–5 и порядок сцен в Build Settings
            Debug.Log("[ProjectSetup] Done");
        }

        static void EnsureLayers()
        {
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tagManager.FindProperty("layers");
            void Set(int i, string name) => layers.GetArrayElementAtIndex(i).stringValue = name;
            Set(Layers.Wall, "Wall");
            Set(Layers.Player, "Player");
            Set(Layers.Enemy, "Enemy");
            Set(Layers.PlayerBullet, "PlayerBullet");
            Set(Layers.EnemyBullet, "EnemyBullet");
            tagManager.ApplyModifiedProperties();
            Layers.ConfigureCollisions();
        }

        // ---------- Материалы ----------

        // Материалы inScope сделаны под встроенный шейдер Standard — в URP он рисуется розовым. Переводим на URP/Lit.
        static void ConvertStandardMaterials(string folder)
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { folder }))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (m == null || m.shader == null || m.shader.name != "Standard") continue;
                var mainTex = m.GetTexture("_MainTex");
                var color = m.GetColor("_Color");
                float metallic = m.GetFloat("_Metallic");
                float smoothness = m.GetFloat("_Glossiness");
                m.shader = lit;
                m.SetTexture("_BaseMap", mainTex);
                m.SetColor("_BaseColor", color);
                m.SetFloat("_Metallic", metallic);
                m.SetFloat("_Smoothness", smoothness);
                EditorUtility.SetDirty(m);
            }
        }

        struct Mats { public Material wall, floor, rock, playerBullet, enemyBullet, heal, fireRate, shield, jammo, jammoEyes, dust; }

        static Mats CreateMaterials()
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            var m = new Mats
            {
                wall = Mat("Wall", lit, new Color(0.42f, 0.45f, 0.52f)),
                floor = CreateFloorMaterial(lit),
                rock = Mat("Rock", lit, new Color(0.12f, 0.13f, 0.16f)),
                // HDR-цвета > 1 — пули светятся через Bloom.
                playerBullet = Mat("PlayerBullet", unlit, new Color(0.4f, 1.6f, 2.2f)),
                enemyBullet = Mat("EnemyBullet", unlit, new Color(2.4f, 0.35f, 1.1f)),
                heal = Mat("PickupHeal", unlit, new Color(0.4f, 1.6f, 0.5f)),
                fireRate = Mat("PickupFireRate", unlit, new Color(1.8f, 1.3f, 0.3f)),
                shield = Mat("PickupShield", unlit, new Color(0.5f, 0.8f, 2f)),
                jammo = CreateJammoMaterial(lit),
                jammoEyes = Mat("JammoEyes", lit, Color.white),
                dust = CreateDustMaterial(),
            };
            m.rock.SetFloat("_Smoothness", 0.05f);
            m.jammoEyes.SetTexture("_BaseMap", Texture($"{JammoTextures}/jammo_eyes.png"));
            return m;
        }

        // Тёмная плитка 2×2 м со светлой окантовкой — видно сетку и движение.
        static Material CreateFloorMaterial(Shader lit)
        {
            const int size = 128;
            var fill = new Color(0.15f, 0.16f, 0.19f);
            var line = new Color(0.24f, 0.26f, 0.31f);
            var tex = GenerateTexture($"{Root}/Materials/FloorTile.png", size, (x, y) =>
            {
                bool edge = x < 3 || y < 3 || x >= size - 3 || y >= size - 3;
                bool inner = !edge && (x == size / 2 || y == size / 2);
                return edge ? line : inner ? Color.Lerp(fill, line, 0.35f) : fill;
            }, TextureWrapMode.Repeat);
            var m = Mat("Floor", lit, Color.white);
            m.SetTexture("_BaseMap", tex);
            m.SetFloat("_Smoothness", 0.15f);
            return m;
        }

        // Исходные материалы Jammo ссылаются на текстуры, которых нет в проекте (поэтому он был белым).
        // Цвет — синяя расцветка t_jammo_blue (из PSD-альтернатив, сжата до PNG 1024), карты нормалей/металла — mixbot (та же развёртка).
        static Material CreateJammoMaterial(Shader lit)
        {
            var m = Mat("Jammo", lit, Color.white);
            m.SetTexture("_BaseMap", Texture($"{JammoTextures}/t_jammo_blue.png"));
            m.SetTexture("_BumpMap", Texture($"{JammoTextures}/mixbot_low_mixamo_edit1_Normal.png", normalMap: true));
            m.EnableKeyword("_NORMALMAP");
            m.SetTexture("_MetallicGlossMap", Texture($"{JammoTextures}/mixbot_low_mixamo_edit1_MetallicSmoothness.png", sRGB: false));
            m.EnableKeyword("_METALLICSPECGLOSSMAP");
            m.SetTexture("_OcclusionMap", Texture($"{JammoTextures}/mixbot_low_mixamo_edit1_AO.png", sRGB: false));
            m.EnableKeyword("_OCCLUSIONMAP");
            m.SetFloat("_Smoothness", 0.6f);
            return m;
        }

        // Мягкое пятно пыли: прозрачный URP Particles/Unlit с радиальной текстурой.
        static Material CreateDustMaterial()
        {
            const int size = 64;
            var tex = GenerateTexture($"{Root}/Materials/DustPuff.png", size, (x, y) =>
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                return new Color(1f, 1f, 1f, a * a);
            }, TextureWrapMode.Clamp);
            var m = Mat("Dust", Shader.Find("Universal Render Pipeline/Particles/Unlit"), Color.white);
            m.SetTexture("_BaseMap", tex);
            m.SetFloat("_Surface", 1f);   // Transparent
            m.SetFloat("_Blend", 0f);     // Alpha
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            return m;
        }

        // ---------- Характеристики ----------

        struct StatAssets { public PlayerStats player; public EnemyStats chaser, fast, shooter, turret, boss; }

        static StatAssets CreateStats() => new StatAssets
        {
            player = CreateOrLoad<PlayerStats>($"{Stats}/Player.asset"),
            chaser = CreateOrLoad<EnemyStats>($"{Stats}/Chaser.asset", s =>
            {
                s.baseHp = 4; s.moveSpeed = 3.5f; s.deathScale = 1f;
            }),
            fast = CreateOrLoad<EnemyStats>($"{Stats}/FastChaser.asset", s =>
            {
                s.baseHp = 1; s.hpGrowthPerMinute = 0.1f; s.moveSpeed = 6f; s.deathScale = 0.6f;
            }),
            shooter = CreateOrLoad<EnemyStats>($"{Stats}/Shooter.asset", s =>
            {
                s.baseHp = 3; s.moveSpeed = 3f; s.deathScale = 1f;
                s.bulletSpeed = 11f; s.fireInterval = 1.8f; s.fireRateGrowthPerMinute = 0.04f;
                s.burstCount = 3; s.burstInterval = 0.15f; s.attackRange = 12f;
            }),
            turret = CreateOrLoad<EnemyStats>($"{Stats}/Turret.asset", s =>
            {
                s.baseHp = 8; s.moveSpeed = 0f; s.speedGrowthPerMinute = 0f; s.deathScale = 1.5f;
                s.bulletSpeed = 7f; s.fireInterval = 0.12f; s.attackRange = 24f;
            }),
            boss = CreateOrLoad<EnemyStats>($"{Stats}/Boss.asset", s =>
            {
                s.baseHp = 120; s.moveSpeed = 2f; s.deathScale = 3.5f;
                s.contactDamage = 2; s.contactRange = 2.2f;
                s.bulletSpeed = 8f; s.fireInterval = 0.6f; s.fireRateGrowthPerMinute = 0f;
                s.summonInterval = 6f; s.summonCount = 3;
            }),
        };

        // ---------- Префабы ----------

        struct PrefabSet
        {
            public GameObject wall, floor;
            public GameObject[] blocking, decals, wallTop, wallFace;
            public Player player;
            public Enemy chaser, fast;
            public ShooterEnemy shooter;
            public Turret turret;
            public Boss boss;
            public Projectile playerBullet, enemyBullet;
            public Pickup[] pickups;
        }

        static PrefabSet CreatePrefabs(Mats m, StatAssets s)
        {
            var p = new PrefabSet();

            // Стена: куб 2×1.8×2 (невысокая, чтобы не закрывать обзор сверху), BoxCollider, слой Wall.
            var wallRoot = new GameObject("Wall");
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "Block";
            wall.transform.SetParent(wallRoot.transform, false);
            wall.transform.localScale = new Vector3(LevelGrid.CellSize, LevelBuilder.WallHeight, LevelGrid.CellSize);
            wall.transform.localPosition = new Vector3(0f, LevelBuilder.WallHeight / 2f, 0f);
            wall.GetComponent<Renderer>().sharedMaterial = m.wall;
            SetLayer(wallRoot, Layers.Wall);
            p.wall = Save(wallRoot, $"{Prefabs}/Wall.prefab");

            // Пол: Quad 2×2 м с плиткой (у моделей kenney UV указывают в палитру, текстура на них не ложится).
            var floor = new GameObject("Floor");
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.SetParent(floor.transform, false);
            quad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            quad.transform.localScale = new Vector3(LevelGrid.CellSize, LevelGrid.CellSize, 1f);
            quad.GetComponent<Renderer>().sharedMaterial = m.floor;
            p.floor = Save(floor, $"{Prefabs}/Floor.prefab");

            p.blocking = new GameObject[BlockingPropModels.Length];
            for (int i = 0; i < BlockingPropModels.Length; i++)
                p.blocking[i] = CreateProp(BlockingPropModels[i], blocking: true);
            p.decals = new GameObject[DecalPropModels.Length];
            for (int i = 0; i < DecalPropModels.Length; i++)
                p.decals[i] = CreateProp(DecalPropModels[i], blocking: false);
            p.wallTop = new GameObject[WallTopPropModels.Length];
            for (int i = 0; i < WallTopPropModels.Length; i++)
                p.wallTop[i] = CreateDecor(WallTopPropModels[i], "WallTop", 1.5f, 0.9f, 0f);
            p.wallFace = new GameObject[WallFacePropModels.Length];
            for (int i = 0; i < WallFacePropModels.Length; i++)
                p.wallFace[i] = CreateDecor(WallFacePropModels[i], "WallFace", 1.5f, 1.4f, WallFaceYaw);

            p.playerBullet = CreateBullet("PlayerBullet", m.playerBullet, Layers.PlayerBullet, Layers.PlayerHitMask, 0.3f);
            p.enemyBullet = CreateBullet("EnemyBullet", m.enemyBullet, Layers.EnemyBullet, Layers.EnemyHitMask, 0.4f);

            p.player = CreatePlayer(m, s.player);

            p.chaser = CreateEnemy<Enemy>("Chaser", $"{Bots}/Bot_B_LODs.fbx", s.chaser, 1.6f, 0.5f, null);
            p.fast = CreateEnemy<Enemy>("FastChaser", $"{Bots}/Bot_E_LODs.fbx", s.fast, 1.0f, 0.4f, null, colliderHeight: 1.5f);
            p.shooter = CreateEnemy<ShooterEnemy>("Shooter", $"{Bots}/Bot_D_LODs.fbx", s.shooter, 1.5f, 0.5f,
                e => e.muzzle = AddMuzzle(e.transform, 1.1f, 0.6f));
            p.turret = CreateEnemy<Turret>("Turret", TurretModel, s.turret, 1.8f, 0.7f,
                e => e.muzzle = AddMuzzle(e.transform, 1.2f, 0.7f), modelYaw: 0f);   // стволы модели смотрят вдоль +Z
            p.boss = CreateEnemy<Boss>("Boss", $"{Bots}/Bot_A_LODs.fbx", s.boss, 3.4f, 1.3f,
                e => e.muzzle = AddMuzzle(e.transform, 1.1f, 1.2f));

            p.pickups = new[]
            {
                CreatePickup("PickupHeal", $"{Kenney}/box-small.fbx", m.heal, PickupType.Heal),
                CreatePickup("PickupFireRate", $"{Kenney}/cog-a.fbx", m.fireRate, PickupType.FireRate),
                CreatePickup("PickupShield", $"{Kenney}/cone.fbx", m.shield, PickupType.Shield),
            };
            return p;
        }

        // Проп окружения: блокирующий — в размер клетки с BoxCollider (слой Wall, пули о него разбиваются); декаль — плоско на полу.
        static GameObject CreateProp(string model, bool blocking)
        {
            var root = new GameObject(model);
            var go = Model($"{Kenney}/{model}.fbx", "Model");
            go.transform.SetParent(root.transform, false);
            if (blocking)
            {
                FitFootprint(go, 1.7f, 2.4f);
                var b = Measure(go);
                var box = root.AddComponent<BoxCollider>();
                box.center = b.center;
                box.size = new Vector3(Mathf.Max(b.size.x, 1.2f), Mathf.Max(b.size.y, 1f), Mathf.Max(b.size.z, 1.2f));
                SetLayer(root, Layers.Wall);
            }
            else
            {
                FitFootprint(go, 1.6f, 0.2f);
                go.transform.position += Vector3.up * 0.01f;
            }
            return Save(root, $"{Prefabs}/Props/{model}.prefab");
        }

        // Декор без коллайдера (верх стены / пульты у стен).
        static GameObject CreateDecor(string model, string folder, float footprint, float maxHeight, float yaw)
        {
            var root = new GameObject(model);
            var go = Model($"{Kenney}/{model}.fbx", "Model");
            go.transform.SetParent(root.transform, false);
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            FitFootprint(go, footprint, maxHeight);
            return Save(root, $"{Prefabs}/Props/{folder}/{model}.prefab");
        }

        static Projectile CreateBullet(string name, Material mat, int layer, int hitMask, float size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            go.transform.localScale = Vector3.one * size;
            Object.DestroyImmediate(go.GetComponent<SphereCollider>());
            var mc = go.AddComponent<MeshCollider>();   // наивный режим: выпуклый MeshCollider + Rigidbody
            mc.convex = true;
            var rb = go.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.isKinematic = true;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            var proj = go.AddComponent<Projectile>();
            proj.hitMask = hitMask;
            SetLayer(go, layer);
            return Save(go, $"{Prefabs}/{name}.prefab").GetComponent<Projectile>();
        }

        static Player CreatePlayer(Mats m, PlayerStats stats)
        {
            var root = new GameObject("Player");
            var cc = root.AddComponent<CharacterController>();
            cc.radius = 0.4f;
            cc.height = 1.8f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            root.AddComponent<Health>();
            var player = root.AddComponent<Player>();
            player.stats = stats;

            var model = Model(Jammo, "Model");
            model.transform.SetParent(root.transform, false);
            FitHeight(model, 1.7f);
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                var slots = r.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                    slots[i] = slots[i] != null && slots[i].name.ToLower().Contains("eye") ? m.jammoEyes : m.jammo;
                r.sharedMaterials = slots;
            }
            var animator = model.GetComponent<Animator>();
            if (animator == null) animator = model.AddComponent<Animator>();   // не `??`: Unity-объекты с «фальшивым null»
            animator.runtimeAnimatorController = CreatePlayerAnimator();
            animator.applyRootMotion = false;
            player.animator = animator;
            player.torsoBones = new[] { FindBone(model.transform, "mixamorig:Spine1"), FindBone(model.transform, "mixamorig:Spine2") };
            player.dashDust = CreateDust(root.transform, m.dust);

            // Кольцо под игроком и индикатор прицела (в стиле Brawl Stars).
            FloorQuad("SelfRing", root.transform, CreateRingMaterial("PlayerRing", CreateRingTexture(), new Color(0.3f, 0.9f, 1.3f, 0.55f)), 1.9f);
            player.aimIndicator = CreateAimIndicator(root.transform);

            SetLayer(root, Layers.Player);
            return Save(root, $"{Prefabs}/Player.prefab").GetComponent<Player>();
        }

        // Стрелка на краю кольца + пунктирная линия прицела, гаснущая к концу. Корень поворачивает Player (LookRotation прицела).
        static Transform CreateAimIndicator(Transform parent)
        {
            var root = new GameObject("AimIndicator").transform;
            root.SetParent(parent, false);

            const int size = 64;
            var chevronTex = GenerateTexture($"{Root}/Materials/AimChevron.png", size, (x, y) =>
            {
                float u = (x + 0.5f) / size, v = (y + 0.5f) / size;
                float outer = (0.9f - v) * 0.62f;   // треугольник остриём вверх (+v = вперёд)
                float inner = (0.62f - v) * 0.62f;  // вырез снизу — получается шеврон
                float dx = Mathf.Abs(u - 0.5f);
                bool inside = v > 0.12f && v < 0.9f && dx < outer && !(v < 0.62f && dx < inner);
                return new Color(1f, 1f, 1f, inside ? 1f : 0f);
            }, TextureWrapMode.Clamp);
            var chevron = FloorQuad("Chevron", root, CreateRingMaterial("AimChevron", chevronTex, new Color(0.5f, 1.4f, 2f, 0.9f)), 0.5f);
            chevron.transform.localPosition = new Vector3(0f, 0.035f, 1.2f);

            var lineTex = GenerateTexture($"{Root}/Materials/AimLine.png", size, (x, y) =>
            {
                float u = (x + 0.5f) / size, v = (y + 0.5f) / size;
                float dash = Mathf.Repeat(v * 9f, 1f) < 0.55f ? 1f : 0f;
                float edge = Mathf.Clamp01(1f - Mathf.Abs(u - 0.5f) * 2.2f);
                return new Color(1f, 1f, 1f, dash * edge * (1f - v));
            }, TextureWrapMode.Clamp);
            var line = FloorQuad("Line", root, CreateRingMaterial("AimLine", lineTex, new Color(0.4f, 1.1f, 1.6f, 0.45f)), 1f);
            line.transform.localPosition = new Vector3(0f, 0.035f, 4f);
            line.transform.localScale = new Vector3(0.14f, 5f, 1f);
            return root;
        }

        static Transform FindBone(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            Debug.LogWarning($"[ProjectSetup] bone not found: {name}");
            return null;
        }

        // Пыль из-под ног при рывке: частицы в мировых координатах, emission включает Player.
        static ParticleSystem CreateDust(Transform parent, Material material)
        {
            var go = new GameObject("DashDust");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.1f, 0f);
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = 1f;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.75f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.78f, 0.74f, 0.66f, 0.6f), new Color(0.6f, 0.57f, 0.52f, 0.45f));
            main.gravityModifier = -0.04f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 150;
            main.playOnAwake = true;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.rateOverDistance = 14f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.35f;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 1.6f));

            var color = ps.colorOverLifetime;
            color.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.6f, 0.4f), new GradientAlphaKey(0f, 1f) });
            color.color = g;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }

        static AnimatorController CreatePlayerAnimator()
        {
            string path = $"{Root}/Animation/Player.controller";
            AssetDatabase.DeleteAsset(path);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            var sm = ctrl.layers[0].stateMachine;
            var idle = sm.AddState("Idle");
            idle.motion = AssetDatabase.LoadAssetAtPath<AnimationClip>($"{JammoAnims}/Idles/Idle_Battle.anim");
            var run = sm.AddState("Run");
            run.motion = AssetDatabase.LoadAssetAtPath<AnimationClip>($"{JammoAnims}/Runs/Run_Forward.anim");
            sm.defaultState = idle;
            var toRun = idle.AddTransition(run);
            toRun.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
            toRun.hasExitTime = false;
            toRun.duration = 0.1f;
            var toIdle = run.AddTransition(idle);
            toIdle.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
            toIdle.hasExitTime = false;
            toIdle.duration = 0.1f;
            return ctrl;
        }

        static T CreateEnemy<T>(string name, string modelPath, EnemyStats stats, float height, float radius,
            System.Action<T> configure, float modelYaw = BotModelYaw, float colliderHeight = -1f) where T : Enemy
        {
            var root = new GameObject(name);
            var capsule = root.AddComponent<CapsuleCollider>();
            float ch = colliderHeight > 0f ? colliderHeight : height;
            capsule.radius = radius;
            capsule.height = ch;
            capsule.center = new Vector3(0f, ch / 2f, 0f);
            root.AddComponent<Health>();
            var enemy = root.AddComponent<T>();
            enemy.stats = stats;
            var anim = root.AddComponent<EnemyAnimator>();

            var model = Model(modelPath, "Model");
            model.transform.SetParent(root.transform, false);
            model.transform.localRotation = Quaternion.Euler(0f, modelYaw, 0f);
            FitHeight(model, height);
            // В игре камера высоко: переключаем LOD поздно, чтобы вблизи роботы оставались детальными.
            var lod = model.GetComponentInChildren<LODGroup>();
            if (lod != null) SceneBuilders.SetLodHeights(lod, 0.06f, 0.025f, 0.004f);
            anim.model = model.transform;
            anim.bobHeight = stats.moveSpeed > 0f ? 0.08f * height : 0f;
            anim.stepsPerMeter = 2.2f / height;

            configure?.Invoke(enemy);
            SetLayer(root, Layers.Enemy);
            return Save(root, $"{Prefabs}/{name}.prefab").GetComponent<T>();
        }

        static Pickup CreatePickup(string name, string modelPath, Material mat, PickupType type)
        {
            var root = new GameObject(name);
            var model = Model(modelPath, "Model");
            model.transform.SetParent(root.transform, false);
            FitHeight(model, 0.7f);
            foreach (var r in model.GetComponentsInChildren<Renderer>()) r.sharedMaterial = mat;
            root.AddComponent<Pickup>().type = type;
            return Save(root, $"{Prefabs}/{name}.prefab").GetComponent<Pickup>();
        }

        static Transform AddMuzzle(Transform parent, float height, float forward)
        {
            var mz = new GameObject("Muzzle").transform;
            mz.SetParent(parent, false);
            mz.localPosition = new Vector3(0f, height, forward);
            return mz;
        }

        static void FillConfig(GameConfig c, PrefabSet p, Mats m)
        {
            c.wallPrefab = p.wall;
            c.floorPrefab = p.floor;
            c.wallSharedMaterial = m.wall;
            c.rockMaterial = m.rock;
            c.blockingProps = p.blocking;
            c.decalProps = p.decals;
            c.wallTopProps = p.wallTop;
            c.wallFaceProps = p.wallFace;
            c.playerPrefab = p.player;
            c.chaserPrefab = p.chaser;
            c.fastPrefab = p.fast;
            c.shooterPrefab = p.shooter;
            c.turretPrefab = p.turret;
            c.bossPrefab = p.boss;
            c.playerBulletPrefab = p.playerBullet;
            c.enemyBulletPrefab = p.enemyBullet;
            c.pickupPrefabs = p.pickups;
        }

        // ---------- Эффекты смерти ----------

        static void CreateEffects(GameConfig config, Mats m)
        {
            var additive = CreateParticleMaterial("FxAdditive", additive: true);
            var smoke = CreateParticleMaterial("FxSmoke", additive: false);
            config.explosionPrefab = CreateExplosion(additive, smoke);
            var ringTex = CreateRingTexture();
            config.consolePrefab = CreateConsole(CreateRingMaterial("ConsoleRing", ringTex, new Color(0.3f, 1.2f, 1.6f, 0.6f)));
            AddAuraRing(config.turretPrefab, CreateRingMaterial("TurretAura", ringTex, new Color(1.4f, 0.2f, 0.15f, 0.35f)), config.turretAuraRadius);
            config.scorchPrefab = CreateScorch();
            SetImpact(config.playerBulletPrefab, CreateImpact("PlayerImpact", additive, new Color(0.5f, 1.8f, 2.4f, 1f)));
            SetImpact(config.enemyBulletPrefab, CreateImpact("EnemyImpact", additive, new Color(2.6f, 0.4f, 1.2f, 1f)));
            EditorUtility.SetDirty(config);
        }

        static Material CreateParticleMaterial(string name, bool additive)
        {
            var m = Mat(name, Shader.Find("Universal Render Pipeline/Particles/Unlit"), Color.white);
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Root}/Materials/DustPuff.png"));
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);   // 2 = Additive, 0 = Alpha
            m.SetFloat("_SrcBlend", (float)(additive ? BlendMode.SrcAlpha : BlendMode.SrcAlpha));
            m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            return m;
        }

        // Взрыв: вспышка + огненный шар + искры + дым + короткая вспышка света. Масштаб корня масштабирует всё.
        static GameObject CreateExplosion(Material additive, Material smoke)
        {
            var root = new GameObject("Explosion");
            var fx = root.AddComponent<ExplosionFx>();

            ParticleSystem Burst(string name, Material mat, int count, Vector2 life, Vector2 speed, Vector2 size,
                Color c0, Color c1, float gravity, bool stretch)
            {
                var go = new GameObject(name);
                go.transform.SetParent(root.transform, false);
                var ps = go.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.duration = 0.5f;
                main.loop = false;
                main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
                main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
                main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = new ParticleSystem.MinMaxGradient(c0, c1);
                main.gravityModifier = gravity;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.playOnAwake = true;
                var emission = ps.emission;
                emission.rateOverTime = 0f;
                emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = 0.25f;
                var col = ps.colorOverLifetime;
                col.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.6f, 0.6f, 0.6f), 1f) },
                          new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.3f), new GradientAlphaKey(0f, 1f) });
                col.color = g;
                var sol = ps.sizeOverLifetime;
                sol.enabled = true;
                sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.7f, 1f, stretch ? 0.2f : 1.4f));
                var r = go.GetComponent<ParticleSystemRenderer>();
                r.sharedMaterial = mat;
                r.renderMode = stretch ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
                if (stretch) { r.velocityScale = 0.06f; r.lengthScale = 1.5f; }
                r.shadowCastingMode = ShadowCastingMode.Off;
                return ps;
            }

            Burst("Flash", additive, 1, new Vector2(0.12f, 0.12f), Vector2.zero, new Vector2(3.2f, 3.2f),
                new Color(3f, 2.2f, 1.2f, 1f), new Color(3f, 2.2f, 1.2f, 1f), 0f, false);
            Burst("Fireball", additive, 14, new Vector2(0.35f, 0.6f), new Vector2(1.5f, 4.5f), new Vector2(0.7f, 1.4f),
                new Color(2.6f, 1.2f, 0.3f, 1f), new Color(2f, 0.5f, 0.15f, 1f), -0.2f, false);
            Burst("Sparks", additive, 26, new Vector2(0.3f, 0.6f), new Vector2(6f, 12f), new Vector2(0.08f, 0.16f),
                new Color(3f, 2f, 0.8f, 1f), new Color(2.5f, 1.2f, 0.4f, 1f), 1.2f, true);
            Burst("Smoke", smoke, 9, new Vector2(0.9f, 1.6f), new Vector2(0.6f, 1.8f), new Vector2(1f, 1.8f),
                new Color(0.18f, 0.17f, 0.17f, 0.75f), new Color(0.3f, 0.28f, 0.27f, 0.6f), -0.15f, false);

            var lightGo = new GameObject("Light");
            lightGo.transform.SetParent(root.transform, false);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.6f, 0.25f);
            light.intensity = 6f;
            light.range = 6f;
            light.shadows = LightShadows.None;
            fx.flash = light;

            return Save(root, $"{Prefabs}/Fx/Explosion.prefab");
        }

        // Тонкое кольцо (для ауры турели и отметки пульта).
        static Texture2D CreateRingTexture()
        {
            const int size = 256;
            return GenerateTexture($"{Root}/Materials/Ring.png", size, (x, y) =>
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float ring = Mathf.Clamp01(1f - Mathf.Abs(r - 0.94f) / 0.04f);
                float fill = r < 0.94f ? 0.12f * r : 0f;
                return new Color(1f, 1f, 1f, Mathf.Max(ring, fill));
            }, TextureWrapMode.Clamp);
        }

        static Material CreateRingMaterial(string name, Texture2D tex, Color color)
        {
            var m = Mat(name, Shader.Find("Universal Render Pipeline/Unlit"), color);
            m.SetTexture("_BaseMap", tex);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent - 40;
            return m;
        }

        static GameObject FloorQuad(string name, Transform parent, Material m, float diameter)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = name;
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.SetParent(parent, false);
            quad.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            quad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            quad.transform.localScale = new Vector3(diameter, diameter, 1f);
            var r = quad.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return quad;
        }

        // Круг ауры на полу вокруг турели (показывает, где враги ускоряются).
        static void AddAuraRing(Turret turretPrefab, Material m, float radius)
        {
            string path = AssetDatabase.GetAssetPath(turretPrefab);
            var root = PrefabUtility.LoadPrefabContents(path);
            var ring = FloorQuad("AuraRing", root.transform, m, radius * 2f);
            SetLayer(ring, 0);
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
        }

        // Пульт улучшения: терминал kenney + сигнальный свет (красный/зелёный) + голубое кольцо на полу.
        static UpgradeConsole CreateConsole(Material ringMat)
        {
            var root = new GameObject("UpgradeConsole");
            var model = Model($"{Kenney}/screen-panel-wide.fbx", "Model");
            model.transform.SetParent(root.transform, false);
            FitFootprint(model, 1.4f, 1.4f);
            FloorQuad("Ring", root.transform, ringMat, 3.6f);
            var lightGo = new GameObject("StatusLight");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 1.8f, 0f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 5f;
            light.intensity = 3f;
            light.shadows = LightShadows.None;
            var console = root.AddComponent<UpgradeConsole>();
            console.statusLight = light;
            return Save(root, $"{Prefabs}/UpgradeConsole.prefab").GetComponent<UpgradeConsole>();
        }

        // Попадание пули: вспышка + искры, летящие от поверхности (по +Z корня = нормаль) + лёгкий дымок.
        static GameObject CreateImpact(string name, Material additive, Color color)
        {
            var root = new GameObject(name);
            var fx = root.AddComponent<ExplosionFx>();
            fx.lifetime = 0.7f;

            ParticleSystem Add(string childName, int count, Vector2 life, Vector2 speed, Vector2 size, Color c, float gravity, bool stretch, float cone)
            {
                var go = new GameObject(childName);
                go.transform.SetParent(root.transform, false);
                var ps = go.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.duration = 0.2f;
                main.loop = false;
                main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
                main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
                main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
                main.startColor = c;
                main.gravityModifier = gravity;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.playOnAwake = true;
                var emission = ps.emission;
                emission.rateOverTime = 0f;
                emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = cone;
                shape.radius = 0.02f;
                var col = ps.colorOverLifetime;
                col.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                          new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
                col.color = g;
                var sol = ps.sizeOverLifetime;
                sol.enabled = true;
                sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, stretch ? 0.3f : 0.2f));
                var r = go.GetComponent<ParticleSystemRenderer>();
                r.sharedMaterial = additive;
                r.renderMode = stretch ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
                if (stretch) { r.velocityScale = 0.05f; r.lengthScale = 1.2f; }
                r.shadowCastingMode = ShadowCastingMode.Off;
                return ps;
            }

            Add("Flash", 1, new Vector2(0.07f, 0.07f), Vector2.zero, new Vector2(0.9f, 0.9f), color, 0f, false, 0f);
            Add("Sparks", 9, new Vector2(0.15f, 0.35f), new Vector2(3f, 7f), new Vector2(0.05f, 0.09f), color, 0.8f, true, 60f);
            Add("Glow", 3, new Vector2(0.15f, 0.25f), new Vector2(0.3f, 1f), new Vector2(0.25f, 0.45f), color * 0.6f, 0f, false, 40f);
            return Save(root, $"{Prefabs}/Fx/{name}.prefab");
        }

        static void SetImpact(Projectile bulletPrefab, GameObject impact)
        {
            var root = PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(bulletPrefab));
            root.GetComponent<Projectile>().impactPrefab = impact;
            PrefabUtility.SaveAsPrefabAsset(root, AssetDatabase.GetAssetPath(bulletPrefab));
            PrefabUtility.UnloadPrefabContents(root);
        }

        // След на полу: тёмное пятно с рваным краем (прозрачный Unlit-квад).
        static GameObject CreateScorch()
        {
            const int size = 128;
            var rnd = new System.Random(5);
            var noise = new float[16];
            for (int i = 0; i < noise.Length; i++) noise[i] = 0.75f + (float)rnd.NextDouble() * 0.25f;
            var tex = GenerateTexture($"{Root}/Materials/Scorch.png", size, (x, y) =>
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float ang = (Mathf.Atan2(dy, dx) / (Mathf.PI * 2f) + 0.5f) * noise.Length;
                int i0 = Mathf.FloorToInt(ang) % noise.Length, i1 = (i0 + 1) % noise.Length;
                float edge = Mathf.Lerp(noise[i0], noise[i1], ang - Mathf.Floor(ang));
                float a = Mathf.Clamp01((edge - r) / 0.35f);
                return new Color(0.03f, 0.025f, 0.02f, a * 0.85f);
            }, TextureWrapMode.Clamp);

            var m = Mat("Scorch", Shader.Find("Universal Render Pipeline/Unlit"), Color.white);
            m.SetTexture("_BaseMap", tex);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent - 50;

            var root = new GameObject("Scorch");
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.SetParent(root.transform, false);
            quad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            quad.transform.localScale = new Vector3(2.4f, 2.4f, 1f);
            var qr = quad.GetComponent<Renderer>();
            qr.sharedMaterial = m;
            qr.shadowCastingMode = ShadowCastingMode.Off;
            return Save(root, $"{Prefabs}/Fx/Scorch.prefab");
        }

        // ---------- Пост-обработка ----------

        static VolumeProfile CreatePostFx()
        {
            string path = $"{Root}/Settings/PostFX.asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);

            T Add<T>() where T : VolumeComponent
            {
                var c = profile.Add<T>(true);
                c.name = typeof(T).Name;
                AssetDatabase.AddObjectToAsset(c, profile);
                return c;
            }

            var bloom = Add<Bloom>();
            bloom.threshold.value = 1f;
            bloom.intensity.value = 1.2f;
            bloom.scatter.value = 0.6f;

            var vignette = Add<Vignette>();
            vignette.intensity.value = 0.28f;
            vignette.smoothness.value = 0.45f;
            vignette.color.value = Color.black;

            var chroma = Add<ChromaticAberration>();
            chroma.intensity.value = 0f;

            var color = Add<ColorAdjustments>();
            color.contrast.value = 12f;
            color.saturation.value = 10f;

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        // ---------- Сцена ----------

        static void CreateGameScene(VolumeProfile postFx)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // NewScene выгружает неиспользуемые объекты — ссылки на ассеты нужно получить заново.
            var settings = AssetDatabase.LoadAssetAtPath<OptimizationSettings>($"{Root}/Settings/OptimizationSettings.asset");
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>($"{Root}/Settings/GameConfig.asset");
            postFx = AssetDatabase.LoadAssetAtPath<VolumeProfile>($"{Root}/Settings/PostFX.asset");

            var volumeGo = new GameObject("PostFX");
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = postFx;

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.05f, 0.07f);
            cam.fieldOfView = 50f;
            cam.farClipPlane = 200f;
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            camGo.AddComponent<AudioListener>();
            var rig = camGo.AddComponent<CameraRig>();
            rig.volume = volume;

            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            light.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(55f, -35f, 0f);

            var gmGo = new GameObject("GameManager");
            gmGo.AddComponent<LevelBuilder>();
            gmGo.AddComponent<EnemySpawner>();
            var gm = gmGo.AddComponent<GameManager>();
            var so = new SerializedObject(gm);
            so.FindProperty("settings").objectReferenceValue = settings;
            so.FindProperty("config").objectReferenceValue = config;
            so.FindProperty("cameraRig").objectReferenceValue = rig;
            so.ApplyModifiedPropertiesWithoutUndo();

            UiBuilder.Build();

            string path = $"{Root}/Scenes/Game.unity";
            EditorSceneManager.SaveScene(scene, path);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(path, true) };
        }
    }
}
