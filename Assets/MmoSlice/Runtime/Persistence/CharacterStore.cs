using System;
using System.Collections.Generic;
using UnityEngine;

namespace MmoSlice
{
    [Serializable]
    public sealed class CharacterData
    {
        public string id = string.Empty;
        public string name = string.Empty;
        public string classId = "warrior";
        public int level = 1;
        public int experience;
        public int gold;
        public float health = -1f;
        public float mana = -1f;
        public Vector3 position;
        public bool hasSpawned;

        public CharacterData Clone()
        {
            return (CharacterData)MemberwiseClone();
        }
    }

    public struct TicketResult
    {
        public bool Success;
        public string Error;
        public CharacterData Character;

        public static TicketResult Fail(string error)
        {
            return new TicketResult { Success = false, Error = error };
        }

        public static TicketResult Ok(CharacterData character)
        {
            return new TicketResult { Success = true, Character = character };
        }
    }

    public interface ICharacterStore
    {
        string Description { get; }
        void ValidateTicket(string ticket, Action<TicketResult> completed);
        void Save(CharacterData character, Action<bool> completed);
    }

    public static class CharacterNames
    {
        #region Public API

        public static bool IsValid(string name)
        {
            if (string.IsNullOrEmpty(name) || name.Length < 3 || name.Length > 16)
            {
                return false;
            }

            for (int i = 0; i < name.Length; i++)
            {
                char character = name[i];
                bool isLetter = (character >= 'a' && character <= 'z') || (character >= 'A' && character <= 'Z');

                if (!isLetter)
                {
                    return false;
                }
            }

            return true;
        }

        public static string Normalize(string name)
        {
            return char.ToUpperInvariant(name[0]) + name.Substring(1).ToLowerInvariant();
        }

        #endregion
    }

    public sealed class LocalCharacterStore : ICharacterStore
    {
        #region State

        public const string TicketPrefix = "offline";

        private readonly Dictionary<string, CharacterData> characters = new Dictionary<string, CharacterData>();

        #endregion

        #region Properties

        public string Description => "in-memory";
        public int Count => characters.Count;
        public int SaveCount { get; private set; }

        #endregion

        #region Public API

        public static string CreateTicket(string characterName, string classId)
        {
            return TicketPrefix + "|" + characterName + "|" + classId;
        }

        public void ValidateTicket(string ticket, Action<TicketResult> completed)
        {
            string[] parts = string.IsNullOrEmpty(ticket) ? new string[0] : ticket.Split('|');

            if (parts.Length != 3 || parts[0] != TicketPrefix)
            {
                completed(TicketResult.Fail("This server only accepts offline tickets."));
                return;
            }

            if (!CharacterNames.IsValid(parts[1]))
            {
                completed(TicketResult.Fail("Character name must be 3 to 16 letters."));
                return;
            }

            string name = CharacterNames.Normalize(parts[1]);
            string key = name.ToLowerInvariant();

            if (!characters.TryGetValue(key, out CharacterData character))
            {
                character = new CharacterData { id = "local-" + key, name = name, classId = parts[2] };
                characters[key] = character;
            }

            completed(TicketResult.Ok(character.Clone()));
        }

        public void Save(CharacterData character, Action<bool> completed)
        {
            CharacterData copy = character.Clone();
            copy.hasSpawned = true;
            characters[character.name.ToLowerInvariant()] = copy;
            SaveCount++;
            completed?.Invoke(true);
        }

        public bool TryGet(string name, out CharacterData character)
        {
            return characters.TryGetValue(name.ToLowerInvariant(), out character);
        }

        #endregion
    }
}
