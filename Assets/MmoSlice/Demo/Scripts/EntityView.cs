using UnityEngine;

namespace MmoSlice.Demo
{
    [RequireComponent(typeof(NetEntity))]
    public sealed class EntityView : MonoBehaviour
    {
        #region Inspector

        [Header("Parts")]
        [SerializeField, Tooltip("Child that is scaled, tipped over on death and nudged on attacks.")]
        internal Transform body;

        [SerializeField, Tooltip("Renderers tinted with the class or mob colour.")]
        internal Renderer[] tinted = new Renderer[0];

        [SerializeField, Tooltip("Optional looks for mobs, one per mob definition index. Only the matching one stays active.")]
        internal GameObject[] skins = new GameObject[0];

        [SerializeField, Tooltip("Ring shown under the entity while it is the local player's target.")]
        internal GameObject selectionRing;

        [SerializeField, Tooltip("Ring shown under the local player.")]
        internal GameObject ownerRing;

        [Header("Feedback")]
        [SerializeField, Tooltip("Seconds a hit flash lasts.")]
        internal float flashSeconds = 0.14f;

        [SerializeField, Tooltip("How far the body lunges forward when attacking.")]
        internal float lungeDistance = 0.45f;

        #endregion

        #region State

        private static readonly int baseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int emissionColorId = Shader.PropertyToID("_EmissionColor");

        private NetEntity entity;
        private MaterialPropertyBlock block;
        private Color baseColor = Color.white;
        private Vector3 bodyScale = Vector3.one;
        private float flashTimer;
        private float lungeTimer;
        private float deathBlend;
        private bool applied;

        #endregion

        #region Unity Callbacks

        private void Awake()
        {
            entity = GetComponent<NetEntity>();
            block = new MaterialPropertyBlock();

            if (Application.isBatchMode)
            {
                enabled = false;
            }
        }

        private void OnEnable()
        {
            NetEntity.CombatEvent += HandleCombatEvent;
            NetEntity.AbilityUsed += HandleAbilityUsed;
            applied = false;
            deathBlend = 0f;
        }

        private void OnDisable()
        {
            NetEntity.CombatEvent -= HandleCombatEvent;
            NetEntity.AbilityUsed -= HandleAbilityUsed;
        }

        private void Update()
        {
            if (!entity.IsSpawned)
            {
                return;
            }

            if (!applied)
            {
                ApplyDefinition();
            }

            PlayerController controller = PlayerController.Instance;
            bool selected = controller != null && controller.Target == entity;

            if (selectionRing != null && selectionRing.activeSelf != selected)
            {
                selectionRing.SetActive(selected);
            }

            flashTimer = Mathf.Max(0f, flashTimer - Time.deltaTime);
            lungeTimer = Mathf.Max(0f, lungeTimer - Time.deltaTime);
            deathBlend = Mathf.MoveTowards(deathBlend, entity.IsDead ? 1f : 0f, Time.deltaTime * 4f);

            if (body != null)
            {
                float lunge = Mathf.Sin(Mathf.Clamp01(lungeTimer / 0.18f) * Mathf.PI) * lungeDistance;
                body.localPosition = new Vector3(0f, 0f, lunge);
                body.localRotation = Quaternion.Euler(deathBlend * 88f, 0f, 0f);
                body.localScale = bodyScale * Mathf.Lerp(1f, 0.85f, deathBlend);
            }

            float flash = flashSeconds > 0f ? flashTimer / flashSeconds : 0f;
            Color shown = Color.Lerp(baseColor, baseColor * 0.35f, deathBlend);
            block.SetColor(baseColorId, Color.Lerp(shown, Color.white, flash * 0.7f));
            block.SetColor(emissionColorId, Color.white * (flash * 1.5f));

            for (int i = 0; i < tinted.Length; i++)
            {
                if (tinted[i] != null)
                {
                    tinted[i].SetPropertyBlock(block);
                }
            }
        }

        #endregion

        #region Private Methods

        private void ApplyDefinition()
        {
            applied = true;
            baseColor = entity.BodyColor;
            MobDefinition mob = entity.Mob;
            bodyScale = mob != null ? mob.BodyScale : Vector3.one;

            for (int i = 0; i < skins.Length; i++)
            {
                if (skins[i] != null)
                {
                    skins[i].SetActive(mob != null && i == entity.DefinitionIndex);
                }
            }

            if (ownerRing != null)
            {
                ownerRing.SetActive(entity == NetEntity.LocalPlayer);
            }

            if (selectionRing != null)
            {
                selectionRing.SetActive(false);
            }
        }

        private void HandleCombatEvent(NetEntity victim, ulong sourceId, float amount, bool critical, bool heal)
        {
            if (victim == entity && !heal)
            {
                flashTimer = flashSeconds;
            }
        }

        private void HandleAbilityUsed(NetEntity caster, int slot, ulong targetId)
        {
            if (caster == entity)
            {
                lungeTimer = 0.18f;
            }
        }

        #endregion
    }
}
