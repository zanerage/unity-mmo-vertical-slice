using System;
using System.Collections.Generic;

namespace MmoSlice
{
    public enum PartyResult : byte
    {
        Ok,
        TargetNotFound,
        CannotTargetSelf,
        NotLeader,
        PartyFull,
        TargetInParty,
        TargetHasInvite,
        NoInvite,
        InviteExpired,
        NotInParty,
        NotInSameParty
    }

    public sealed class Party
    {
        #region State

        internal readonly List<ulong> members = new List<ulong>();

        #endregion

        #region Properties

        public int Id { get; internal set; }
        public ulong Leader { get; internal set; }
        public IReadOnlyList<ulong> Members => members;

        #endregion
    }

    public sealed class PartyManager
    {
        #region State

        private struct PendingInvite
        {
            public ulong From;
            public double ExpiresAt;
        }

        private readonly Dictionary<ulong, Party> partyByMember = new Dictionary<ulong, Party>();
        private readonly Dictionary<ulong, PendingInvite> invites = new Dictionary<ulong, PendingInvite>();
        private readonly int maxSize;
        private readonly float inviteSeconds;
        private int nextPartyId = 1;

        #endregion

        #region Events

        public event Action<Party> PartyChanged;
        public event Action<ulong> MemberRemoved;

        #endregion

        #region Properties

        public int PartyCount { get; private set; }

        #endregion

        #region Public API

        public PartyManager(int maxSize, float inviteSeconds)
        {
            this.maxSize = Math.Max(2, maxSize);
            this.inviteSeconds = inviteSeconds;
        }

        public Party GetParty(ulong member)
        {
            return partyByMember.TryGetValue(member, out Party party) ? party : null;
        }

        public bool AreInSameParty(ulong first, ulong second)
        {
            Party party = GetParty(first);
            return party != null && party == GetParty(second);
        }

        public bool TryGetInviter(ulong target, double now, out ulong inviter)
        {
            inviter = 0;

            if (!invites.TryGetValue(target, out PendingInvite invite) || invite.ExpiresAt <= now)
            {
                return false;
            }

            inviter = invite.From;
            return true;
        }

        public PartyResult Invite(ulong inviter, ulong target, double now)
        {
            if (inviter == target)
            {
                return PartyResult.CannotTargetSelf;
            }

            Party party = GetParty(inviter);

            if (party != null && party.Leader != inviter)
            {
                return PartyResult.NotLeader;
            }

            if (party != null && party.members.Count >= maxSize)
            {
                return PartyResult.PartyFull;
            }

            if (GetParty(target) != null)
            {
                return PartyResult.TargetInParty;
            }

            if (invites.TryGetValue(target, out PendingInvite existing) && existing.ExpiresAt > now)
            {
                return PartyResult.TargetHasInvite;
            }

            invites[target] = new PendingInvite { From = inviter, ExpiresAt = now + inviteSeconds };
            return PartyResult.Ok;
        }

        public PartyResult Accept(ulong target, double now)
        {
            if (!invites.TryGetValue(target, out PendingInvite invite))
            {
                return PartyResult.NoInvite;
            }

            invites.Remove(target);

            if (invite.ExpiresAt <= now)
            {
                return PartyResult.InviteExpired;
            }

            if (GetParty(target) != null)
            {
                return PartyResult.TargetInParty;
            }

            Party party = GetParty(invite.From);

            if (party == null)
            {
                party = new Party { Id = nextPartyId++, Leader = invite.From };
                party.members.Add(invite.From);
                partyByMember[invite.From] = party;
                PartyCount++;
            }
            else if (party.Leader != invite.From)
            {
                return PartyResult.NotLeader;
            }

            if (party.members.Count >= maxSize)
            {
                return PartyResult.PartyFull;
            }

            party.members.Add(target);
            partyByMember[target] = party;
            PartyChanged?.Invoke(party);
            return PartyResult.Ok;
        }

        public PartyResult Decline(ulong target, out ulong inviter)
        {
            inviter = 0;

            if (!invites.TryGetValue(target, out PendingInvite invite))
            {
                return PartyResult.NoInvite;
            }

            inviter = invite.From;
            invites.Remove(target);
            return PartyResult.Ok;
        }

        public PartyResult Leave(ulong member)
        {
            Party party = GetParty(member);

            if (party == null)
            {
                return PartyResult.NotInParty;
            }

            Remove(party, member);
            return PartyResult.Ok;
        }

        public PartyResult Kick(ulong leader, ulong target)
        {
            PartyResult check = CheckLeaderAction(leader, target, out Party party);

            if (check != PartyResult.Ok)
            {
                return check;
            }

            Remove(party, target);
            return PartyResult.Ok;
        }

        public PartyResult Promote(ulong leader, ulong target)
        {
            PartyResult check = CheckLeaderAction(leader, target, out Party party);

            if (check != PartyResult.Ok)
            {
                return check;
            }

            party.Leader = target;
            PartyChanged?.Invoke(party);
            return PartyResult.Ok;
        }

        public void RemoveEverywhere(ulong member)
        {
            invites.Remove(member);
            Leave(member);
        }

        public static string Describe(PartyResult result)
        {
            switch (result)
            {
                case PartyResult.TargetNotFound: return "No player with that name is online.";
                case PartyResult.CannotTargetSelf: return "You cannot do that to yourself.";
                case PartyResult.NotLeader: return "Only the party leader can do that.";
                case PartyResult.PartyFull: return "The party is full.";
                case PartyResult.TargetInParty: return "That player is already in a party.";
                case PartyResult.TargetHasInvite: return "That player already has a pending invite.";
                case PartyResult.NoInvite: return "You have no pending invite.";
                case PartyResult.InviteExpired: return "That invite has expired.";
                case PartyResult.NotInParty: return "You are not in a party.";
                case PartyResult.NotInSameParty: return "That player is not in your party.";
                default: return string.Empty;
            }
        }

        #endregion

        #region Private Methods

        private PartyResult CheckLeaderAction(ulong leader, ulong target, out Party party)
        {
            party = GetParty(leader);

            if (party == null)
            {
                return PartyResult.NotInParty;
            }

            if (party.Leader != leader)
            {
                return PartyResult.NotLeader;
            }

            if (leader == target)
            {
                return PartyResult.CannotTargetSelf;
            }

            return GetParty(target) == party ? PartyResult.Ok : PartyResult.NotInSameParty;
        }

        private void Remove(Party party, ulong member)
        {
            party.members.Remove(member);
            partyByMember.Remove(member);
            MemberRemoved?.Invoke(member);

            if (party.members.Count <= 1)
            {
                for (int i = 0; i < party.members.Count; i++)
                {
                    ulong last = party.members[i];
                    partyByMember.Remove(last);
                    MemberRemoved?.Invoke(last);
                }

                party.members.Clear();
                PartyCount--;
                return;
            }

            if (party.Leader == member)
            {
                party.Leader = party.members[0];
            }

            PartyChanged?.Invoke(party);
        }

        #endregion
    }
}
