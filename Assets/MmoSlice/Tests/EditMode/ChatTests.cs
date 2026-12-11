using NUnit.Framework;

namespace MmoSlice.Tests
{
    public sealed class ChatTests
    {
        #region Tests

        [Test]
        public void Limiter_AllowsABurstThenBlocks()
        {
            ChatRateLimiter limiter = new ChatRateLimiter(4, 1.5f);
            int allowed = 0;

            for (int i = 0; i < 10; i++)
            {
                if (limiter.TryConsume(1, 100d))
                {
                    allowed++;
                }
            }

            Assert.AreEqual(4, allowed);
        }

        [Test]
        public void Limiter_RefillsOneMessagePerInterval()
        {
            ChatRateLimiter limiter = new ChatRateLimiter(4, 1.5f);

            for (int i = 0; i < 4; i++)
            {
                limiter.TryConsume(1, 100d);
            }

            Assert.IsFalse(limiter.TryConsume(1, 101d));
            Assert.IsTrue(limiter.TryConsume(1, 101.6d));
            Assert.IsFalse(limiter.TryConsume(1, 101.7d));
        }

        [Test]
        public void Limiter_NeverStoresMoreThanTheBurst()
        {
            ChatRateLimiter limiter = new ChatRateLimiter(4, 1.5f);
            limiter.TryConsume(1, 0d);
            int allowed = 0;

            for (int i = 0; i < 10; i++)
            {
                if (limiter.TryConsume(1, 10000d))
                {
                    allowed++;
                }
            }

            Assert.AreEqual(4, allowed);
        }

        [Test]
        public void Limiter_TracksEachSenderSeparately()
        {
            ChatRateLimiter limiter = new ChatRateLimiter(1, 5f);

            Assert.IsTrue(limiter.TryConsume(1, 0d));
            Assert.IsFalse(limiter.TryConsume(1, 0d));
            Assert.IsTrue(limiter.TryConsume(2, 0d));
        }

        [Test]
        public void Limiter_SpammingWhileBlockedDoesNotExtendTheBlock()
        {
            ChatRateLimiter limiter = new ChatRateLimiter(1, 2f);
            limiter.TryConsume(1, 0d);

            for (int i = 1; i < 20; i++)
            {
                Assert.IsFalse(limiter.TryConsume(1, i * 0.1d));
            }

            Assert.IsTrue(limiter.TryConsume(1, 2.01d));
        }

        [Test]
        public void Sanitize_RejectsEmptyAndWhitespaceOnlyMessages()
        {
            Assert.IsFalse(ChatRules.TrySanitize(null, 160, out _));
            Assert.IsFalse(ChatRules.TrySanitize(string.Empty, 160, out _));
            Assert.IsFalse(ChatRules.TrySanitize("  \t \n ", 160, out _));
        }

        [Test]
        public void Sanitize_CutsMessagesToTheMaximumLength()
        {
            Assert.IsTrue(ChatRules.TrySanitize(new string('a', 500), 160, out string clean));
            Assert.AreEqual(160, clean.Length);
        }

        [Test]
        public void Sanitize_RemovesControlCharactersAndMarkup()
        {
            Assert.IsTrue(ChatRules.TrySanitize("hi\n<b>there</b>\u0007", 160, out string clean));
            Assert.AreEqual("hi b there /b", clean);
        }

        [Test]
        public void Sanitize_CollapsesRepeatedSpaces()
        {
            Assert.IsTrue(ChatRules.TrySanitize("   pull     the   golem   ", 160, out string clean));
            Assert.AreEqual("pull the golem", clean);
        }

        [Test]
        public void Parse_PlainTextUsesTheDefaultChannel()
        {
            ChatCommand command = ChatCommandParser.Parse("hello there", ChatChannel.Party);

            Assert.AreEqual(ChatCommandKind.Message, command.Kind);
            Assert.AreEqual(ChatChannel.Party, command.Channel);
            Assert.AreEqual("hello there", command.Text);
        }

        [Test]
        public void Parse_SayAndPartyPrefixesPickTheChannel()
        {
            ChatCommand say = ChatCommandParser.Parse("/s over here", ChatChannel.Party);
            ChatCommand party = ChatCommandParser.Parse("/p ready?", ChatChannel.Say);

            Assert.AreEqual(ChatChannel.Say, say.Channel);
            Assert.AreEqual("over here", say.Text);
            Assert.AreEqual(ChatChannel.Party, party.Channel);
            Assert.AreEqual("ready?", party.Text);
        }

        [Test]
        public void Parse_WhisperSplitsTargetAndText()
        {
            ChatCommand command = ChatCommandParser.Parse("/w Aria  need a heal", ChatChannel.Say);

            Assert.AreEqual(ChatCommandKind.Message, command.Kind);
            Assert.AreEqual(ChatChannel.Whisper, command.Channel);
            Assert.AreEqual("Aria", command.Target);
            Assert.AreEqual("need a heal", command.Text);
        }

        [Test]
        public void Parse_WhisperWithoutTextOrTargetIsInvalid()
        {
            Assert.AreEqual(ChatCommandKind.Invalid, ChatCommandParser.Parse("/w", ChatChannel.Say).Kind);
            Assert.AreEqual(ChatCommandKind.Invalid, ChatCommandParser.Parse("/w Aria", ChatChannel.Say).Kind);
        }

        [Test]
        public void Parse_PartyCommandsCarryTheirTarget()
        {
            ChatCommand invite = ChatCommandParser.Parse("/invite Borin", ChatChannel.Say);
            ChatCommand kick = ChatCommandParser.Parse("/KICK Borin", ChatChannel.Say);
            ChatCommand promote = ChatCommandParser.Parse("/promote Borin", ChatChannel.Say);

            Assert.AreEqual(ChatCommandKind.Invite, invite.Kind);
            Assert.AreEqual("Borin", invite.Target);
            Assert.AreEqual(ChatCommandKind.Kick, kick.Kind);
            Assert.AreEqual(ChatCommandKind.Promote, promote.Kind);
        }

        [Test]
        public void Parse_TargetlessPartyCommands()
        {
            Assert.AreEqual(ChatCommandKind.Accept, ChatCommandParser.Parse("/accept", ChatChannel.Say).Kind);
            Assert.AreEqual(ChatCommandKind.Decline, ChatCommandParser.Parse("/decline", ChatChannel.Say).Kind);
            Assert.AreEqual(ChatCommandKind.Leave, ChatCommandParser.Parse("/leave", ChatChannel.Say).Kind);
        }

        [Test]
        public void Parse_UnknownOrIncompleteCommandsExplainThemselves()
        {
            ChatCommand unknown = ChatCommandParser.Parse("/dance", ChatChannel.Say);
            ChatCommand incomplete = ChatCommandParser.Parse("/invite", ChatChannel.Say);
            ChatCommand empty = ChatCommandParser.Parse("   ", ChatChannel.Say);

            Assert.AreEqual(ChatCommandKind.Invalid, unknown.Kind);
            StringAssert.Contains("/dance", unknown.Error);
            Assert.AreEqual(ChatCommandKind.Invalid, incomplete.Kind);
            StringAssert.Contains("Usage", incomplete.Error);
            Assert.AreEqual(ChatCommandKind.Invalid, empty.Kind);
        }

        #endregion
    }
}
