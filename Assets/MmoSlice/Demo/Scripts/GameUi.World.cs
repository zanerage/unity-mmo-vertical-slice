using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace MmoSlice.Demo
{
    public sealed partial class GameUi
    {
        #region State

        private sealed class Nameplate
        {
            public VisualElement Root;
            public Label Name;
            public VisualElement Track;
            public Bar Health;
            public int ShownLevel = -1;
            public string ShownName;
        }

        private sealed class FloatingText
        {
            public Label Label;
            public Vector3 Origin;
            public float Age;
            public bool Active;
        }

        private readonly Dictionary<NetEntity, Nameplate> nameplates = new Dictionary<NetEntity, Nameplate>();
        private readonly Stack<Nameplate> nameplatePool = new Stack<Nameplate>();
        private readonly List<FloatingText> floatingTexts = new List<FloatingText>();

        #endregion

        #region Private Methods

        private void UpdateWorldLayer()
        {
            if (worldCamera == null || root.panel == null || LoginVisible)
            {
                return;
            }

            IReadOnlyList<NetEntity> entities = NetEntity.All;

            for (int i = 0; i < entities.Count; i++)
            {
                NetEntity entity = entities[i];

                if (!nameplates.TryGetValue(entity, out Nameplate plate))
                {
                    plate = CreateNameplate(entity);
                    nameplates[entity] = plate;
                }

                UpdateNameplate(entity, plate);
            }

            for (int i = 0; i < floatingTexts.Count; i++)
            {
                FloatingText floating = floatingTexts[i];

                if (!floating.Active)
                {
                    continue;
                }

                floating.Age += Time.deltaTime;
                float progress = floating.Age / floatingSeconds;

                if (progress >= 1f)
                {
                    floating.Active = false;
                    SetVisible(floating.Label, false);
                    continue;
                }

                Place(floating.Label, floating.Origin + Vector3.up * (progress * 1.4f));
                floating.Label.style.opacity = 1f - progress * progress;
            }
        }

        private Nameplate CreateNameplate(NetEntity entity)
        {
            Nameplate plate;

            if (nameplatePool.Count > 0)
            {
                plate = nameplatePool.Pop();
                SetVisible(plate.Root, true);
            }
            else
            {
                plate = new Nameplate { Root = Box(worldLayer, "plate") };
                plate.Root.pickingMode = PickingMode.Ignore;
                plate.Name = Text(plate.Root, "plate__name");
                plate.Health = MakeBar(plate.Root, "plate", false);
                plate.Track = plate.Health.Fill.parent;
            }

            plate.ShownLevel = -1;
            plate.ShownName = null;
            plate.Root.EnableInClassList("plate--mob", !entity.IsPlayer);
            plate.Root.EnableInClassList("plate--self", entity == player);
            return plate;
        }

        private void UpdateNameplate(NetEntity entity, Nameplate plate)
        {
            if (!Place(plate.Root, entity.transform.position + Vector3.up * nameplateHeight))
            {
                return;
            }

            string entityName = entity.Name;

            if (entity.Level != plate.ShownLevel || plate.ShownName != entityName)
            {
                plate.ShownLevel = entity.Level;
                plate.ShownName = entityName;
                plate.Name.text = entityName + "  " + entity.Level;
            }

            bool showBar = entity.IsAlive && (entity.HealthFraction < 0.999f || controller.Target == entity);
            SetVisible(plate.Track, showBar);

            if (showBar)
            {
                plate.Health.SetFraction(entity.HealthFraction);
            }

            plate.Root.style.opacity = entity.IsDead ? 0.45f : 1f;
        }

        private bool Place(VisualElement element, Vector3 worldPosition)
        {
            Vector3 viewport = worldCamera.WorldToViewportPoint(worldPosition);
            bool visible = viewport.z > 0f && viewport.x > -0.1f && viewport.x < 1.1f && viewport.y > -0.1f && viewport.y < 1.1f;
            SetVisible(element, visible);

            if (!visible)
            {
                return false;
            }

            Vector2 panelPosition = RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, worldPosition, worldCamera);
            element.style.left = panelPosition.x;
            element.style.top = panelPosition.y;
            return true;
        }

        private void HandleEntityDespawned(NetEntity entity)
        {
            if (nameplates.TryGetValue(entity, out Nameplate plate))
            {
                nameplates.Remove(entity);
                SetVisible(plate.Root, false);
                nameplatePool.Push(plate);
            }
        }

        private void HandleCombatEvent(NetEntity victim, ulong sourceId, float amount, bool critical, bool heal)
        {
            if (victim == null || LoginVisible)
            {
                return;
            }

            bool involvesPlayer = player != null && (victim == player || sourceId == player.Id);
            FloatingText floating = null;

            for (int i = 0; i < floatingTexts.Count; i++)
            {
                if (!floatingTexts[i].Active)
                {
                    floating = floatingTexts[i];
                    break;
                }
            }

            if (floating == null)
            {
                floating = new FloatingText { Label = Text(worldLayer, "floating") };
                floatingTexts.Add(floating);
            }

            floating.Active = true;
            floating.Age = 0f;
            floating.Origin = victim.transform.position + new Vector3(Random.Range(-0.4f, 0.4f), 2.1f, 0f);
            floating.Label.text = (heal ? "+" : string.Empty) + Mathf.RoundToInt(amount) + (critical ? "!" : string.Empty);
            floating.Label.EnableInClassList("floating--heal", heal);
            floating.Label.EnableInClassList("floating--crit", critical && !heal);
            floating.Label.EnableInClassList("floating--taken", !heal && victim == player);
            floating.Label.EnableInClassList("floating--other", !involvesPlayer);
            SetVisible(floating.Label, true);
        }

        #endregion
    }
}
