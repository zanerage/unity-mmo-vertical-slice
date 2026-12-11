using NUnit.Framework;
using UnityEngine;

namespace MmoSlice.Tests
{
    public sealed class CharacterStoreTests
    {
        #region Tests

        private static TicketResult Validate(LocalCharacterStore store, string ticket)
        {
            TicketResult result = default;
            store.ValidateTicket(ticket, value => result = value);
            return result;
        }

        [Test]
        public void Names_AcceptOnlyThreeToSixteenLetters()
        {
            Assert.IsTrue(CharacterNames.IsValid("Aria"));
            Assert.IsTrue(CharacterNames.IsValid("abcdefghijklmnop"));
            Assert.IsFalse(CharacterNames.IsValid("Al"));
            Assert.IsFalse(CharacterNames.IsValid("abcdefghijklmnopq"));
            Assert.IsFalse(CharacterNames.IsValid("Aria2"));
            Assert.IsFalse(CharacterNames.IsValid("Ar ia"));
            Assert.IsFalse(CharacterNames.IsValid("<b>x</b>"));
            Assert.IsFalse(CharacterNames.IsValid(null));
        }

        [Test]
        public void Names_NormalizeCapitalizesTheFirstLetterOnly()
        {
            Assert.AreEqual("Aria", CharacterNames.Normalize("aRIA"));
        }

        [Test]
        public void Ticket_OfflineTicketCreatesAFreshCharacter()
        {
            LocalCharacterStore store = new LocalCharacterStore();
            TicketResult result = Validate(store, LocalCharacterStore.CreateTicket("aria", "mage"));

            Assert.IsTrue(result.Success);
            Assert.AreEqual("Aria", result.Character.name);
            Assert.AreEqual("mage", result.Character.classId);
            Assert.AreEqual(1, result.Character.level);
            Assert.IsFalse(result.Character.hasSpawned);
            Assert.AreEqual(1, store.Count);
        }

        [Test]
        public void Ticket_MalformedOrForeignTicketsAreRejected()
        {
            LocalCharacterStore store = new LocalCharacterStore();

            Assert.IsFalse(Validate(store, null).Success);
            Assert.IsFalse(Validate(store, "garbage").Success);
            Assert.IsFalse(Validate(store, "online|Aria|mage").Success);
            Assert.IsFalse(Validate(store, "offline|A1|mage").Success);
            Assert.AreEqual(0, store.Count);
        }

        [Test]
        public void Save_StateComesBackOnTheNextLogin()
        {
            LocalCharacterStore store = new LocalCharacterStore();
            CharacterData character = Validate(store, LocalCharacterStore.CreateTicket("Aria", "mage")).Character;
            character.level = 4;
            character.experience = 120;
            character.gold = 37;
            character.position = new Vector3(12f, 0f, -8f);
            bool saved = false;
            store.Save(character, ok => saved = ok);

            CharacterData loaded = Validate(store, LocalCharacterStore.CreateTicket("ARIA", "warrior")).Character;

            Assert.IsTrue(saved);
            Assert.AreEqual(1, store.SaveCount);
            Assert.AreEqual(4, loaded.level);
            Assert.AreEqual(120, loaded.experience);
            Assert.AreEqual(37, loaded.gold);
            Assert.AreEqual("mage", loaded.classId);
            Assert.AreEqual(new Vector3(12f, 0f, -8f), loaded.position);
            Assert.IsTrue(loaded.hasSpawned);
        }

        [Test]
        public void Save_StoredDataIsIsolatedFromLaterEdits()
        {
            LocalCharacterStore store = new LocalCharacterStore();
            CharacterData character = Validate(store, LocalCharacterStore.CreateTicket("Aria", "mage")).Character;
            character.gold = 10;
            store.Save(character, null);
            character.gold = 9999;

            Assert.IsTrue(store.TryGet("aria", out CharacterData stored));
            Assert.AreEqual(10, stored.gold);
        }

        #endregion
    }
}
