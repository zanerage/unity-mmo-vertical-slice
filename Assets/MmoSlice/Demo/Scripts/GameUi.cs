using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace MmoSlice.Demo
{
    public sealed partial class GameUi : MonoBehaviour
    {
        #region Inspector

        [Header("References")]
        [SerializeField, Tooltip("UI Toolkit document everything is built into.")]
        internal UIDocument document;

        [SerializeField, Tooltip("Style sheet with the look of every panel.")]
        internal StyleSheet styleSheet;

        [SerializeField, Tooltip("Starts and stops host, client and server sessions.")]
        internal GameBootstrap bootstrap;

        [SerializeField, Tooltip("Camera used to place nameplates and damage numbers.")]
        internal Camera worldCamera;

        [SerializeField, Tooltip("Local input and targeting.")]
        internal PlayerController controller;

        [Header("World Overlay")]
        [SerializeField, Tooltip("Height above an entity's feet where its nameplate sits.")]
        internal float nameplateHeight = 2.5f;

        [SerializeField, Tooltip("Seconds a damage number floats before it disappears.")]
        internal float floatingSeconds = 0.9f;

        #endregion

        #region State

        private sealed class Bar
        {
            public VisualElement Fill;
            public Label Label;
            private int shownPercent = -1;
            private int shownCurrent = -1;
            private int shownMax = -1;

            public void Set(float current, float max)
            {
                int percent = max > 0f ? Mathf.Clamp(Mathf.CeilToInt(current / max * 100f), 0, 100) : 0;

                if (percent != shownPercent)
                {
                    shownPercent = percent;
                    Fill.style.width = Length.Percent(percent);
                }

                int roundedCurrent = Mathf.CeilToInt(current);
                int roundedMax = Mathf.CeilToInt(max);

                if (Label != null && (roundedCurrent != shownCurrent || roundedMax != shownMax))
                {
                    shownCurrent = roundedCurrent;
                    shownMax = roundedMax;
                    Label.text = roundedCurrent + " / " + roundedMax;
                }
            }

            public void SetFraction(float fraction)
            {
                int percent = Mathf.Clamp(Mathf.CeilToInt(fraction * 100f), 0, 100);

                if (percent != shownPercent)
                {
                    shownPercent = percent;
                    Fill.style.width = Length.Percent(percent);
                }
            }
        }

        private VisualElement root;
        private VisualElement worldLayer;
        private VisualElement hud;
        private VisualElement login;
        private bool built;

        #endregion

        #region Properties

        public bool HudVisible => hud != null && hud.style.display != DisplayStyle.None;
        public bool LoginVisible => login != null && login.style.display != DisplayStyle.None;

        #endregion

        #region Unity Callbacks

        private void Awake()
        {
            if (Application.isBatchMode)
            {
                enabled = false;
            }
        }

        private void Start()
        {
            root = document.rootVisualElement;
            root.styleSheets.Add(styleSheet);
            root.AddToClassList("root");
            root.pickingMode = PickingMode.Ignore;

            worldLayer = Box(root, "layer");
            worldLayer.pickingMode = PickingMode.Ignore;
            hud = Box(root, "layer");
            hud.pickingMode = PickingMode.Ignore;
            login = Box(root, "layer");
            login.AddToClassList("login-backdrop");

            BuildHud();
            BuildLogin();
            built = true;

            hud.Query<Button>().ForEach(button => button.focusable = false);
            VisualElement navigationRoot = root.panel != null ? root.panel.visualTree : root;
            navigationRoot.RegisterCallback<NavigationMoveEvent>(HandleNavigationMove, TrickleDown.TrickleDown);

            NetEntity.LocalPlayerChanged += HandleLocalPlayer;
            NetEntity.EntityDespawned += HandleEntityDespawned;
            NetEntity.CombatEvent += HandleCombatEvent;
            NetEntity.CastFailed += HandleCastFailed;
            NetEntity.LeveledUp += HandleLeveledUp;
            PlayerLink.ChatReceived += HandleChat;
            PlayerLink.PartyChanged += HandlePartyChanged;
            PlayerLink.InviteReceived += HandleInvite;
            bootstrap.Disconnected += HandleDisconnected;
            controller.TargetChanged += HandleTargetChanged;

            ShowLogin(true);
            HandleLocalPlayer(NetEntity.LocalPlayer);
            StartAutoConnect();
        }

        private void OnDestroy()
        {
            if (!built)
            {
                return;
            }

            NetEntity.LocalPlayerChanged -= HandleLocalPlayer;
            NetEntity.EntityDespawned -= HandleEntityDespawned;
            NetEntity.CombatEvent -= HandleCombatEvent;
            NetEntity.CastFailed -= HandleCastFailed;
            NetEntity.LeveledUp -= HandleLeveledUp;
            PlayerLink.ChatReceived -= HandleChat;
            PlayerLink.PartyChanged -= HandlePartyChanged;
            PlayerLink.InviteReceived -= HandleInvite;

            if (bootstrap != null)
            {
                bootstrap.Disconnected -= HandleDisconnected;
            }

            if (controller != null)
            {
                controller.TargetChanged -= HandleTargetChanged;
            }
        }

        private void Update()
        {
            if (!built)
            {
                return;
            }

            UpdateInputBlock();
            UpdateHotkeys();
            UpdateHud();
        }

        private void LateUpdate()
        {
            if (built)
            {
                UpdateWorldLayer();
            }
        }

        #endregion

        #region Private Methods

        private static VisualElement Box(VisualElement parent, string className)
        {
            VisualElement element = new VisualElement();
            element.AddToClassList(className);
            parent.Add(element);
            return element;
        }

        private static Label Text(VisualElement parent, string className, string text = "")
        {
            Label label = new Label(text);
            label.AddToClassList(className);
            label.pickingMode = PickingMode.Ignore;
            parent.Add(label);
            return label;
        }

        private static Button Press(VisualElement parent, string text, Action onClick, string className = "button")
        {
            Button button = new Button(onClick) { text = text };
            string[] classNames = className.Split(' ');

            for (int i = 0; i < classNames.Length; i++)
            {
                button.AddToClassList(classNames[i]);
            }

            parent.Add(button);
            return button;
        }

        private static TextField Field(VisualElement parent, string label, string value, int maxLength, bool password = false)
        {
            TextField field = new TextField(label) { value = value, maxLength = maxLength, isPasswordField = password };
            field.AddToClassList("field");
            parent.Add(field);
            return field;
        }

        private static Bar MakeBar(VisualElement parent, string kind, bool withLabel)
        {
            VisualElement track = Box(parent, "bar");
            track.AddToClassList("bar--" + kind);
            VisualElement fill = Box(track, "bar__fill");
            Label label = withLabel ? Text(track, "bar__label") : null;
            return new Bar { Fill = fill, Label = label };
        }

        private static void SetVisible(VisualElement element, bool visible)
        {
            DisplayStyle wanted = visible ? DisplayStyle.Flex : DisplayStyle.None;

            if (element.style.display != wanted)
            {
                element.style.display = wanted;
            }
        }

        private static bool IsInside(Focusable focused, VisualElement container)
        {
            VisualElement element = focused as VisualElement;

            while (element != null)
            {
                if (element == container)
                {
                    return true;
                }

                element = element.parent;
            }

            return false;
        }

        private void HandleNavigationMove(NavigationMoveEvent evt)
        {
            if (LoginVisible)
            {
                return;
            }

            evt.StopPropagation();
            root.focusController.IgnoreEvent(evt);
        }

        private void ReleaseFocus()
        {
            if (root == null || root.panel == null)
            {
                return;
            }

            Focusable focused = root.panel.focusController.focusedElement;

            if (focused != null)
            {
                focused.Blur();
            }
        }

        private void UpdateInputBlock()
        {
            Focusable focused = root.panel != null ? root.panel.focusController.focusedElement : null;
            bool typing = focused != null && IsInside(focused, chatField);
            PlayerController.InputBlocked = typing || LoginVisible;
        }

        private void UpdateHotkeys()
        {
            Keyboard keyboard = Keyboard.current;

            if (keyboard == null || LoginVisible)
            {
                return;
            }

            if (keyboard.f1Key.wasPressedThisFrame)
            {
                statsVisible = !statsVisible;
            }

            if (keyboard.f2Key.wasPressedThisFrame)
            {
                CycleLinkPreset();
            }

            if (keyboard.f3Key.wasPressedThisFrame)
            {
                WorldFx.ShowServerGhost = !WorldFx.ShowServerGhost;
            }

            bool enter = keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame;

            if (enter && !PlayerController.InputBlocked && Time.unscaledTime - chatClosedAt > 0.2f)
            {
                chatField.Focus();
            }
        }

        #endregion
    }
}
