using System.Collections.Generic;
using System.Text;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UIElements;

namespace MmoSlice.Demo
{
    public sealed partial class GameUi
    {
        #region State

        private sealed class AbilitySlotUi
        {
            public VisualElement Root;
            public VisualElement Overlay;
            public Label Glyph;
            public Label Timer;
            public int ShownTenths = -1;
            public bool ShownUsable = true;
        }

        private sealed class PartyRow
        {
            public VisualElement Root;
            public Label Name;
            public Bar Health;
            public Bar Mana;
        }

        private const int MaxChatLines = 80;
        private const int MaxPartyRows = 4;

        private readonly StringBuilder statsBuilder = new StringBuilder(256);
        private readonly List<AbilitySlotUi> slots = new List<AbilitySlotUi>();
        private readonly PartyRow[] partyRows = new PartyRow[MaxPartyRows];

        private NetEntity player;
        private PlayerLink link;
        private Label playerName;
        private Bar playerHealth;
        private Bar playerMana;
        private VisualElement targetFrame;
        private Label targetName;
        private Bar targetHealth;
        private NetEntity shownTarget;
        private VisualElement abilityBar;
        private Bar experienceBar;
        private Label experienceLabel;
        private Label goldLabel;
        private ScrollView chatLog;
        private TextField chatField;
        private Label statsLabel;
        private Label toast;
        private VisualElement deathOverlay;
        private VisualElement invitePopup;
        private Label inviteLabel;
        private bool statsVisible = true;
        private float nextStatsAt;
        private float toastUntil;
        private float chatClosedAt = -1f;
        private int shownLevel = -1;
        private int shownExperience = -1;
        private int shownGold = -1;
        private int linkPreset;

        #endregion

        #region Public API

        public void ShowToast(string message, float seconds = 1.6f)
        {
            if (toast == null)
            {
                return;
            }

            toast.text = message;
            toastUntil = Time.unscaledTime + seconds;
            SetVisible(toast, true);
        }

        public void AddChatLine(string richText)
        {
            Label line = new Label(richText);
            line.AddToClassList("chat__line");
            line.pickingMode = PickingMode.Ignore;
            chatLog.Add(line);

            while (chatLog.childCount > MaxChatLines)
            {
                chatLog.RemoveAt(0);
            }

            chatLog.schedule.Execute(() => chatLog.scrollOffset = new Vector2(0f, Mathf.Max(0f, chatLog.contentContainer.layout.height)));
        }

        #endregion

        #region Private Methods

        private void BuildHud()
        {
            VisualElement playerFrame = Box(hud, "frame");
            playerFrame.AddToClassList("frame--player");
            playerName = Text(playerFrame, "frame__name");
            playerHealth = MakeBar(playerFrame, "health", true);
            playerMana = MakeBar(playerFrame, "mana", true);

            VisualElement partyPanel = Box(hud, "party");

            for (int i = 0; i < MaxPartyRows; i++)
            {
                VisualElement row = Box(partyPanel, "frame");
                row.AddToClassList("frame--party");
                PartyRow partyRow = new PartyRow { Root = row, Name = Text(row, "frame__name") };
                partyRow.Health = MakeBar(row, "health", false);
                partyRow.Mana = MakeBar(row, "mana", false);
                partyRows[i] = partyRow;
                SetVisible(row, false);
            }

            targetFrame = Box(hud, "frame");
            targetFrame.AddToClassList("frame--target");
            targetName = Text(targetFrame, "frame__name");
            targetHealth = MakeBar(targetFrame, "enemy", true);
            SetVisible(targetFrame, false);

            VisualElement bottom = Box(hud, "bottom");
            abilityBar = Box(bottom, "abilities");
            VisualElement experienceRow = Box(bottom, "experience");
            experienceBar = MakeBar(experienceRow, "experience", false);
            experienceLabel = Text(experienceRow, "experience__label");
            goldLabel = Text(bottom, "gold");

            VisualElement chat = Box(hud, "chat");
            chatLog = new ScrollView(ScrollViewMode.Vertical);
            chatLog.AddToClassList("chat__log");
            chatLog.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            chatLog.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            chat.Add(chatLog);
            chatField = new TextField { maxLength = 200 };
            chatField.AddToClassList("chat__input");
            chatField.textEdition.placeholder = "Press Enter to chat   /w name   /p   /invite name";
            chatField.RegisterCallback<KeyDownEvent>(HandleChatKey, TrickleDown.TrickleDown);
            chat.Add(chatField);

            VisualElement corner = Box(hud, "corner");
            statsLabel = Text(corner, "stats");
            Press(corner, "Leave world", LeaveWorld, "button button--small");

            Text(hud, "controls", "WASD move    Tab or click target    1-3 abilities\nEnter chat    F1 stats    F2 simulate lag    F3 server ghost");

            toast = Text(hud, "toast");
            SetVisible(toast, false);

            deathOverlay = Box(hud, "death");
            Text(deathOverlay, "death__title", "You were defeated");
            Text(deathOverlay, "death__hint", "Returning to town...");
            SetVisible(deathOverlay, false);

            invitePopup = Box(hud, "invite");
            inviteLabel = Text(invitePopup, "invite__label");
            VisualElement inviteRow = Box(invitePopup, "row");
            Press(inviteRow, "Accept", () => AnswerInvite(true), "button button--primary");
            Press(inviteRow, "Decline", () => AnswerInvite(false));
            SetVisible(invitePopup, false);
        }

        private void BuildAbilitySlots()
        {
            abilityBar.Clear();
            slots.Clear();

            if (player == null)
            {
                return;
            }

            for (int slot = 0; slot < player.AbilitySlots; slot++)
            {
                AbilityDefinition ability = player.GetAbility(slot);

                if (ability == null)
                {
                    continue;
                }

                VisualElement slotRoot = Box(abilityBar, "slot");
                slotRoot.style.borderTopColor = ability.Color;
                slotRoot.style.borderBottomColor = ability.Color;
                slotRoot.style.borderLeftColor = ability.Color;
                slotRoot.style.borderRightColor = ability.Color;
                AbilitySlotUi ui = new AbilitySlotUi { Root = slotRoot };
                ui.Glyph = Text(slotRoot, "slot__glyph", ability.Glyph);
                ui.Glyph.style.color = ability.Color;
                ui.Overlay = Box(slotRoot, "slot__overlay");
                ui.Timer = Text(slotRoot, "slot__timer");
                Text(slotRoot, "slot__key", slot == 0 ? "Auto" : slot.ToString());
                Text(slotRoot, "slot__name", ability.DisplayName);
                slots.Add(ui);
            }
        }

        private void HandleLocalPlayer(NetEntity entity)
        {
            player = entity;
            link = entity != null ? entity.GetComponent<PlayerLink>() : null;
            shownLevel = -1;
            shownExperience = -1;
            shownGold = -1;

            if (entity == null)
            {
                if (bootstrap.Mode == SessionMode.Idle)
                {
                    ShowLogin(true);
                }

                return;
            }

            ShowLogin(false);
            BuildAbilitySlots();
            chatLog.Clear();
            HandlePartyChanged(link.Party);
            SetVisible(invitePopup, false);

            FollowCamera follow = worldCamera != null ? worldCamera.GetComponent<FollowCamera>() : null;

            if (follow != null)
            {
                follow.SnapTo(entity.transform.position);
            }
        }

        private void HandleTargetChanged(NetEntity target)
        {
            shownTarget = target;
            SetVisible(targetFrame, target != null);

            if (target != null)
            {
                targetName.text = target.Name + "   Level " + target.Level;
                targetFrame.EnableInClassList("frame--friendly", target.IsPlayer);
            }
        }

        private void HandleChat(ChatChannel channel, string sender, string text)
        {
            switch (channel)
            {
                case ChatChannel.Say:
                    AddChatLine("<color=#E9E4D4>[Say] " + sender + ": " + text + "</color>");
                    break;
                case ChatChannel.Whisper:
                    string prefix = sender.StartsWith("To ") ? sender : "From " + sender;
                    AddChatLine("<color=#E58FD0>[Whisper] " + prefix + ": " + text + "</color>");
                    break;
                case ChatChannel.Party:
                    AddChatLine("<color=#7FC4FF>[Party] " + sender + ": " + text + "</color>");
                    break;
                default:
                    AddChatLine("<color=#F2C96B>" + text + "</color>");
                    break;
            }
        }

        private void HandleChatKey(KeyDownEvent evt)
        {
            if (evt.keyCode == KeyCode.Escape)
            {
                chatField.value = string.Empty;
                CloseChat();
                evt.StopPropagation();
                return;
            }

            if (evt.keyCode != KeyCode.Return && evt.keyCode != KeyCode.KeypadEnter)
            {
                return;
            }

            string message = chatField.value;
            chatField.value = string.Empty;
            CloseChat();
            evt.StopPropagation();

            if (link != null && message.Trim().Length > 0)
            {
                link.Submit(message, ChatChannel.Say);
            }
        }

        private void CloseChat()
        {
            chatClosedAt = Time.unscaledTime;
            chatField.Blur();
            ReleaseFocus();
            root.schedule.Execute(ReleaseFocus);
        }

        private void HandlePartyChanged(IReadOnlyList<PartyMemberInfo> members)
        {
            int row = 0;

            for (int i = 0; i < members.Count && row < MaxPartyRows; i++)
            {
                PartyMemberInfo member = members[i];

                if (player != null && member.EntityId == player.Id)
                {
                    continue;
                }

                PartyRow partyRow = partyRows[row++];
                SetVisible(partyRow.Root, true);
                string label = (member.Leader ? "* " : string.Empty) + member.Name.ToString() + "   " + member.Level + (member.Dead ? "   (dead)" : string.Empty);

                if (partyRow.Name.text != label)
                {
                    partyRow.Name.text = label;
                }

                partyRow.Health.SetFraction(member.HealthFraction);
                partyRow.Mana.SetFraction(member.ManaFraction);
            }

            for (; row < MaxPartyRows; row++)
            {
                SetVisible(partyRows[row].Root, false);
            }
        }

        private void HandleInvite(string from)
        {
            inviteLabel.text = from + " invites you to a party";
            SetVisible(invitePopup, true);
        }

        private void AnswerInvite(bool accept)
        {
            SetVisible(invitePopup, false);

            if (link != null)
            {
                link.SendPartyCommand(accept ? ChatCommandKind.Accept : ChatCommandKind.Decline, string.Empty);
            }
        }

        private void HandleCastFailed(CastError error)
        {
            ShowToast(CombatRules.Describe(error));
        }

        private void HandleLeveledUp(NetEntity entity)
        {
            if (entity == player)
            {
                ShowToast("Level " + entity.Level + "!", 2.5f);
            }
        }

        private void CycleLinkPreset()
        {
            linkPreset = (linkPreset + 1) % 3;

            switch (linkPreset)
            {
                case 1:
                    LinkSimulation.LatencyMs = 80f;
                    LinkSimulation.JitterMs = 10f;
                    LinkSimulation.LossPercent = 0f;
                    ShowToast("Simulated link: 80 ms each way");
                    break;
                case 2:
                    LinkSimulation.LatencyMs = 150f;
                    LinkSimulation.JitterMs = 30f;
                    LinkSimulation.LossPercent = 5f;
                    ShowToast("Simulated link: 150 ms each way, 5% loss");
                    break;
                default:
                    LinkSimulation.LatencyMs = 0f;
                    LinkSimulation.JitterMs = 0f;
                    LinkSimulation.LossPercent = 0f;
                    ShowToast("Simulated link: off");
                    break;
            }
        }

        private void UpdateHud()
        {
            if (toastUntil > 0f && Time.unscaledTime >= toastUntil)
            {
                toastUntil = 0f;
                SetVisible(toast, false);
            }

            if (player == null || !player.IsSpawned)
            {
                return;
            }

            if (player.Level != shownLevel)
            {
                shownLevel = player.Level;
                ClassDefinition definition = player.Class;
                playerName.text = player.Name + "   Level " + shownLevel + " " + (definition != null ? definition.DisplayName : string.Empty);
                shownExperience = -1;
            }

            playerHealth.Set(player.Health, player.MaxHealth);
            playerMana.Set(player.Mana, player.MaxMana);
            SetVisible(deathOverlay, player.IsDead);

            if (shownTarget != null && shownTarget.IsSpawned)
            {
                targetHealth.Set(shownTarget.Health, shownTarget.MaxHealth);
            }

            UpdateAbilitySlots();

            if (link != null && link.IsSpawned)
            {
                if (link.Experience != shownExperience)
                {
                    shownExperience = link.Experience;
                    int needed = link.ExperienceToNextLevel;
                    experienceBar.SetFraction(needed > 0 ? shownExperience / (float)needed : 0f);
                    experienceLabel.text = "Level " + player.Level + "    " + shownExperience + " / " + needed + " XP";
                }

                if (link.Gold != shownGold)
                {
                    shownGold = link.Gold;
                    goldLabel.text = shownGold + " gold";
                }
            }

            SetVisible(statsLabel, statsVisible);

            if (statsVisible && Time.unscaledTime >= nextStatsAt)
            {
                nextStatsAt = Time.unscaledTime + 0.25f;
                statsLabel.text = BuildStats();
            }
        }

        private void UpdateAbilitySlots()
        {
            int index = 0;

            for (int slot = 0; slot < player.AbilitySlots && index < slots.Count; slot++)
            {
                AbilityDefinition ability = player.GetAbility(slot);

                if (ability == null)
                {
                    continue;
                }

                AbilitySlotUi ui = slots[index++];
                float remaining = slot == 0 ? 0f : player.CooldownRemaining(slot);
                int tenths = Mathf.CeilToInt(remaining * 10f);

                if (tenths != ui.ShownTenths)
                {
                    ui.ShownTenths = tenths;
                    float total = Mathf.Max(ability.Cooldown, Settings().GlobalCooldown);
                    ui.Overlay.style.height = Length.Percent(Mathf.Clamp01(remaining / total) * 100f);
                    ui.Timer.text = tenths > 0 ? (tenths / 10f).ToString("F1") : string.Empty;
                    ui.Root.EnableInClassList("slot--cooling", tenths > 0);
                }

                bool usable = player.Mana >= ability.ManaCost && player.IsAlive;

                if (usable != ui.ShownUsable)
                {
                    ui.ShownUsable = usable;
                    ui.Root.EnableInClassList("slot--disabled", !usable);
                }
            }
        }

        private NetSettings Settings()
        {
            return bootstrap.Database.Settings;
        }

        private string BuildStats()
        {
            NetworkManager manager = NetworkManager.Singleton;
            statsBuilder.Length = 0;
            statsBuilder.Append("NETWORK\n");

            if (manager != null && manager.IsHost)
            {
                GameServer server = GameServer.Instance;
                statsBuilder.Append("Mode            Host (server view)\n");
                statsBuilder.Append("Server tick     ").Append(server != null ? server.Tick : 0).Append('\n');
                statsBuilder.Append("Players         ").Append(server != null ? server.PlayerCount : 0).Append('\n');
                statsBuilder.Append("Entities        ").Append(NetEntity.All.Count).Append('\n');
                statsBuilder.Append("Tick cost       ").Append(server != null ? server.AverageTickMs.ToString("F2") : "0").Append(" ms");
                return statsBuilder.ToString();
            }

            ulong rtt = manager != null && manager.NetworkConfig.NetworkTransport != null
                ? manager.NetworkConfig.NetworkTransport.GetCurrentRtt(NetworkManager.ServerClientId)
                : 0;

            statsBuilder.Append("Mode            Client\n");
            statsBuilder.Append("RTT             ").Append(rtt).Append(" ms\n");
            statsBuilder.Append("Input to ack    ").Append(Mathf.RoundToInt(NetStats.AckDelayMs)).Append(" ms\n");
            statsBuilder.Append("Server tick     ").Append(NetStats.ServerTick).Append('\n');
            statsBuilder.Append("Unacked inputs  ").Append(NetStats.PendingInputs).Append('\n');
            statsBuilder.Append("Reconciliations ").Append(NetStats.Reconciliations);

            if (NetStats.Reconciliations > 0)
            {
                statsBuilder.Append("  (last ").Append(NetStats.LastCorrection.ToString("F2")).Append(" m)");
            }

            statsBuilder.Append('\n');
            statsBuilder.Append("In interest     ").Append(NetEntity.All.Count).Append(" entities\n");
            statsBuilder.Append("Simulated link  ");

            if (LinkSimulation.Active)
            {
                statsBuilder.Append(Mathf.RoundToInt(LinkSimulation.LatencyMs)).Append(" ms, ").Append(Mathf.RoundToInt(LinkSimulation.LossPercent)).Append("% loss");
            }
            else
            {
                statsBuilder.Append("off");
            }

            return statsBuilder.ToString();
        }

        #endregion
    }
}
