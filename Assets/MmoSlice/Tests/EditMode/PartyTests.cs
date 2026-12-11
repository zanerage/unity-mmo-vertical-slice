using System.Collections.Generic;
using NUnit.Framework;

namespace MmoSlice.Tests
{
    public sealed class PartyTests
    {
        #region Tests

        private const ulong Aria = 1;
        private const ulong Borin = 2;
        private const ulong Cael = 3;
        private const ulong Dara = 4;

        private static PartyManager NewManager(int maxSize = 5)
        {
            return new PartyManager(maxSize, 30f);
        }

        private static void Join(PartyManager manager, ulong leader, ulong member)
        {
            Assert.AreEqual(PartyResult.Ok, manager.Invite(leader, member, 0d));
            Assert.AreEqual(PartyResult.Ok, manager.Accept(member, 1d));
        }

        [Test]
        public void Invite_ThenAcceptFormsAPartyLedByTheInviter()
        {
            PartyManager manager = NewManager();
            Join(manager, Aria, Borin);
            Party party = manager.GetParty(Aria);

            Assert.IsNotNull(party);
            Assert.AreEqual(Aria, party.Leader);
            CollectionAssert.AreEqual(new[] { Aria, Borin }, party.Members);
            Assert.IsTrue(manager.AreInSameParty(Aria, Borin));
            Assert.AreEqual(1, manager.PartyCount);
        }

        [Test]
        public void Invite_AloneDoesNotCreateAParty()
        {
            PartyManager manager = NewManager();
            manager.Invite(Aria, Borin, 0d);

            Assert.IsNull(manager.GetParty(Aria));
            Assert.AreEqual(0, manager.PartyCount);
            Assert.IsTrue(manager.TryGetInviter(Borin, 1d, out ulong inviter));
            Assert.AreEqual(Aria, inviter);
        }

        [Test]
        public void Invite_SelfIsRejected()
        {
            Assert.AreEqual(PartyResult.CannotTargetSelf, NewManager().Invite(Aria, Aria, 0d));
        }

        [Test]
        public void Invite_OnlyTheLeaderMayInvite()
        {
            PartyManager manager = NewManager();
            Join(manager, Aria, Borin);

            Assert.AreEqual(PartyResult.NotLeader, manager.Invite(Borin, Cael, 2d));
        }

        [Test]
        public void Invite_PlayersAlreadyInAPartyCannotBeInvited()
        {
            PartyManager manager = NewManager();
            Join(manager, Aria, Borin);

            Assert.AreEqual(PartyResult.TargetInParty, manager.Invite(Cael, Borin, 2d));
        }

        [Test]
        public void Invite_SecondInviteWaitsUntilTheFirstExpires()
        {
            PartyManager manager = NewManager();
            manager.Invite(Aria, Borin, 0d);

            Assert.AreEqual(PartyResult.TargetHasInvite, manager.Invite(Cael, Borin, 10d));
            Assert.AreEqual(PartyResult.Ok, manager.Invite(Cael, Borin, 31d));
        }

        [Test]
        public void Invite_FullPartyRejectsMoreMembers()
        {
            PartyManager manager = NewManager(3);
            Join(manager, Aria, Borin);
            Join(manager, Aria, Cael);

            Assert.AreEqual(PartyResult.PartyFull, manager.Invite(Aria, Dara, 5d));
        }

        [Test]
        public void Accept_WithoutAnInviteFails()
        {
            Assert.AreEqual(PartyResult.NoInvite, NewManager().Accept(Borin, 0d));
        }

        [Test]
        public void Accept_AfterExpiryFailsAndClearsTheInvite()
        {
            PartyManager manager = NewManager();
            manager.Invite(Aria, Borin, 0d);

            Assert.AreEqual(PartyResult.InviteExpired, manager.Accept(Borin, 31d));
            Assert.AreEqual(PartyResult.NoInvite, manager.Accept(Borin, 32d));
            Assert.IsNull(manager.GetParty(Aria));
        }

        [Test]
        public void Accept_PartyFilledWhileInvitesWerePendingRejectsTheLateJoiner()
        {
            PartyManager manager = NewManager(2);
            manager.Invite(Aria, Borin, 0d);
            manager.Invite(Aria, Cael, 0d);

            Assert.AreEqual(PartyResult.Ok, manager.Accept(Borin, 1d));
            Assert.AreEqual(PartyResult.PartyFull, manager.Accept(Cael, 2d));
            Assert.IsNull(manager.GetParty(Cael));
        }

        [Test]
        public void Decline_RemovesTheInviteAndReportsTheInviter()
        {
            PartyManager manager = NewManager();
            manager.Invite(Aria, Borin, 0d);

            Assert.AreEqual(PartyResult.Ok, manager.Decline(Borin, out ulong inviter));
            Assert.AreEqual(Aria, inviter);
            Assert.AreEqual(PartyResult.NoInvite, manager.Accept(Borin, 1d));
        }

        [Test]
        public void Leave_MemberLeavingAThreePersonPartyKeepsItAlive()
        {
            PartyManager manager = NewManager();
            Join(manager, Aria, Borin);
            Join(manager, Aria, Cael);

            Assert.AreEqual(PartyResult.Ok, manager.Leave(Borin));
            Assert.IsNull(manager.GetParty(Borin));
            CollectionAssert.AreEqual(new[] { Aria, Cael }, manager.GetParty(Aria).Members);
        }

        [Test]
        public void Leave_LeaderLeavingPromotesTheNextMember()
        {
            PartyManager manager = NewManager();
            Join(manager, Aria, Borin);
            Join(manager, Aria, Cael);
            manager.Leave(Aria);

            Assert.AreEqual(Borin, manager.GetParty(Borin).Leader);
            Assert.IsNull(manager.GetParty(Aria));
        }

        [Test]
        public void Leave_LastTwoMembersDisbandTheParty()
        {
            PartyManager manager = NewManager();
            List<ulong> removed = new List<ulong>();
            manager.MemberRemoved += removed.Add;
            Join(manager, Aria, Borin);
            manager.Leave(Borin);

            Assert.IsNull(manager.GetParty(Aria));
            Assert.IsNull(manager.GetParty(Borin));
            Assert.AreEqual(0, manager.PartyCount);
            CollectionAssert.AreEquivalent(new[] { Aria, Borin }, removed);
        }

        [Test]
        public void Leave_OutsideAPartyFails()
        {
            Assert.AreEqual(PartyResult.NotInParty, NewManager().Leave(Aria));
        }

        [Test]
        public void Kick_OnlyTheLeaderMayKick()
        {
            PartyManager manager = NewManager();
            Join(manager, Aria, Borin);
            Join(manager, Aria, Cael);

            Assert.AreEqual(PartyResult.NotLeader, manager.Kick(Borin, Cael));
            Assert.AreEqual(PartyResult.Ok, manager.Kick(Aria, Cael));
            Assert.IsNull(manager.GetParty(Cael));
        }

        [Test]
        public void Kick_TargetMustBeInTheSameParty()
        {
            PartyManager manager = NewManager();
            Join(manager, Aria, Borin);

            Assert.AreEqual(PartyResult.NotInSameParty, manager.Kick(Aria, Dara));
            Assert.AreEqual(PartyResult.CannotTargetSelf, manager.Kick(Aria, Aria));
        }

        [Test]
        public void Promote_HandsLeadershipToAnotherMember()
        {
            PartyManager manager = NewManager();
            Join(manager, Aria, Borin);

            Assert.AreEqual(PartyResult.Ok, manager.Promote(Aria, Borin));
            Assert.AreEqual(Borin, manager.GetParty(Aria).Leader);
            Assert.AreEqual(PartyResult.NotLeader, manager.Promote(Aria, Borin));
        }

        [Test]
        public void Disconnect_RemovesThePlayerAndTheirPendingInvite()
        {
            PartyManager manager = NewManager();
            Join(manager, Aria, Borin);
            Join(manager, Aria, Cael);
            manager.Invite(Aria, Dara, 5d);
            manager.RemoveEverywhere(Dara);
            manager.RemoveEverywhere(Cael);

            Assert.IsFalse(manager.TryGetInviter(Dara, 6d, out _));
            Assert.IsNull(manager.GetParty(Cael));
            Assert.AreEqual(2, manager.GetParty(Aria).Members.Count);
        }

        [Test]
        public void Events_PartyChangedFiresOnJoinLeaveAndPromote()
        {
            PartyManager manager = NewManager();
            int changes = 0;
            manager.PartyChanged += _ => changes++;
            Join(manager, Aria, Borin);
            Join(manager, Aria, Cael);
            manager.Promote(Aria, Cael);
            manager.Leave(Borin);

            Assert.AreEqual(4, changes);
        }

        [Test]
        public void Describe_EveryFailureHasAPlayerFacingMessage()
        {
            foreach (PartyResult result in System.Enum.GetValues(typeof(PartyResult)))
            {
                if (result != PartyResult.Ok)
                {
                    Assert.IsNotEmpty(PartyManager.Describe(result));
                }
            }
        }

        #endregion
    }
}
