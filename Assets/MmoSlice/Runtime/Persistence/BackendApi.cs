using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace MmoSlice
{
    public struct HttpReply
    {
        public long Status;
        public string Body;
        public string Error;

        public bool Success => Status >= 200 && Status < 300;
    }

    public static class JsonHttp
    {
        #region State

        [Serializable]
        private sealed class ErrorEnvelope
        {
            public ErrorBody error = new ErrorBody();
        }

        [Serializable]
        private sealed class ErrorBody
        {
            public string code = string.Empty;
            public string message = string.Empty;
        }

        #endregion

        #region Public API

        public static IEnumerator Send(string method, string url, string json, string headerName, string headerValue, Action<HttpReply> completed)
        {
            using (UnityWebRequest request = new UnityWebRequest(url, method))
            {
                if (!string.IsNullOrEmpty(json))
                {
                    request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                    request.SetRequestHeader("Content-Type", "application/json");
                }

                request.downloadHandler = new DownloadHandlerBuffer();
                request.timeout = 10;

                if (!string.IsNullOrEmpty(headerName))
                {
                    request.SetRequestHeader(headerName, headerValue);
                }

                yield return request.SendWebRequest();

                HttpReply reply = new HttpReply
                {
                    Status = request.responseCode,
                    Body = request.downloadHandler != null ? request.downloadHandler.text : string.Empty
                };

                if (!reply.Success)
                {
                    reply.Error = ReadError(reply.Body, request.error);
                }

                completed(reply);
            }
        }

        #endregion

        #region Private Methods

        private static string ReadError(string body, string fallback)
        {
            if (!string.IsNullOrEmpty(body) && body.Contains("\"error\""))
            {
                ErrorEnvelope envelope = JsonUtility.FromJson<ErrorEnvelope>(body);

                if (envelope != null && !string.IsNullOrEmpty(envelope.error.message))
                {
                    return envelope.error.message;
                }
            }

            return string.IsNullOrEmpty(fallback) ? "Request failed." : fallback;
        }

        #endregion
    }

    [Serializable]
    public sealed class AccountInfo
    {
        public string id = string.Empty;
        public string username = string.Empty;
    }

    [Serializable]
    public sealed class AuthResponse
    {
        public string token = string.Empty;
        public AccountInfo account = new AccountInfo();
    }

    [Serializable]
    public sealed class CharacterListResponse
    {
        public CharacterData[] characters = new CharacterData[0];
    }

    [Serializable]
    public sealed class CharacterResponse
    {
        public string accountId = string.Empty;
        public CharacterData character = new CharacterData();
    }

    [Serializable]
    public sealed class SessionResponse
    {
        public string ticket = string.Empty;
        public int expiresInSeconds;
    }

    public struct ApiResult<T>
    {
        public bool Success;
        public string Error;
        public T Value;
    }

    public sealed class BackendApi
    {
        #region State

        [Serializable]
        private sealed class Credentials
        {
            public string username;
            public string password;
        }

        [Serializable]
        private sealed class CreateCharacterBody
        {
            public string name;
            public string classId;
        }

        [Serializable]
        private sealed class SessionBody
        {
            public string characterId;
        }

        private readonly string baseUrl;
        private string token = string.Empty;

        #endregion

        #region Properties

        public string BaseUrl => baseUrl;
        public bool IsSignedIn => token.Length > 0;
        public string Username { get; private set; } = string.Empty;

        #endregion

        #region Public API

        public BackendApi(string baseUrl)
        {
            this.baseUrl = baseUrl.TrimEnd('/');
        }

        public IEnumerator Register(string username, string password, Action<ApiResult<AuthResponse>> completed)
        {
            return Authenticate("/auth/register", username, password, completed);
        }

        public IEnumerator Login(string username, string password, Action<ApiResult<AuthResponse>> completed)
        {
            return Authenticate("/auth/login", username, password, completed);
        }

        public IEnumerator ListCharacters(Action<ApiResult<CharacterData[]>> completed)
        {
            return JsonHttp.Send("GET", baseUrl + "/characters", null, "Authorization", "Bearer " + token, reply =>
            {
                ApiResult<CharacterListResponse> parsed = Parse<CharacterListResponse>(reply);
                completed(new ApiResult<CharacterData[]> { Success = parsed.Success, Error = parsed.Error, Value = parsed.Success ? parsed.Value.characters : null });
            });
        }

        public IEnumerator CreateCharacter(string name, string classId, Action<ApiResult<CharacterData>> completed)
        {
            string json = JsonUtility.ToJson(new CreateCharacterBody { name = name, classId = classId });

            return JsonHttp.Send("POST", baseUrl + "/characters", json, "Authorization", "Bearer " + token, reply =>
            {
                ApiResult<CharacterResponse> parsed = Parse<CharacterResponse>(reply);
                completed(new ApiResult<CharacterData> { Success = parsed.Success, Error = parsed.Error, Value = parsed.Success ? parsed.Value.character : null });
            });
        }

        public IEnumerator DeleteCharacter(string characterId, Action<ApiResult<bool>> completed)
        {
            return JsonHttp.Send("DELETE", baseUrl + "/characters/" + characterId, null, "Authorization", "Bearer " + token, reply =>
            {
                completed(new ApiResult<bool> { Success = reply.Success, Error = reply.Error, Value = reply.Success });
            });
        }

        public IEnumerator CreateSession(string characterId, Action<ApiResult<string>> completed)
        {
            string json = JsonUtility.ToJson(new SessionBody { characterId = characterId });

            return JsonHttp.Send("POST", baseUrl + "/sessions", json, "Authorization", "Bearer " + token, reply =>
            {
                ApiResult<SessionResponse> parsed = Parse<SessionResponse>(reply);
                completed(new ApiResult<string> { Success = parsed.Success, Error = parsed.Error, Value = parsed.Success ? parsed.Value.ticket : null });
            });
        }

        public void SignOut()
        {
            token = string.Empty;
            Username = string.Empty;
        }

        #endregion

        #region Private Methods

        private IEnumerator Authenticate(string path, string username, string password, Action<ApiResult<AuthResponse>> completed)
        {
            string json = JsonUtility.ToJson(new Credentials { username = username, password = password });

            return JsonHttp.Send("POST", baseUrl + path, json, null, null, reply =>
            {
                ApiResult<AuthResponse> parsed = Parse<AuthResponse>(reply);

                if (parsed.Success)
                {
                    token = parsed.Value.token;
                    Username = parsed.Value.account.username;
                }

                completed(parsed);
            });
        }

        private static ApiResult<T> Parse<T>(HttpReply reply)
        {
            if (!reply.Success)
            {
                return new ApiResult<T> { Success = false, Error = reply.Error };
            }

            return new ApiResult<T> { Success = true, Value = JsonUtility.FromJson<T>(reply.Body) };
        }

        #endregion
    }

    public sealed class RestCharacterStore : ICharacterStore
    {
        #region State

        [Serializable]
        private sealed class TicketBody
        {
            public string ticket;
        }

        [Serializable]
        private sealed class StateBody
        {
            public int level;
            public int experience;
            public int gold;
            public float health;
            public float mana;
            public Vector3 position;
        }

        private const string SecretHeader = "X-Server-Secret";

        private readonly MonoBehaviour runner;
        private readonly string baseUrl;
        private readonly string serverSecret;

        #endregion

        #region Properties

        public string Description => "backend " + baseUrl;

        #endregion

        #region Public API

        public RestCharacterStore(MonoBehaviour runner, string baseUrl, string serverSecret)
        {
            this.runner = runner;
            this.baseUrl = baseUrl.TrimEnd('/');
            this.serverSecret = serverSecret;
        }

        public void ValidateTicket(string ticket, Action<TicketResult> completed)
        {
            if (string.IsNullOrEmpty(ticket) || ticket.Length > 256)
            {
                completed(TicketResult.Fail("Missing session ticket."));
                return;
            }

            string json = JsonUtility.ToJson(new TicketBody { ticket = ticket });

            runner.StartCoroutine(JsonHttp.Send("POST", baseUrl + "/server/sessions/validate", json, SecretHeader, serverSecret, reply =>
            {
                if (!reply.Success)
                {
                    completed(TicketResult.Fail(reply.Error));
                    return;
                }

                CharacterResponse response = JsonUtility.FromJson<CharacterResponse>(reply.Body);
                completed(TicketResult.Ok(response.character));
            }));
        }

        public void Save(CharacterData character, Action<bool> completed)
        {
            StateBody body = new StateBody
            {
                level = character.level,
                experience = character.experience,
                gold = character.gold,
                health = character.health,
                mana = character.mana,
                position = character.position
            };

            if (runner == null || !runner.isActiveAndEnabled)
            {
                completed?.Invoke(false);
                return;
            }

            string url = baseUrl + "/server/characters/" + character.id + "/state";

            runner.StartCoroutine(JsonHttp.Send("PUT", url, JsonUtility.ToJson(body), SecretHeader, serverSecret, reply =>
            {
                if (!reply.Success)
                {
                    Debug.LogWarning("[SERVER] Saving " + character.name + " failed: " + reply.Error);
                }

                completed?.Invoke(reply.Success);
            }));
        }

        #endregion
    }
}
