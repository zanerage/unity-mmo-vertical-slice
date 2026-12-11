using System;
using Unity.Netcode;
using UnityEngine;

namespace MmoSlice
{
    public sealed partial class NetEntity
    {
        #region State

        private const byte FlagCritical = 1;
        private const byte FlagHeal = 2;
        private const float RestingDelay = 5f;
        private const float RestingMultiplier = 4f;

        private static IRandomSource combatRandom = new SeededRandomSource();

        private CooldownTracker cooldowns;
        private ulong autoTargetId;
        private double lastCombatTime = -100d;

        #endregion

        #region Events

        internal static event Action<NetEntity, NetEntity> ServerDamaged;
        internal static event Action<NetEntity, NetEntity> ServerDied;

        #endregion

        #region Properties

        internal static IRandomSource CombatRandom
        {
            get => combatRandom;
            set => combatRandom = value ?? new SeededRandomSource();
        }

        public ulong AutoTargetId => autoTargetId;
        public int AbilitySlots => cooldowns != null ? cooldowns.Slots : 0;

        #endregion

        #region Public API

        public AbilityDefinition GetAbility(int slot)
        {
            ClassDefinition definition = Class;
            return definition != null ? definition.GetAbility(slot) : null;
        }

        public float CooldownRemaining(int slot)
        {
            AbilityDefinition ability = GetAbility(slot);

            if (ability == null || cooldowns == null)
            {
                return 0f;
            }

            return cooldowns.Remaining(slot, Time.timeAsDouble, ability.TriggersGlobalCooldown);
        }

        public void RequestCast(int slot, NetEntity target)
        {
            if (IsOwner && IsSpawned)
            {
                RequestCastRpc((byte)slot, target != null ? target.Id : 0);
            }
        }

        public void RequestAutoAttack(NetEntity target)
        {
            if (IsOwner && IsSpawned)
            {
                SetAutoAttackRpc(target != null ? target.Id : 0);
            }
        }

        internal CastError ServerTryCast(int slot, NetEntity target)
        {
            AbilityDefinition ability = GetAbility(slot);
            double now = Time.timeAsDouble;
            CombatantInfo self = Info();
            CombatantInfo other = target != null ? target.Info() : default;
            CastError error = CombatRules.Validate(ability, slot, self, target != null, other, cooldowns, now, database.Zone.Collision, Settings.RangeTolerance);

            if (error != CastError.None)
            {
                return error;
            }

            mana.Value = Mathf.Max(0f, mana.Value - ability.ManaCost);
            cooldowns.Start(slot, now, ability.Cooldown, ability.TriggersGlobalCooldown ? Settings.GlobalCooldown : 0f);
            lastCombatTime = now;

            switch (ability.Kind)
            {
                case AbilityKind.Damage:
                    target.ServerApplyDamage(this, CombatRules.RollAmount(ability.MinAmount, ability.MaxAmount, Level, combatRandom, out bool critical), critical);
                    break;
                case AbilityKind.AreaDamage:
                    ServerAreaDamage(ability);
                    break;
                case AbilityKind.HealSelf:
                    ServerHeal(CombatRules.RollAmount(ability.MinAmount, ability.MaxAmount, Level, combatRandom, out _));
                    break;
            }

            AbilityFxRpc((byte)slot, target != null ? target.Id : 0);
            return CastError.None;
        }

        internal void ServerMobAttack(NetEntity target)
        {
            MobDefinition mob = Mob;

            if (mob == null || target == null || IsDead || target.IsDead)
            {
                return;
            }

            float amount = CombatRules.RollAmount(mob.MinDamage, mob.MaxDamage, mob.Level, combatRandom, out bool critical);
            target.ServerApplyDamage(this, amount, critical);
            AbilityFxRpc(0, target.Id);
        }

        internal void ServerApplyDamage(NetEntity source, float amount, bool critical)
        {
            if (IsDead || amount <= 0f)
            {
                return;
            }

            lastCombatTime = Time.timeAsDouble;
            health.Value = Mathf.Max(0f, health.Value - amount);
            CombatEventRpc(source != null ? source.Id : 0, amount, critical ? FlagCritical : (byte)0);
            ServerDamaged?.Invoke(this, source);

            if (health.Value <= 0f)
            {
                dead.Value = true;
                autoTargetId = 0;
                serverDirection = Vector2.zero;
                ServerDied?.Invoke(this, source);
            }
        }

        internal void ServerHeal(float amount)
        {
            if (IsDead || amount <= 0f)
            {
                return;
            }

            health.Value = Mathf.Min(maxHealth.Value, health.Value + amount);
            CombatEventRpc(Id, amount, FlagHeal);
        }

        internal void ServerRestoreFull()
        {
            if (health.Value < maxHealth.Value)
            {
                health.Value = maxHealth.Value;
            }
        }

        internal void ServerCombatTick(bool regenTick)
        {
            if (IsDead || !IsPlayer)
            {
                return;
            }

            double now = Time.timeAsDouble;

            if (autoTargetId != 0)
            {
                NetEntity target = Find(autoTargetId);

                if (target == null || target.IsDead)
                {
                    autoTargetId = 0;
                }
                else if (cooldowns.IsReady(0, now, false))
                {
                    ServerTryCast(0, target);
                }
            }

            if (!regenTick)
            {
                return;
            }

            ClassDefinition definition = Class;
            float multiplier = now - lastCombatTime > RestingDelay ? RestingMultiplier : 1f;

            if (health.Value < maxHealth.Value)
            {
                health.Value = Mathf.Min(maxHealth.Value, health.Value + definition.HealthRegen * multiplier);
            }

            if (mana.Value < maxMana.Value)
            {
                mana.Value = Mathf.Min(maxMana.Value, mana.Value + definition.ManaRegen * multiplier);
            }
        }

        internal void ServerResetCombat()
        {
            autoTargetId = 0;
            cooldowns.Reset();
        }

        #endregion

        #region Private Methods

        private void InitializeCombat()
        {
            ClassDefinition definition = Class;
            cooldowns = new CooldownTracker(definition != null ? definition.AbilityCount + 1 : 1);
            autoTargetId = 0;
        }

        private CombatantInfo Info()
        {
            return new CombatantInfo { Position = Position, Alive = IsAlive, IsPlayer = IsPlayer, Mana = mana.Value };
        }

        private void ServerAreaDamage(AbilityDefinition ability)
        {
            Vector2 center = Position;
            float reach = ability.Radius + Settings.RangeTolerance;

            for (int i = all.Count - 1; i >= 0; i--)
            {
                NetEntity other = all[i];

                if (other == this || other.IsDead || other.IsPlayer == IsPlayer || (other.Position - center).magnitude > reach)
                {
                    continue;
                }

                other.ServerApplyDamage(this, CombatRules.RollAmount(ability.MinAmount, ability.MaxAmount, Level, combatRandom, out bool critical), critical);
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void RequestCastRpc(byte slot, ulong targetId)
        {
            if (slot == 0 || !IsPlayer)
            {
                return;
            }

            CastError error = ServerTryCast(slot, Find(targetId));
            CastResultRpc(slot, (byte)error);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void SetAutoAttackRpc(ulong targetId)
        {
            autoTargetId = targetId;
        }

        [Rpc(SendTo.Owner)]
        private void CastResultRpc(byte slot, byte error)
        {
            CastError result = (CastError)error;

            if (result != CastError.None)
            {
                CastFailed?.Invoke(result);
                return;
            }

            if (IsServer)
            {
                return;
            }

            AbilityDefinition ability = GetAbility(slot);

            if (ability != null)
            {
                cooldowns.Start(slot, Time.timeAsDouble, ability.Cooldown, ability.TriggersGlobalCooldown ? Settings.GlobalCooldown : 0f);
            }
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void CombatEventRpc(ulong sourceId, float amount, byte flags)
        {
            CombatEvent?.Invoke(this, sourceId, amount, (flags & FlagCritical) != 0, (flags & FlagHeal) != 0);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void AbilityFxRpc(byte slot, ulong targetId)
        {
            NetEntity target = Find(targetId);

            if (target != null && target != this)
            {
                FaceToward(target.Position);
            }

            AbilityUsed?.Invoke(this, slot, targetId);
        }

        #endregion
    }
}
