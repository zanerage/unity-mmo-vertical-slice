using System.Collections.Generic;
using UnityEngine;

namespace MmoSlice.Demo
{
    public sealed class WorldFx : MonoBehaviour
    {
        #region Inspector

        [Header("Materials")]
        [SerializeField, Tooltip("Additive material used for ranged attack beams.")]
        internal Material beamMaterial;

        [SerializeField, Tooltip("Additive ring material used for area abilities and heals.")]
        internal Material ringMaterial;

        [Header("Timing")]
        [SerializeField, Tooltip("Seconds a beam stays visible.")]
        internal float beamSeconds = 0.18f;

        [SerializeField, Tooltip("Seconds a ring takes to expand and fade.")]
        internal float ringSeconds = 0.45f;

        [Header("Debug")]
        [SerializeField, Tooltip("Marker placed at the last position the server confirmed for the local player.")]
        internal Transform serverGhost;

        #endregion

        #region State

        private sealed class Beam
        {
            public LineRenderer Line;
            public float Life;
            public Color Color;
        }

        private sealed class Ring
        {
            public Transform Transform;
            public Renderer Renderer;
            public float Life;
            public float Radius;
            public Color Color;
        }

        private static readonly int baseColorId = Shader.PropertyToID("_BaseColor");

        private readonly List<Beam> beams = new List<Beam>();
        private readonly List<Ring> rings = new List<Ring>();
        private MaterialPropertyBlock block;

        #endregion

        #region Properties

        public static bool ShowServerGhost { get; set; }

        #endregion

        #region Unity Callbacks

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ShowServerGhost = false;
        }

        private void Awake()
        {
            block = new MaterialPropertyBlock();

            if (Application.isBatchMode)
            {
                enabled = false;
            }
        }

        private void OnEnable()
        {
            NetEntity.AbilityUsed += HandleAbilityUsed;
        }

        private void OnDisable()
        {
            NetEntity.AbilityUsed -= HandleAbilityUsed;
        }

        private void Update()
        {
            for (int i = 0; i < beams.Count; i++)
            {
                Beam beam = beams[i];

                if (beam.Life <= 0f)
                {
                    continue;
                }

                beam.Life -= Time.deltaTime;
                float alpha = Mathf.Clamp01(beam.Life / beamSeconds);
                Color color = beam.Color * alpha;
                beam.Line.startColor = color;
                beam.Line.endColor = color;
                beam.Line.widthMultiplier = 0.08f + 0.22f * alpha;

                if (beam.Life <= 0f)
                {
                    beam.Line.enabled = false;
                }
            }

            for (int i = 0; i < rings.Count; i++)
            {
                Ring ring = rings[i];

                if (ring.Life <= 0f)
                {
                    continue;
                }

                ring.Life -= Time.deltaTime;
                float progress = 1f - Mathf.Clamp01(ring.Life / ringSeconds);
                float size = Mathf.Lerp(0.4f, ring.Radius * 2f, 1f - (1f - progress) * (1f - progress));
                ring.Transform.localScale = new Vector3(size, size, 1f);
                block.SetColor(baseColorId, ring.Color * (1f - progress));
                ring.Renderer.SetPropertyBlock(block);

                if (ring.Life <= 0f)
                {
                    ring.Renderer.enabled = false;
                }
            }

            UpdateGhost();
        }

        #endregion

        #region Private Methods

        private void HandleAbilityUsed(NetEntity caster, int slot, ulong targetId)
        {
            if (caster == null)
            {
                return;
            }

            AbilityDefinition ability = caster.GetAbility(slot);
            NetEntity target = NetEntity.Find(targetId);
            Vector3 origin = caster.transform.position + Vector3.up * 1.1f;

            if (ability == null)
            {
                return;
            }

            switch (ability.Kind)
            {
                case AbilityKind.Damage:
                    if (target != null && ability.Range > 5f)
                    {
                        SpawnBeam(origin, target.transform.position + Vector3.up, ability.Color);
                    }

                    break;
                case AbilityKind.AreaDamage:
                    SpawnRing(caster.transform.position, ability.Radius, ability.Color);
                    break;
                case AbilityKind.HealSelf:
                    SpawnRing(caster.transform.position, 1.6f, ability.Color);
                    break;
            }
        }

        private void SpawnBeam(Vector3 from, Vector3 to, Color color)
        {
            Beam beam = null;

            for (int i = 0; i < beams.Count; i++)
            {
                if (beams[i].Life <= 0f)
                {
                    beam = beams[i];
                    break;
                }
            }

            if (beam == null)
            {
                GameObject instance = new GameObject("Beam");
                instance.transform.SetParent(transform, false);
                LineRenderer line = instance.AddComponent<LineRenderer>();
                line.sharedMaterial = beamMaterial;
                line.positionCount = 2;
                line.useWorldSpace = true;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.numCapVertices = 4;
                beam = new Beam { Line = line };
                beams.Add(beam);
            }

            beam.Line.enabled = true;
            beam.Line.SetPosition(0, from);
            beam.Line.SetPosition(1, to);
            beam.Life = beamSeconds;
            beam.Color = color * 2f;
        }

        private void SpawnRing(Vector3 position, float radius, Color color)
        {
            Ring ring = null;

            for (int i = 0; i < rings.Count; i++)
            {
                if (rings[i].Life <= 0f)
                {
                    ring = rings[i];
                    break;
                }
            }

            if (ring == null)
            {
                GameObject instance = GameObject.CreatePrimitive(PrimitiveType.Quad);
                instance.name = "Ring";
                Destroy(instance.GetComponent<Collider>());
                instance.transform.SetParent(transform, false);
                instance.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                Renderer ringRenderer = instance.GetComponent<Renderer>();
                ringRenderer.sharedMaterial = ringMaterial;
                ringRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                ringRenderer.receiveShadows = false;
                ring = new Ring { Transform = instance.transform, Renderer = ringRenderer };
                rings.Add(ring);
            }

            ring.Renderer.enabled = true;
            ring.Transform.position = position + Vector3.up * 0.06f;
            ring.Life = ringSeconds;
            ring.Radius = radius;
            ring.Color = color * 1.6f;
        }

        private void UpdateGhost()
        {
            if (serverGhost == null)
            {
                return;
            }

            NetEntity player = NetEntity.LocalPlayer;
            bool visible = ShowServerGhost && player != null && player.IsPredicted;

            if (serverGhost.gameObject.activeSelf != visible)
            {
                serverGhost.gameObject.SetActive(visible);
            }

            if (visible)
            {
                Vector2 position = player.AuthoritativePosition;
                serverGhost.position = new Vector3(position.x, 0.05f, position.y);
            }
        }

        #endregion
    }
}
