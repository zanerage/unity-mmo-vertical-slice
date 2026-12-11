using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace MmoSlice
{
    public sealed partial class GameServer
    {
        #region State

        private readonly List<PlayerSession> rewardScratch = new List<PlayerSession>();

        #endregion

        #region Public API

        internal void HandleChat(ulong clientId, ChatChannel channel, string targetName, string text)
        {
            if (!sessions.TryGetValue(clientId, out PlayerSession sender))
            {
                return;
            }

            if (!chatLimiter.TryConsume(clientId, Time.timeAsDouble))
            {
                Tell(sender, "You are sending messages too quickly.");
                return;
            }

            if (!ChatRules.TrySanitize(text, settings.ChatMaxLength, out string clean))
            {
                return;
            }

            string senderName = sender.Data.name;

            switch (channel)
            {
                case ChatChannel.Say:
                    for (int i = 0; i < sessionList.Count; i++)
                    {
                        sessionList[i].Link.ServerDeliver(ChatChannel.Say, senderName, clean);
                    }

                    break;
                case ChatChannel.Whisper:
                    PlayerSession target = FindSessionByName(targetName);

                    if (target == null)
                    {
                        Tell(sender, "No player named " + SafeName(targetName) + " is online.");
                        return;
                    }

                    target.Link.ServerDeliver(ChatChannel.Whisper, senderName, clean);
                    sender.Link.ServerDeliver(ChatChannel.Whisper, "To " + target.Data.name, clean);
                    break;
                case ChatChannel.Party:
                    Party party = parties.GetParty(clientId);

                    if (party == null)
                    {
                        Tell(sender, PartyManager.Describe(PartyResult.NotInParty));
                        return;
                    }

                    for (int i = 0; i < party.Members.Count; i++)
                    {
                        if (sessions.TryGetValue(party.Members[i], out PlayerSession member))
                        {
                            member.Link.ServerDeliver(ChatChannel.Party, senderName, clean);
                        }
                    }

                    break;
            }
        }

        internal void HandlePartyCommand(ulong clientId, ChatCommandKind kind, string targetName)
        {
            if (!sessions.TryGetValue(clientId, out PlayerSession sender))
            {
                return;
            }

            double now = Time.timeAsDouble;
            string senderName = sender.Data.name;
            PlayerSession target = null;

            if (kind == ChatCommandKind.Invite || kind == ChatCommandKind.Kick || kind == ChatCommandKind.Promote)
            {
                target = FindSessionByName(targetName);

                if (target == null)
                {
                    Tell(sender, PartyManager.Describe(PartyResult.TargetNotFound));
                    return;
                }
            }

            PartyResult result;

            switch (kind)
            {
                case ChatCommandKind.Invite:
                    result = parties.Invite(clientId, target.ClientId, now);

                    if (result == PartyResult.Ok)
                    {
                        target.Link.ServerSendInvite(senderName);
                        Tell(target, senderName + " invites you to a party. Type /accept or /decline.");
                        Tell(sender, "You invited " + target.Data.name + " to your party.");
                    }

                    break;
                case ChatCommandKind.Accept:
                    result = parties.Accept(clientId, now);

                    if (result == PartyResult.Ok)
                    {
                        TellParty(parties.GetParty(clientId), senderName + " joined the party.");
                    }

                    break;
                case ChatCommandKind.Decline:
                    result = parties.Decline(clientId, out ulong inviter);

                    if (result == PartyResult.Ok && sessions.TryGetValue(inviter, out PlayerSession inviterSession))
                    {
                        Tell(inviterSession, senderName + " declined your invite.");
                    }

                    break;
                case ChatCommandKind.Leave:
                    Party leaving = parties.GetParty(clientId);
                    result = parties.Leave(clientId);

                    if (result == PartyResult.Ok)
                    {
                        TellParty(leaving, senderName + " left the party.");
                    }

                    break;
                case ChatCommandKind.Kick:
                    Party kicking = parties.GetParty(clientId);
                    result = parties.Kick(clientId, target.ClientId);

                    if (result == PartyResult.Ok)
                    {
                        Tell(target, "You were removed from the party.");
                        TellParty(kicking, target.Data.name + " was removed from the party.");
                    }

                    break;
                case ChatCommandKind.Promote:
                    result = parties.Promote(clientId, target.ClientId);

                    if (result == PartyResult.Ok)
                    {
                        TellParty(parties.GetParty(clientId), target.Data.name + " is now the party leader.");
                    }

                    break;
                default:
                    return;
            }

            if (result != PartyResult.Ok)
            {
                Tell(sender, PartyManager.Describe(result));
            }
        }

        #endregion

        #region Private Methods

        private void BuildMobSlots()
        {
            mobSlots.Clear();
            slotByEntity.Clear();
            MobCamp[] camps = zone.Camps;

            for (int c = 0; c < camps.Length; c++)
            {
                int index = database.MobIndex(camps[c].mob);

                if (index < 0)
                {
                    continue;
                }

                for (int i = 0; i < camps[c].count; i++)
                {
                    mobSlots.Add(new MobSlot
                    {
                        Definition = camps[c].mob,
                        DefinitionIndex = index,
                        CampCenter = camps[c].center,
                        CampRadius = camps[c].radius
                    });
                }
            }
        }

        private void SpawnMob(MobSlot slot)
        {
            float angle = random.Range(0f, Mathf.PI * 2f);
            Vector2 home = slot.CampCenter + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (Mathf.Sqrt(random.Value) * slot.CampRadius);
            home = zone.Collision.Resolve(home, settings.EntityRadius);

            NetworkObject instance = Instantiate(database.MobPrefab, new Vector3(home.x, 0f, home.y), Quaternion.Euler(0f, random.Range(0f, 360f), 0f));
            NetEntity entity = instance.GetComponent<NetEntity>();
            MobDefinition definition = slot.Definition;

            entity.ServerPrepare(EntityKind.Mob, slot.DefinitionIndex, definition.DisplayName, definition.Level, -1f, -1f);
            instance.SpawnWithObservers = false;
            instance.Spawn(true);
            grid.SetEntity(instance.NetworkObjectId, home);
            interestDirty = true;

            slot.Entity = entity;
            slot.TargetId = 0;
            slot.Brain = new MobBrain(home, definition.AttackRange, definition.LeashRadius, definition.AttackInterval, MobWanderRadius, random);
            slotByEntity[entity] = slot;
        }

        private void TickMob(MobSlot slot, double now)
        {
            NetEntity entity = slot.Entity;

            if (entity == null)
            {
                if (now >= slot.RespawnAt)
                {
                    SpawnMob(slot);
                }

                return;
            }

            if (entity.IsDead)
            {
                if (now >= slot.DespawnAt)
                {
                    slotByEntity.Remove(entity);
                    slot.Entity = null;
                    slot.Brain = null;
                    entity.NetworkObject.Despawn(true);
                }

                return;
            }

            NetEntity target = slot.TargetId != 0 ? NetEntity.Find(slot.TargetId) : null;

            if (target == null && slot.Brain.State == MobState.Idle)
            {
                target = FindAggroTarget(slot, entity.Position);
                slot.TargetId = target != null ? target.Id : 0;
            }

            MobSenses senses = new MobSenses
            {
                Position = entity.Position,
                Alive = true,
                HasTarget = target != null,
                TargetAlive = target != null && target.IsAlive,
                TargetPosition = target != null ? target.Position : Vector2.zero
            };

            MobDecision decision = slot.Brain.Tick(senses, settings.TickDelta);

            if (decision.DropTarget)
            {
                slot.TargetId = 0;
            }

            if (decision.Heal)
            {
                entity.ServerRestoreFull();
            }

            if (decision.Attack && target != null)
            {
                entity.ServerMobAttack(target);
            }

            entity.ServerSetDirection(decision.Move);
            entity.ServerTick();
        }

        private NetEntity FindAggroTarget(MobSlot slot, Vector2 position)
        {
            float best = slot.Definition.AggroRadius;
            NetEntity closest = null;

            for (int i = 0; i < sessionList.Count; i++)
            {
                NetEntity candidate = sessionList[i].Entity;

                if (candidate == null || !candidate.IsSpawned || candidate.IsDead)
                {
                    continue;
                }

                float distance = (candidate.Position - position).magnitude;

                if (distance < best)
                {
                    best = distance;
                    closest = candidate;
                }
            }

            return closest;
        }

        private void HandleDamaged(NetEntity victim, NetEntity source)
        {
            if (source == null || victim.IsPlayer || !source.IsPlayer)
            {
                return;
            }

            if (slotByEntity.TryGetValue(victim, out MobSlot slot) && slot.TargetId == 0 && slot.Brain.State != MobState.Returning)
            {
                slot.TargetId = source.Id;
            }
        }

        private void HandleDied(NetEntity victim, NetEntity killer)
        {
            double now = Time.timeAsDouble;

            if (victim.IsPlayer)
            {
                if (sessions.TryGetValue(victim.OwnerClientId, out PlayerSession session))
                {
                    session.RespawnAt = now + settings.PlayerRespawnSeconds;
                    string by = killer != null ? " by " + killer.Name : string.Empty;
                    Tell(session, "You were slain" + by + ". Returning to town in " + Mathf.RoundToInt(settings.PlayerRespawnSeconds) + " seconds.");
                }

                return;
            }

            if (!slotByEntity.TryGetValue(victim, out MobSlot slot))
            {
                return;
            }

            slot.TargetId = 0;
            slot.DespawnAt = now + settings.CorpseSeconds;
            slot.RespawnAt = slot.DespawnAt + slot.Definition.RespawnSeconds;

            if (killer != null && killer.IsPlayer && sessions.TryGetValue(killer.OwnerClientId, out PlayerSession killerSession))
            {
                Reward(killerSession, slot.Definition, victim.Position);
            }
        }

        private void Reward(PlayerSession killer, MobDefinition mob, Vector2 position)
        {
            rewardScratch.Clear();
            rewardScratch.Add(killer);
            Party party = parties.GetParty(killer.ClientId);

            if (party != null)
            {
                for (int i = 0; i < party.Members.Count; i++)
                {
                    if (party.Members[i] == killer.ClientId || !sessions.TryGetValue(party.Members[i], out PlayerSession member))
                    {
                        continue;
                    }

                    if (member.Entity != null && member.Entity.IsAlive && (member.Entity.Position - position).magnitude <= settings.PartyShareRange)
                    {
                        rewardScratch.Add(member);
                    }
                }
            }

            int totalGold = Mathf.RoundToInt(random.Range(mob.MinGold, mob.MaxGold));
            int goldEach = Mathf.Max(1, totalGold / rewardScratch.Count);

            for (int i = 0; i < rewardScratch.Count; i++)
            {
                PlayerSession member = rewardScratch[i];
                int baseExperience = ExperienceCurve.MobReward(mob.Experience, mob.Level, member.Data.level);
                int share = baseExperience > 0 ? ExperienceCurve.PartyShare(baseExperience, rewardScratch.Count, settings.PartyBonusPerMember) : 0;
                Grant(member, share, goldEach, mob.DisplayName);
            }
        }

        private void Grant(PlayerSession session, int experience, int gold, string source)
        {
            CharacterData data = session.Data;
            int levels = ExperienceCurve.Apply(ref data.level, ref data.experience, experience, settings.MaxLevel);
            data.gold += gold;
            session.Link.ServerSetProgress(data.experience, data.gold);
            Tell(session, source + " dies. You gain " + experience + " experience and " + gold + " gold.");

            if (levels > 0)
            {
                session.Entity.ServerSetLevel(data.level);
                Tell(session, "You reached level " + data.level + "!");
                Save(session);
            }
        }

        private PlayerSession FindSessionByName(string characterName)
        {
            if (string.IsNullOrEmpty(characterName))
            {
                return null;
            }

            for (int i = 0; i < sessionList.Count; i++)
            {
                if (string.Equals(sessionList[i].Data.name, characterName, System.StringComparison.OrdinalIgnoreCase))
                {
                    return sessionList[i];
                }
            }

            return null;
        }

        private static string SafeName(string value)
        {
            return ChatRules.TrySanitize(value, 24, out string clean) ? clean : "that";
        }

        private static void Tell(PlayerSession session, string text)
        {
            if (session.Link != null && session.Link.IsSpawned)
            {
                session.Link.ServerDeliver(ChatChannel.System, string.Empty, text);
            }
        }

        private void TellParty(Party party, string text)
        {
            if (party == null)
            {
                return;
            }

            for (int i = 0; i < party.Members.Count; i++)
            {
                if (sessions.TryGetValue(party.Members[i], out PlayerSession member))
                {
                    Tell(member, text);
                }
            }
        }

        private void SendPartyState(Party party)
        {
            PartyMemberInfo[] members = new PartyMemberInfo[party.Members.Count];

            for (int i = 0; i < members.Length; i++)
            {
                if (!sessions.TryGetValue(party.Members[i], out PlayerSession session) || session.Entity == null || !session.Entity.IsSpawned)
                {
                    continue;
                }

                NetEntity entity = session.Entity;

                members[i] = new PartyMemberInfo
                {
                    EntityId = entity.Id,
                    Name = new FixedString32Bytes(session.Data.name),
                    Level = entity.Level,
                    HealthFraction = entity.HealthFraction,
                    ManaFraction = entity.ManaFraction,
                    Dead = entity.IsDead,
                    Leader = party.Leader == party.Members[i],
                    ClassIndex = (byte)entity.DefinitionIndex
                };
            }

            for (int i = 0; i < party.Members.Count; i++)
            {
                if (sessions.TryGetValue(party.Members[i], out PlayerSession session) && session.Link.IsSpawned)
                {
                    session.Link.ServerSendParty(members);
                }
            }
        }

        private void HandlePartyMemberRemoved(ulong clientId)
        {
            if (sessions.TryGetValue(clientId, out PlayerSession session) && session.Link != null && session.Link.IsSpawned)
            {
                session.Link.ServerSendParty(null);
            }
        }

        private void RefreshParties()
        {
            if (parties.PartyCount == 0)
            {
                return;
            }

            scratchIds.Clear();

            for (int i = 0; i < sessionList.Count; i++)
            {
                Party party = parties.GetParty(sessionList[i].ClientId);

                if (party != null && party.Leader == sessionList[i].ClientId)
                {
                    SendPartyState(party);
                }
            }
        }

        #endregion
    }
}
