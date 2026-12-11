using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MmoSlice.Demo
{
    public sealed class PlayerController : MonoBehaviour, IMoveInputSource
    {
        #region Inspector

        [Header("Targeting")]
        [SerializeField, Tooltip("Camera used to turn a mouse click into a point on the ground.")]
        internal Camera worldCamera;

        [SerializeField, Tooltip("A click selects the closest entity within this distance of the clicked point.")]
        internal float clickRadius = 1.8f;

        [SerializeField, Tooltip("Tab cycles through hostile entities within this distance.")]
        internal float tabRange = 30f;

        #endregion

        #region State

        private static readonly Key[] abilityKeys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4 };

        private readonly List<NetEntity> tabCandidates = new List<NetEntity>();
        private NetEntity player;
        private NetEntity target;
        private Vector2 overrideMove;
        private bool hasOverride;

        #endregion

        #region Events

        public event Action<NetEntity> TargetChanged;

        #endregion

        #region Properties

        public static PlayerController Instance { get; private set; }
        public static bool InputBlocked { get; set; }

        public NetEntity Player => player;
        public NetEntity Target => target;

        #endregion

        #region Unity Callbacks

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            InputBlocked = false;
        }

        private void Awake()
        {
            Instance = this;
        }

        private void OnEnable()
        {
            NetEntity.LocalPlayerChanged += HandleLocalPlayer;
            NetEntity.EntityDespawned += HandleDespawned;
        }

        private void OnDisable()
        {
            NetEntity.LocalPlayerChanged -= HandleLocalPlayer;
            NetEntity.EntityDespawned -= HandleDespawned;
        }

        private void Update()
        {
            if (player == null || !player.IsSpawned)
            {
                return;
            }

            if (target != null && (!target.IsSpawned || target.IsDead))
            {
                SetTarget(null);
            }

            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;

            if (InputBlocked || keyboard == null)
            {
                return;
            }

            if (keyboard.tabKey.wasPressedThisFrame)
            {
                CycleTarget();
            }

            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                SetTarget(null);
            }

            if (mouse != null && mouse.leftButton.wasPressedThisFrame && worldCamera != null)
            {
                ClickTarget(mouse.position.ReadValue());
            }

            for (int i = 0; i < abilityKeys.Length; i++)
            {
                if (keyboard[abilityKeys[i]].wasPressedThisFrame)
                {
                    UseAbility(i + 1);
                }
            }
        }

        #endregion

        #region Public API

        public Vector2 ReadMove()
        {
            if (hasOverride)
            {
                return overrideMove;
            }

            Keyboard keyboard = Keyboard.current;

            if (InputBlocked || keyboard == null)
            {
                return Vector2.zero;
            }

            Vector2 move = Vector2.zero;

            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) move.y += 1f;
            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) move.y -= 1f;
            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) move.x += 1f;
            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) move.x -= 1f;

            return move.sqrMagnitude > 1f ? move.normalized : move;
        }

        public void SetMoveOverride(Vector2 direction)
        {
            hasOverride = true;
            overrideMove = direction.sqrMagnitude > 1f ? direction.normalized : direction;
        }

        public void ClearMoveOverride()
        {
            hasOverride = false;
            overrideMove = Vector2.zero;
        }

        public void SetTarget(NetEntity entity)
        {
            if (target == entity)
            {
                return;
            }

            target = entity;

            if (player != null && player.IsSpawned)
            {
                player.RequestAutoAttack(entity != null && !entity.IsPlayer ? entity : null);
            }

            TargetChanged?.Invoke(entity);
        }

        public void UseAbility(int slot)
        {
            if (player == null || !player.IsSpawned || player.GetAbility(slot) == null)
            {
                return;
            }

            player.RequestCast(slot, target);
        }

        public void CycleTarget()
        {
            if (player == null)
            {
                return;
            }

            Vector2 origin = player.Position;
            tabCandidates.Clear();

            for (int i = 0; i < NetEntity.All.Count; i++)
            {
                NetEntity candidate = NetEntity.All[i];

                if (!candidate.IsPlayer && candidate.IsAlive && (candidate.Position - origin).magnitude <= tabRange)
                {
                    tabCandidates.Add(candidate);
                }
            }

            if (tabCandidates.Count == 0)
            {
                return;
            }

            tabCandidates.Sort((a, b) => (a.Position - origin).sqrMagnitude.CompareTo((b.Position - origin).sqrMagnitude));
            int current = tabCandidates.IndexOf(target);
            SetTarget(tabCandidates[(current + 1) % tabCandidates.Count]);
        }

        #endregion

        #region Private Methods

        private void HandleLocalPlayer(NetEntity entity)
        {
            player = entity;
            target = null;
            TargetChanged?.Invoke(null);

            if (entity != null && entity.InputSource == null)
            {
                entity.InputSource = this;
            }
        }

        private void HandleDespawned(NetEntity entity)
        {
            if (entity == target)
            {
                SetTarget(null);
            }
        }

        private void ClickTarget(Vector2 screenPoint)
        {
            Ray ray = worldCamera.ScreenPointToRay(screenPoint);

            if (Mathf.Abs(ray.direction.y) < 0.0001f)
            {
                return;
            }

            float distance = -ray.origin.y / ray.direction.y;

            if (distance <= 0f)
            {
                return;
            }

            Vector2 point = MoveState.ToPlanar(ray.origin + ray.direction * distance);
            NetEntity best = null;
            float bestDistance = clickRadius;

            for (int i = 0; i < NetEntity.All.Count; i++)
            {
                NetEntity candidate = NetEntity.All[i];

                if (candidate == player)
                {
                    continue;
                }

                float offset = (candidate.Position - point).magnitude;

                if (offset < bestDistance)
                {
                    bestDistance = offset;
                    best = candidate;
                }
            }

            if (best != null)
            {
                SetTarget(best);
            }
        }

        #endregion
    }
}
