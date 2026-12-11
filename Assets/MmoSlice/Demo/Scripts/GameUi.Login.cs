using System;
using System.Collections;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace MmoSlice.Demo
{
    public sealed partial class GameUi
    {
        #region State

        private BackendApi api;
        private TextField backendField;
        private TextField addressField;
        private TextField userField;
        private TextField passwordField;
        private TextField offlineNameField;
        private TextField newNameField;
        private Label loginStatus;
        private VisualElement signInPanel;
        private VisualElement charactersPanel;
        private VisualElement characterList;
        private Button[] offlineClassButtons;
        private Button[] newClassButtons;
        private CharacterData[] characters = new CharacterData[0];
        private int selectedCharacter = -1;
        private string offlineClass = "warrior";
        private string newClass = "warrior";
        private bool busy;

        #endregion

        #region Private Methods

        private void BuildLogin()
        {
            VisualElement card = Box(login, "card");
            Text(card, "title", "MMO Vertical Slice");
            Text(card, "subtitle", "Server-authoritative movement, combat, chat and parties");

            signInPanel = Box(card, "card__body");
            Text(signInPanel, "section", "Play online");
            backendField = Field(signInPanel, "Account server", bootstrap.BackendUrl, 120);
            addressField = Field(signInPanel, "Game server", bootstrap.Address + ":" + bootstrap.Port, 64);
            userField = Field(signInPanel, "Username", bootstrap.Options.Username, 20);
            passwordField = Field(signInPanel, "Password", bootstrap.Options.Password, 72, true);
            VisualElement signInRow = Box(signInPanel, "row");
            Press(signInRow, "Sign in", () => SignIn(false), "button button--primary");
            Press(signInRow, "Create account", () => SignIn(true));

            Text(signInPanel, "section", "Play offline");
            Text(signInPanel, "hint", "Hosts a local server with an in-memory character store. No backend needed.");
            offlineNameField = Field(signInPanel, "Character", "Hero", 16);
            offlineClassButtons = BuildClassRow(signInPanel, classId =>
            {
                offlineClass = classId;
                MarkClass(offlineClassButtons, classId);
            });
            MarkClass(offlineClassButtons, offlineClass);
            Press(signInPanel, "Host offline game", HostOffline, "button button--primary");

            charactersPanel = Box(card, "card__body");
            Text(charactersPanel, "section", "Characters");
            characterList = Box(charactersPanel, "list");
            VisualElement enterRow = Box(charactersPanel, "row");
            Press(enterRow, "Enter world", EnterWorld, "button button--primary");
            Press(enterRow, "Delete", DeleteSelected);
            Text(charactersPanel, "section", "New character");
            newNameField = Field(charactersPanel, "Name", string.Empty, 16);
            newClassButtons = BuildClassRow(charactersPanel, classId =>
            {
                newClass = classId;
                MarkClass(newClassButtons, classId);
            });
            MarkClass(newClassButtons, newClass);
            VisualElement createRow = Box(charactersPanel, "row");
            Press(createRow, "Create", CreateCharacter);
            Press(createRow, "Sign out", SignOut);

            loginStatus = Text(card, "status");
            SetVisible(charactersPanel, false);
        }

        private Button[] BuildClassRow(VisualElement parent, Action<string> picked)
        {
            VisualElement row = Box(parent, "row");
            ClassDefinition[] classes = bootstrap.Database.Classes;
            Button[] buttons = new Button[classes.Length];

            for (int i = 0; i < classes.Length; i++)
            {
                string classId = classes[i].ClassId;
                buttons[i] = Press(row, classes[i].DisplayName, () => picked(classId), "button button--class");
                buttons[i].userData = classId;
            }

            return buttons;
        }

        private static void MarkClass(Button[] buttons, string classId)
        {
            for (int i = 0; i < buttons.Length; i++)
            {
                buttons[i].EnableInClassList("button--selected", (string)buttons[i].userData == classId);
            }
        }

        private void ShowLogin(bool visible)
        {
            SetVisible(login, visible);

            if (!visible)
            {
                ReleaseFocus();
            }

            SetVisible(hud, !visible);
            SetVisible(worldLayer, !visible);
        }

        private void SetStatus(string message)
        {
            loginStatus.text = message ?? string.Empty;
        }

        private void SignIn(bool register)
        {
            if (busy)
            {
                return;
            }

            api = new BackendApi(backendField.value.Trim());
            busy = true;
            SetStatus(register ? "Creating account..." : "Signing in...");
            string username = userField.value.Trim();
            string password = passwordField.value;

            Action<ApiResult<AuthResponse>> done = result =>
            {
                busy = false;

                if (!result.Success)
                {
                    SetStatus(result.Error);
                    return;
                }

                LoadCharacters();
            };

            StartCoroutine(register ? api.Register(username, password, done) : api.Login(username, password, done));
        }

        private void LoadCharacters()
        {
            busy = true;
            SetStatus("Loading characters...");

            StartCoroutine(api.ListCharacters(result =>
            {
                busy = false;

                if (!result.Success)
                {
                    SetStatus(result.Error);
                    return;
                }

                characters = result.Value ?? new CharacterData[0];
                selectedCharacter = characters.Length > 0 ? Mathf.Clamp(selectedCharacter, 0, characters.Length - 1) : -1;
                RebuildCharacterList();
                SetVisible(signInPanel, false);
                SetVisible(charactersPanel, true);
                SetStatus("Signed in as " + api.Username + ".");
            }));
        }

        private void RebuildCharacterList()
        {
            characterList.Clear();

            if (characters.Length == 0)
            {
                Text(characterList, "hint", "No characters yet. Create one below.");
                return;
            }

            for (int i = 0; i < characters.Length; i++)
            {
                int index = i;
                CharacterData character = characters[i];
                ClassDefinition definition = bootstrap.Database.GetClass(bootstrap.Database.ClassIndex(character.classId));
                string label = character.name + "   Level " + character.level + " " + (definition != null ? definition.DisplayName : character.classId) + "   " + character.gold + " gold";
                Button entry = Press(characterList, label, () =>
                {
                    selectedCharacter = index;
                    RebuildCharacterList();
                }, "button button--entry");
                entry.EnableInClassList("button--selected", i == selectedCharacter);
            }
        }

        private void CreateCharacter()
        {
            if (busy || api == null)
            {
                return;
            }

            busy = true;
            SetStatus("Creating character...");

            StartCoroutine(api.CreateCharacter(newNameField.value.Trim(), newClass, result =>
            {
                busy = false;

                if (!result.Success)
                {
                    SetStatus(result.Error);
                    return;
                }

                newNameField.value = string.Empty;
                selectedCharacter = characters.Length;
                LoadCharacters();
            }));
        }

        private void DeleteSelected()
        {
            if (busy || api == null || selectedCharacter < 0 || selectedCharacter >= characters.Length)
            {
                return;
            }

            busy = true;

            StartCoroutine(api.DeleteCharacter(characters[selectedCharacter].id, result =>
            {
                busy = false;

                if (!result.Success)
                {
                    SetStatus(result.Error);
                    return;
                }

                LoadCharacters();
            }));
        }

        private void SignOut()
        {
            api?.SignOut();
            characters = new CharacterData[0];
            selectedCharacter = -1;
            SetVisible(charactersPanel, false);
            SetVisible(signInPanel, true);
            SetStatus(string.Empty);
        }

        private void EnterWorld()
        {
            if (busy || api == null || selectedCharacter < 0 || selectedCharacter >= characters.Length)
            {
                SetStatus("Select a character first.");
                return;
            }

            busy = true;
            SetStatus("Requesting a session ticket...");

            StartCoroutine(api.CreateSession(characters[selectedCharacter].id, result =>
            {
                busy = false;

                if (!result.Success)
                {
                    SetStatus(result.Error);
                    return;
                }

                Connect(result.Value);
            }));
        }

        private void Connect(string ticket)
        {
            ParseAddress(addressField.value, out string address, out ushort port);
            SetStatus("Connecting to " + address + ":" + port + "...");

            if (!bootstrap.StartClient(address, port, ticket))
            {
                SetStatus("Could not start the network client.");
            }
        }

        private void ParseAddress(string text, out string address, out ushort port)
        {
            address = bootstrap.Address;
            port = bootstrap.Port;
            string trimmed = text.Trim();
            int colon = trimmed.LastIndexOf(':');

            if (colon > 0)
            {
                address = trimmed.Substring(0, colon);

                if (ushort.TryParse(trimmed.Substring(colon + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out ushort parsed))
                {
                    port = parsed;
                }
            }
            else if (trimmed.Length > 0)
            {
                address = trimmed;
            }
        }

        private void HostOffline()
        {
            string characterName = offlineNameField.value.Trim();

            if (!CharacterNames.IsValid(characterName))
            {
                SetStatus("Character name must be 3 to 16 letters.");
                return;
            }

            if (bootstrap.Mode != SessionMode.Idle)
            {
                bootstrap.Disconnect();
            }

            SetStatus("Starting local server...");

            if (!bootstrap.StartOfflineHost(characterName, offlineClass))
            {
                SetStatus("Could not start the local server. Is the port in use?");
            }
        }

        private void StartAutoConnect()
        {
            LaunchOptions options = bootstrap.Options;

            if (!options.AutoConnect || bootstrap.IgnoreCommandLine)
            {
                return;
            }

            string characterName = options.Character.Length > 0 ? options.Character : "Hero";
            string classId = options.ClassId.Length > 0 ? options.ClassId : "warrior";

            if (options.Offline)
            {
                offlineNameField.value = characterName;
                offlineClass = classId;
                HostOffline();
                return;
            }

            StartCoroutine(AutoConnect(options, characterName, classId));
        }

        private IEnumerator AutoConnect(LaunchOptions options, string characterName, string classId)
        {
            api = new BackendApi(bootstrap.BackendUrl);
            string username = options.Username.Length > 0 ? options.Username : "player_one";
            string password = options.Password.Length > 0 ? options.Password : "player-one-password";
            string ticket = null;
            string error = null;
            SetStatus("Signing in as " + username + "...");

            yield return AccountFlow.ObtainTicket(api, username, password, characterName, classId, (value, problem) =>
            {
                ticket = value;
                error = problem;
            });

            if (ticket == null)
            {
                SetStatus(error);
                yield break;
            }

            Connect(ticket);
        }

        private void HandleDisconnected(string reason)
        {
            ShowLogin(true);
            SetStatus(reason);
        }

        private void LeaveWorld()
        {
            bootstrap.Disconnect();
            ShowLogin(true);
            SetStatus("You left the world.");

            if (api != null && api.IsSignedIn)
            {
                LoadCharacters();
            }
        }

        #endregion
    }
}
