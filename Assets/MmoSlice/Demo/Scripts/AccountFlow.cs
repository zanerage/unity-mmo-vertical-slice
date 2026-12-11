using System;
using System.Collections;

namespace MmoSlice.Demo
{
    public static class AccountFlow
    {
        #region Public API

        public static IEnumerator ObtainTicket(BackendApi api, string username, string password, string characterName, string classId, Action<string, string> completed)
        {
            ApiResult<AuthResponse> auth = default;
            yield return api.Login(username, password, result => auth = result);

            if (!auth.Success)
            {
                yield return api.Register(username, password, result => auth = result);
            }

            if (!auth.Success)
            {
                completed(null, "Sign in failed: " + auth.Error);
                yield break;
            }

            ApiResult<CharacterData[]> list = default;
            yield return api.ListCharacters(result => list = result);

            if (!list.Success)
            {
                completed(null, "Could not load characters: " + list.Error);
                yield break;
            }

            CharacterData character = Find(list.Value, characterName);

            if (character == null)
            {
                ApiResult<CharacterData> created = default;
                yield return api.CreateCharacter(characterName, classId, result => created = result);

                if (!created.Success)
                {
                    completed(null, "Could not create character: " + created.Error);
                    yield break;
                }

                character = created.Value;
            }

            ApiResult<string> session = default;
            yield return api.CreateSession(character.id, result => session = result);
            completed(session.Success ? session.Value : null, session.Success ? null : "Could not open a session: " + session.Error);
        }

        #endregion

        #region Private Methods

        private static CharacterData Find(CharacterData[] characters, string characterName)
        {
            if (characters == null || characters.Length == 0)
            {
                return null;
            }

            if (string.IsNullOrEmpty(characterName))
            {
                return characters[0];
            }

            for (int i = 0; i < characters.Length; i++)
            {
                if (string.Equals(characters[i].name, characterName, StringComparison.OrdinalIgnoreCase))
                {
                    return characters[i];
                }
            }

            return null;
        }

        #endregion
    }
}
