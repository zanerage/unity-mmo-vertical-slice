using System.Collections.Generic;
using MmoSlice.Demo;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;

namespace MmoSlice.EditorTools
{
    public static partial class DemoBuilder
    {
        #region State

        private sealed class PrefabContent
        {
            public NetworkObject Player;
            public NetworkObject Mob;
            public NetworkPrefabsList List;
        }

        #endregion

        #region Private Methods

        private static GameDatabase BuildData()
        {
            NetSettings settings = Asset<NetSettings>(DataFolder, "NetSettings");

            AbilityDefinition slash = NewAbility("Slash", "S", new Color(0.9f, 0.9f, 0.92f), AbilityKind.Damage, 2.6f, 0f, 1.5f, 0f, 9f, 13f, false);
            AbilityDefinition heavyStrike = NewAbility("Heavy Strike", "H", new Color(1f, 0.6f, 0.25f), AbilityKind.Damage, 2.8f, 0f, 5f, 12f, 22f, 30f, true);
            AbilityDefinition whirlwind = NewAbility("Whirlwind", "W", new Color(1f, 0.86f, 0.35f), AbilityKind.AreaDamage, 0f, 4.5f, 9f, 20f, 14f, 20f, true);
            AbilityDefinition secondWind = NewAbility("Second Wind", "+", new Color(0.45f, 0.95f, 0.5f), AbilityKind.HealSelf, 0f, 0f, 18f, 15f, 40f, 55f, true);

            AbilityDefinition arcaneBolt = NewAbility("Arcane Bolt", "A", new Color(0.72f, 0.55f, 1f), AbilityKind.Damage, 14f, 0f, 1.8f, 0f, 7f, 11f, false);
            AbilityDefinition fireball = NewAbility("Fireball", "F", new Color(1f, 0.45f, 0.2f), AbilityKind.Damage, 16f, 0f, 4f, 18f, 26f, 36f, true);
            AbilityDefinition frostNova = NewAbility("Frost Nova", "N", new Color(0.45f, 0.85f, 1f), AbilityKind.AreaDamage, 0f, 6f, 10f, 28f, 16f, 24f, true);
            AbilityDefinition mend = NewAbility("Mend", "+", new Color(0.45f, 0.95f, 0.5f), AbilityKind.HealSelf, 0f, 0f, 16f, 25f, 32f, 44f, true);

            ClassDefinition warrior = Asset<ClassDefinition>(DataFolder, "Class_Warrior");
            warrior.classId = "warrior";
            warrior.displayName = "Warrior";
            warrior.color = new Color(0.86f, 0.42f, 0.24f);
            warrior.baseHealth = 140f;
            warrior.healthPerLevel = 20f;
            warrior.baseMana = 50f;
            warrior.manaPerLevel = 4f;
            warrior.healthRegen = 1.5f;
            warrior.manaRegen = 3f;
            warrior.moveSpeed = 6f;
            warrior.autoAttack = slash;
            warrior.abilities = new[] { heavyStrike, whirlwind, secondWind };

            ClassDefinition mage = Asset<ClassDefinition>(DataFolder, "Class_Mage");
            mage.classId = "mage";
            mage.displayName = "Mage";
            mage.color = new Color(0.38f, 0.5f, 0.95f);
            mage.baseHealth = 95f;
            mage.healthPerLevel = 12f;
            mage.baseMana = 120f;
            mage.manaPerLevel = 12f;
            mage.healthRegen = 1f;
            mage.manaRegen = 6f;
            mage.moveSpeed = 6f;
            mage.autoAttack = arcaneBolt;
            mage.abilities = new[] { fireball, frostNova, mend };

            MobDefinition wolf = Asset<MobDefinition>(DataFolder, "Mob_AshfangWolf");
            wolf.displayName = "Ashfang Wolf";
            wolf.level = 1;
            wolf.color = new Color(0.52f, 0.5f, 0.56f);
            wolf.bodyScale = Vector3.one * 1.3f;
            wolf.maxHealth = 55f;
            wolf.minDamage = 4f;
            wolf.maxDamage = 7f;
            wolf.attackInterval = 1.6f;
            wolf.attackRange = 2f;
            wolf.moveSpeed = 5f;
            wolf.aggroRadius = 8f;
            wolf.leashRadius = 24f;
            wolf.respawnSeconds = 10f;
            wolf.experience = 35;
            wolf.minGold = 1;
            wolf.maxGold = 4;

            MobDefinition golem = Asset<MobDefinition>(DataFolder, "Mob_StoneGolem");
            golem.displayName = "Stone Golem";
            golem.level = 3;
            golem.color = new Color(0.3f, 0.46f, 0.52f);
            golem.bodyScale = Vector3.one;
            golem.maxHealth = 140f;
            golem.minDamage = 9f;
            golem.maxDamage = 14f;
            golem.attackInterval = 2.4f;
            golem.attackRange = 2.7f;
            golem.moveSpeed = 3.2f;
            golem.aggroRadius = 7f;
            golem.leashRadius = 20f;
            golem.respawnSeconds = 16f;
            golem.experience = 90;
            golem.minGold = 4;
            golem.maxGold = 10;

            ZoneDefinition zone = Asset<ZoneDefinition>(DataFolder, "Zone_EmberfallVale");
            BuildZone(zone, wolf, golem);

            GameDatabase database = Asset<GameDatabase>(DataFolder, "GameDatabase");
            database.settings = settings;
            database.zone = zone;
            database.classes = new[] { warrior, mage };
            database.mobs = new[] { wolf, golem };

            EditorUtility.SetDirty(warrior);
            EditorUtility.SetDirty(mage);
            EditorUtility.SetDirty(wolf);
            EditorUtility.SetDirty(golem);
            EditorUtility.SetDirty(database);
            return database;
        }

        private static AbilityDefinition NewAbility(string displayName, string glyph, Color color, AbilityKind kind, float range, float radius, float cooldown, float manaCost, float minAmount, float maxAmount, bool globalCooldown)
        {
            AbilityDefinition ability = Asset<AbilityDefinition>(DataFolder, "Ability_" + displayName.Replace(" ", string.Empty));
            ability.displayName = displayName;
            ability.glyph = glyph;
            ability.color = color;
            ability.kind = kind;
            ability.range = range;
            ability.radius = radius;
            ability.cooldown = cooldown;
            ability.manaCost = manaCost;
            ability.minAmount = minAmount;
            ability.maxAmount = maxAmount;
            ability.requiresLineOfSight = true;
            ability.triggersGlobalCooldown = globalCooldown;
            return ability;
        }

        private static void BuildZone(ZoneDefinition zone, MobDefinition wolf, MobDefinition golem)
        {
            zone.halfExtents = new Vector2(60f, 60f);
            zone.spawnPoint = new Vector2(0f, -3f);
            zone.spawnRadius = 3f;
            zone.camps = new[]
            {
                new MobCamp { mob = wolf, center = new Vector2(-30f, 24f), radius = 9f, count = 8 },
                new MobCamp { mob = golem, center = new Vector2(32f, 22f), radius = 8f, count = 6 },
                new MobCamp { mob = wolf, center = new Vector2(4f, -38f), radius = 8f, count = 6 }
            };

            List<BoxObstacle> boxes = new List<BoxObstacle>
            {
                new BoxObstacle { center = new Vector2(-14f, 2f), halfSize = new Vector2(3f, 2.5f), blocksSight = true, style = ObstacleStyle.House },
                new BoxObstacle { center = new Vector2(13.5f, 1f), halfSize = new Vector2(3.5f, 2.5f), blocksSight = true, style = ObstacleStyle.House },
                new BoxObstacle { center = new Vector2(-11f, -10f), halfSize = new Vector2(3f, 3f), blocksSight = true, style = ObstacleStyle.House },
                new BoxObstacle { center = new Vector2(11f, -11f), halfSize = new Vector2(2.5f, 3f), blocksSight = true, style = ObstacleStyle.House },
                new BoxObstacle { center = new Vector2(22f, 13f), halfSize = new Vector2(4f, 0.6f), blocksSight = true, style = ObstacleStyle.Wall },
                new BoxObstacle { center = new Vector2(42f, 28f), halfSize = new Vector2(0.6f, 4.5f), blocksSight = true, style = ObstacleStyle.Wall },
                new BoxObstacle { center = new Vector2(33f, 33f), halfSize = new Vector2(3.5f, 0.6f), blocksSight = true, style = ObstacleStyle.Wall }
            };

            List<CircleObstacle> circles = new List<CircleObstacle>
            {
                new CircleObstacle { center = new Vector2(0f, 5f), radius = 1.3f, blocksSight = true, style = ObstacleStyle.Pillar },
                new CircleObstacle { center = new Vector2(24f, 24f), radius = 0.8f, blocksSight = true, style = ObstacleStyle.Pillar },
                new CircleObstacle { center = new Vector2(39f, 17f), radius = 0.8f, blocksSight = true, style = ObstacleStyle.Pillar }
            };

            System.Random random = new System.Random(4217);
            Scatter(circles, zone, random, 26, new Vector2(-32f, 26f), 24f, ObstacleStyle.Tree, 0.55f, 0.8f, 3.4f);
            Scatter(circles, zone, random, 12, new Vector2(34f, 24f), 20f, ObstacleStyle.Rock, 1f, 1.9f, 4.2f);
            Scatter(circles, zone, random, 14, new Vector2(4f, -38f), 20f, ObstacleStyle.Tree, 0.55f, 0.8f, 3.6f);
            Scatter(circles, zone, random, 34, Vector2.zero, 58f, ObstacleStyle.Tree, 0.55f, 0.85f, 4f);
            Scatter(circles, zone, random, 10, Vector2.zero, 58f, ObstacleStyle.Rock, 0.9f, 1.6f, 4f);

            zone.boxes = boxes.ToArray();
            zone.circles = circles.ToArray();
            zone.InvalidateCollision();
            EditorUtility.SetDirty(zone);
        }

        private static void Scatter(List<CircleObstacle> circles, ZoneDefinition zone, System.Random random, int count, Vector2 center, float spread, ObstacleStyle style, float minRadius, float maxRadius, float spacing)
        {
            int placed = 0;
            int attempts = 0;

            while (placed < count && attempts < count * 40)
            {
                attempts++;
                float angle = (float)(random.NextDouble() * Mathf.PI * 2d);
                float distance = Mathf.Sqrt((float)random.NextDouble()) * spread;
                Vector2 position = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
                float radius = Mathf.Lerp(minRadius, maxRadius, (float)random.NextDouble());

                if (Mathf.Abs(position.x) > zone.halfExtents.x - 3f || Mathf.Abs(position.y) > zone.halfExtents.y - 3f)
                {
                    continue;
                }

                if (position.magnitude < 19f)
                {
                    continue;
                }

                bool blocked = false;

                for (int i = 0; i < zone.camps.Length && !blocked; i++)
                {
                    float clearance = style == ObstacleStyle.Tree ? zone.camps[i].radius + 1.5f : 4.5f;
                    blocked = (zone.camps[i].center - position).magnitude < clearance || DistanceToRoad(position, zone.camps[i].center) < 3.2f + radius;
                }

                for (int i = 0; i < circles.Count && !blocked; i++)
                {
                    blocked = (circles[i].center - position).magnitude < circles[i].radius + radius + spacing;
                }

                if (blocked)
                {
                    continue;
                }

                circles.Add(new CircleObstacle { center = position, radius = radius, blocksSight = true, style = style });
                placed++;
            }
        }

        private static float DistanceToRoad(Vector2 point, Vector2 roadEnd)
        {
            float along = Mathf.Clamp01(Vector2.Dot(point, roadEnd) / roadEnd.sqrMagnitude);
            return (point - roadEnd * along).magnitude;
        }

        private static PrefabContent BuildPrefabs(GameDatabase database, ArtContent art)
        {
            GameObject player = new GameObject("Player");
            player.AddComponent<NetworkObject>();
            NetEntity playerEntity = player.AddComponent<NetEntity>();
            playerEntity.database = database;
            player.AddComponent<PlayerLink>();
            EntityView playerView = player.AddComponent<EntityView>();
            Transform playerBody = new GameObject("Body").transform;
            playerBody.SetParent(player.transform, false);
            Renderer torso = Part(PrimitiveType.Capsule, "Torso", playerBody, new Vector3(0f, 0.95f, 0f), new Vector3(0.85f, 0.85f, 0.85f), art.Entity);
            Renderer head = Part(PrimitiveType.Sphere, "Head", playerBody, new Vector3(0f, 1.95f, 0f), new Vector3(0.52f, 0.52f, 0.52f), art.Entity);
            Part(PrimitiveType.Cube, "Visor", playerBody, new Vector3(0f, 1.98f, 0.2f), new Vector3(0.36f, 0.12f, 0.2f), art.Dark);
            Part(PrimitiveType.Cube, "Weapon", playerBody, new Vector3(0.52f, 1.05f, 0.35f), new Vector3(0.1f, 0.1f, 1.25f), art.Steel);
            Part(PrimitiveType.Cube, "Pauldrons", playerBody, new Vector3(0f, 1.48f, 0f), new Vector3(1.05f, 0.2f, 0.42f), art.Steel);
            playerView.body = playerBody;
            playerView.tinted = new[] { torso, head };
            playerView.selectionRing = RingPart("SelectionRing", player.transform, 2.1f, art.TargetRing);
            playerView.ownerRing = RingPart("OwnerRing", player.transform, 1.8f, art.OwnerRing);

            GameObject mob = new GameObject("Mob");
            mob.AddComponent<NetworkObject>();
            NetEntity mobEntity = mob.AddComponent<NetEntity>();
            mobEntity.database = database;
            EntityView mobView = mob.AddComponent<EntityView>();
            Transform mobBody = new GameObject("Body").transform;
            mobBody.SetParent(mob.transform, false);
            Transform wolf = new GameObject("Wolf").transform;
            wolf.SetParent(mobBody, false);
            Renderer wolfTorso = Part(PrimitiveType.Cube, "Torso", wolf, new Vector3(0f, 0.62f, -0.05f), new Vector3(0.55f, 0.5f, 1.2f), art.Entity);
            Renderer wolfChest = Part(PrimitiveType.Cube, "Chest", wolf, new Vector3(0f, 0.72f, 0.5f), new Vector3(0.62f, 0.62f, 0.45f), art.Entity);
            Renderer wolfHead = Part(PrimitiveType.Cube, "Head", wolf, new Vector3(0f, 0.88f, 0.9f), new Vector3(0.44f, 0.42f, 0.46f), art.Entity);
            Renderer wolfEarLeft = Part(PrimitiveType.Cube, "EarLeft", wolf, new Vector3(-0.15f, 1.17f, 0.82f), new Vector3(0.12f, 0.22f, 0.1f), art.Entity);
            Renderer wolfEarRight = Part(PrimitiveType.Cube, "EarRight", wolf, new Vector3(0.15f, 1.17f, 0.82f), new Vector3(0.12f, 0.22f, 0.1f), art.Entity);
            Renderer wolfTail = Part(PrimitiveType.Cube, "Tail", wolf, new Vector3(0f, 0.82f, -0.85f), new Vector3(0.14f, 0.14f, 0.6f), art.Entity);
            wolfTail.transform.localRotation = Quaternion.Euler(-28f, 0f, 0f);
            Part(PrimitiveType.Cube, "Snout", wolf, new Vector3(0f, 0.8f, 1.22f), new Vector3(0.22f, 0.2f, 0.28f), art.Dark);
            Part(PrimitiveType.Cube, "LegFrontLeft", wolf, new Vector3(-0.2f, 0.2f, 0.42f), new Vector3(0.15f, 0.42f, 0.15f), art.Dark);
            Part(PrimitiveType.Cube, "LegFrontRight", wolf, new Vector3(0.2f, 0.2f, 0.42f), new Vector3(0.15f, 0.42f, 0.15f), art.Dark);
            Part(PrimitiveType.Cube, "LegBackLeft", wolf, new Vector3(-0.2f, 0.2f, -0.5f), new Vector3(0.15f, 0.42f, 0.15f), art.Dark);
            Part(PrimitiveType.Cube, "LegBackRight", wolf, new Vector3(0.2f, 0.2f, -0.5f), new Vector3(0.15f, 0.42f, 0.15f), art.Dark);
            Part(PrimitiveType.Cube, "EyeLeft", wolf, new Vector3(-0.13f, 0.95f, 1.14f), new Vector3(0.09f, 0.07f, 0.03f), art.Eye);
            Part(PrimitiveType.Cube, "EyeRight", wolf, new Vector3(0.13f, 0.95f, 1.14f), new Vector3(0.09f, 0.07f, 0.03f), art.Eye);

            Transform golem = new GameObject("Golem").transform;
            golem.SetParent(mobBody, false);
            Renderer golemLegLeft = Part(PrimitiveType.Cube, "LegLeft", golem, new Vector3(-0.36f, 0.45f, 0f), new Vector3(0.46f, 0.9f, 0.52f), art.Entity);
            Renderer golemLegRight = Part(PrimitiveType.Cube, "LegRight", golem, new Vector3(0.36f, 0.45f, 0f), new Vector3(0.46f, 0.9f, 0.52f), art.Entity);
            Renderer golemTorso = Part(PrimitiveType.Cube, "Torso", golem, new Vector3(0f, 1.45f, 0f), new Vector3(1.35f, 1.2f, 0.85f), art.Entity);
            Renderer golemShoulderLeft = Part(PrimitiveType.Sphere, "ShoulderLeft", golem, new Vector3(-0.88f, 1.95f, 0f), Vector3.one * 0.72f, art.Entity);
            Renderer golemShoulderRight = Part(PrimitiveType.Sphere, "ShoulderRight", golem, new Vector3(0.88f, 1.95f, 0f), Vector3.one * 0.72f, art.Entity);
            Renderer golemArmLeft = Part(PrimitiveType.Cube, "ArmLeft", golem, new Vector3(-0.98f, 1.15f, 0.12f), new Vector3(0.42f, 1.25f, 0.46f), art.Entity);
            Renderer golemArmRight = Part(PrimitiveType.Cube, "ArmRight", golem, new Vector3(0.98f, 1.15f, 0.12f), new Vector3(0.42f, 1.25f, 0.46f), art.Entity);
            Renderer golemHead = Part(PrimitiveType.Cube, "Head", golem, new Vector3(0f, 2.28f, 0.08f), new Vector3(0.56f, 0.46f, 0.5f), art.Entity);
            Part(PrimitiveType.Sphere, "Core", golem, new Vector3(0f, 1.5f, 0.4f), Vector3.one * 0.38f, art.Glow);
            Part(PrimitiveType.Cube, "EyeLeft", golem, new Vector3(-0.13f, 2.3f, 0.34f), new Vector3(0.1f, 0.08f, 0.03f), art.Eye);
            Part(PrimitiveType.Cube, "EyeRight", golem, new Vector3(0.13f, 2.3f, 0.34f), new Vector3(0.1f, 0.08f, 0.03f), art.Eye);
            golem.gameObject.SetActive(false);

            mobView.body = mobBody;
            mobView.skins = new[] { wolf.gameObject, golem.gameObject };
            mobView.tinted = new[]
            {
                wolfTorso, wolfChest, wolfHead, wolfEarLeft, wolfEarRight, wolfTail,
                golemLegLeft, golemLegRight, golemTorso, golemShoulderLeft, golemShoulderRight, golemArmLeft, golemArmRight, golemHead
            };
            mobView.selectionRing = RingPart("SelectionRing", mob.transform, 2.8f, art.TargetRing);

            PrefabContent content = new PrefabContent
            {
                Player = SavePrefab(player, "Player"),
                Mob = SavePrefab(mob, "Mob")
            };

            database.playerPrefab = content.Player;
            database.mobPrefab = content.Mob;
            EditorUtility.SetDirty(database);

            NetworkPrefabsList list = Asset<NetworkPrefabsList>(DataFolder, "NetworkPrefabs");
            SerializedObject serializedList = new SerializedObject(list);
            serializedList.FindProperty("List").ClearArray();
            serializedList.ApplyModifiedPropertiesWithoutUndo();
            list.Add(new NetworkPrefab { Prefab = content.Player.gameObject });
            list.Add(new NetworkPrefab { Prefab = content.Mob.gameObject });
            EditorUtility.SetDirty(list);
            content.List = list;
            return content;
        }

        private static NetworkObject SavePrefab(GameObject root, string prefabName)
        {
            string path = PrefabFolder + "/" + prefabName + ".prefab";
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            NetworkObject networkObject = saved.GetComponent<NetworkObject>();
            SerializedObject serialized = new SerializedObject(networkObject);
            Debug.Log("Prefab " + prefabName + " network hash: " + serialized.FindProperty("GlobalObjectIdHash").uintValue);
            return AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<NetworkObject>();
        }

        private static Renderer Part(PrimitiveType type, string partName, Transform parent, Vector3 localPosition, Vector3 localScale, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = partName;
            Object.DestroyImmediate(part.GetComponent<Collider>());
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPosition;
            part.transform.localScale = localScale;
            Renderer renderer = part.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            return renderer;
        }

        private static GameObject RingPart(string partName, Transform parent, float size, Material material)
        {
            Renderer renderer = Part(PrimitiveType.Quad, partName, parent, new Vector3(0f, 0.05f, 0f), new Vector3(size, size, 1f), material);
            renderer.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer.gameObject;
        }

        #endregion
    }
}
