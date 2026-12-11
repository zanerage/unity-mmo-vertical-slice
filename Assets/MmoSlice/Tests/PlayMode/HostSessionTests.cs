using System;
using System.Collections;
using System.Collections.Generic;
using MmoSlice.Demo;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MmoSlice.Tests
{
    public sealed class HostSessionTests
    {
        #region Tests

        private const string SceneName = "World";
        private static int heroCounter;

        private string heroName = "Tester";

        private readonly List<string> sayLines = new List<string>();
        private readonly List<string> systemLines = new List<string>();
        private readonly List<CastError> castErrors = new List<CastError>();

        private GameBootstrap bootstrap;
        private GameServer server;
        private NetEntity player;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            sayLines.Clear();
            systemLines.Clear();
            castErrors.Clear();
            heroName = "Tester" + (char)('a' + heroCounter++ % 26);

            if (NetworkManager.Singleton != null)
            {
                UnityEngine.Object.Destroy(NetworkManager.Singleton.gameObject);
                yield return null;
            }

            yield return SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Single);
            yield return null;

            bootstrap = GameBootstrap.Instance;
            server = GameServer.Instance;
            Assert.IsNotNull(bootstrap, "The World scene has no GameBootstrap.");
            Assert.IsNotNull(server, "The World scene has no GameServer.");

            PlayerLink.ChatReceived += HandleChat;
            NetEntity.CastFailed += HandleCastFailed;
            yield return StartHost();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            PlayerLink.ChatReceived -= HandleChat;
            NetEntity.CastFailed -= HandleCastFailed;

            if (PlayerController.Instance != null)
            {
                PlayerController.Instance.ClearMoveOverride();
            }

            if (bootstrap != null)
            {
                bootstrap.Disconnect();
            }

            yield return WaitForShutdown();
        }

        private void HandleChat(ChatChannel channel, string sender, string text)
        {
            if (channel == ChatChannel.Say)
            {
                sayLines.Add(sender + ": " + text);
            }
            else if (channel == ChatChannel.System)
            {
                systemLines.Add(text);
            }
        }

        private void HandleCastFailed(CastError error)
        {
            castErrors.Add(error);
        }

        private IEnumerator StartHost()
        {
            Assert.IsTrue(bootstrap.StartOfflineHost(heroName, "warrior"), "Host did not start.");
            yield return WaitFor(() => NetEntity.LocalPlayer != null && PlayerLink.Local != null, 10f, "local player spawn");
            player = NetEntity.LocalPlayer;
        }

        private static IEnumerator WaitForShutdown()
        {
            float deadline = Time.realtimeSinceStartup + 10f;

            while (NetworkManager.Singleton != null && (NetworkManager.Singleton.IsListening || NetworkManager.Singleton.ShutdownInProgress) && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            yield return null;
        }

        private static IEnumerator WaitFor(Func<bool> condition, float seconds, string what)
        {
            float deadline = Time.realtimeSinceStartup + seconds;

            while (!condition())
            {
                if (Time.realtimeSinceStartup > deadline)
                {
                    Assert.Fail("Timed out waiting for " + what + ".");
                }

                yield return null;
            }
        }

        private IEnumerator WaitTicks(uint ticks)
        {
            uint target = server.Tick + ticks;
            yield return WaitFor(() => server.Tick >= target, 20f, ticks + " server ticks");
        }

        private NetEntity NearestMob(Vector2 from, string mobName)
        {
            NetEntity best = null;

            for (int i = 0; i < NetEntity.All.Count; i++)
            {
                NetEntity candidate = NetEntity.All[i];

                if (candidate.IsPlayer || candidate.IsDead || candidate.Name != mobName)
                {
                    continue;
                }

                if (best == null || (candidate.Position - from).sqrMagnitude < (best.Position - from).sqrMagnitude)
                {
                    best = candidate;
                }
            }

            return best;
        }

        [UnityTest]
        public IEnumerator Host_SpawnsThePlayerInTownAndPopulatesTheCamps()
        {
            ZoneDefinition zone = bootstrap.Database.Zone;
            int expectedMobs = 0;

            for (int i = 0; i < zone.Camps.Length; i++)
            {
                expectedMobs += zone.Camps[i].count;
            }

            yield return WaitFor(() => server.MobCount == expectedMobs, 5f, "mob camps to fill");

            Assert.AreEqual(SessionMode.Host, bootstrap.Mode);
            Assert.AreEqual(heroName, player.Name);
            Assert.IsTrue(player.IsPlayer);
            Assert.IsTrue(player.IsOwner);
            Assert.AreEqual(1, player.Level);
            Assert.AreEqual(player.MaxHealth, player.Health);
            Assert.LessOrEqual((player.Position - zone.SpawnPoint).magnitude, zone.SpawnRadius + 0.5f);
            Assert.AreEqual(1, server.PlayerCount);
            Assert.AreEqual(expectedMobs + 1, NetEntity.All.Count);
        }

        [UnityTest]
        public IEnumerator Movement_InputMovesThePlayerAtClassSpeedOnTheServerTick()
        {
            player.ServerTeleport(new Vector2(0f, -3f));
            yield return WaitTicks(2);

            Vector2 start = player.Position;
            uint startTick = server.Tick;
            PlayerController.Instance.SetMoveOverride(new Vector2(0f, -1f));
            yield return WaitTicks(30);
            PlayerController.Instance.ClearMoveOverride();
            uint moved = server.Tick - startTick;
            Vector2 end = player.Position;
            float perTick = player.Class.MoveSpeed * bootstrap.Database.Settings.TickDelta;

            Assert.AreEqual(0f, end.x - start.x, 0.01f);
            Assert.AreEqual(moved * perTick, start.y - end.y, perTick * 2.5f);

            yield return WaitTicks(5);
            Assert.AreEqual(end.y, player.Position.y, perTick * 2.5f);
        }

        [UnityTest]
        public IEnumerator Movement_ObstaclesStopThePlayer()
        {
            Vector2 pillar = bootstrap.Database.Zone.Circles[0].center;
            float pillarRadius = bootstrap.Database.Zone.Circles[0].radius;
            player.ServerTeleport(pillar + new Vector2(0f, -4f));
            PlayerController.Instance.SetMoveOverride(new Vector2(0f, 1f));
            yield return WaitTicks(45);
            PlayerController.Instance.ClearMoveOverride();

            float minimum = pillarRadius + bootstrap.Database.Settings.EntityRadius;
            Assert.GreaterOrEqual((player.Position - pillar).magnitude, minimum - 0.01f);
            Assert.Less(player.Position.y, pillar.y);
        }

        [UnityTest]
        public IEnumerator Combat_KillingAMobGrantsExperienceAndGold()
        {
            yield return WaitFor(() => NearestMob(player.Position, "Ashfang Wolf") != null, 5f, "wolves to spawn");
            NetEntity wolf = NearestMob(player.Position, "Ashfang Wolf");

            player.ServerTeleport(wolf.Position + new Vector2(1.6f, 0f));
            yield return WaitTicks(2);
            PlayerController.Instance.SetTarget(wolf);
            yield return WaitFor(() => wolf == null || wolf.Health < wolf.MaxHealth, 6f, "auto attack to land");

            PlayerController.Instance.UseAbility(1);
            float manaBefore = player.MaxMana;
            yield return WaitFor(() => player.Mana < manaBefore, 3f, "Heavy Strike to cost mana");
            Assert.Greater(player.CooldownRemaining(1), 0f);

            yield return WaitFor(() => wolf == null || wolf.IsDead, 40f, "the wolf to die");
            yield return WaitFor(() => PlayerLink.Local.Experience > 0, 3f, "experience reward");

            Assert.GreaterOrEqual(PlayerLink.Local.Gold, 1);
            Assert.Less(player.Health, player.MaxHealth + 0.01f);
            Assert.IsTrue(player.IsAlive);
        }

        [UnityTest]
        public IEnumerator Combat_ServerRejectsCastsOnTargetsOutOfRange()
        {
            player.ServerTeleport(new Vector2(0f, -3f));
            yield return WaitTicks(2);
            yield return WaitFor(() => NearestMob(player.Position, "Stone Golem") != null, 5f, "golems to spawn");
            NetEntity golem = NearestMob(player.Position, "Stone Golem");
            float healthBefore = golem.Health;

            player.RequestCast(1, golem);
            yield return WaitFor(() => castErrors.Count > 0, 3f, "the server to answer the cast");

            Assert.AreEqual(CastError.OutOfRange, castErrors[0]);
            Assert.AreEqual(healthBefore, golem.Health);
            Assert.AreEqual(player.MaxMana, player.Mana);
        }

        [UnityTest]
        public IEnumerator Chat_SayIsSanitizedAndDeliveredBack()
        {
            PlayerLink.Local.Submit("  hello   <b>vale</b>  ", ChatChannel.Say);
            yield return WaitFor(() => sayLines.Count > 0, 3f, "the chat line");

            Assert.AreEqual(heroName + ": hello b vale /b", sayLines[0]);
        }

        [UnityTest]
        public IEnumerator Chat_FloodingIsRateLimitedByTheServer()
        {
            for (int i = 0; i < 12; i++)
            {
                PlayerLink.Local.SendChat(ChatChannel.Say, string.Empty, "spam " + i);
            }

            yield return WaitFor(() => systemLines.Contains("You are sending messages too quickly."), 3f, "the rate limit notice");
            yield return WaitTicks(10);

            Assert.AreEqual(bootstrap.Database.Settings.ChatBurst, sayLines.Count);
        }

        [UnityTest]
        public IEnumerator Party_InvitingAnUnknownPlayerIsAnsweredWithAnError()
        {
            PlayerLink.Local.Submit("/invite Nobody", ChatChannel.Say);
            string expected = PartyManager.Describe(PartyResult.TargetNotFound);
            yield return WaitFor(() => systemLines.Contains(expected), 3f, "the party error");

            CollectionAssert.Contains(systemLines, PartyManager.Describe(PartyResult.TargetNotFound));
            Assert.IsFalse(PlayerLink.Local.InParty);
        }

        [UnityTest]
        public IEnumerator Persistence_PositionSurvivesDisconnectAndLogin()
        {
            Vector2 parked = new Vector2(5f, -8f);
            player.ServerTeleport(parked);
            yield return WaitTicks(3);

            bootstrap.Disconnect();
            yield return WaitForShutdown();
            Assert.AreEqual(SessionMode.Idle, bootstrap.Mode);
            Assert.IsTrue(bootstrap.OfflineStore.TryGet(heroName, out CharacterData saved));
            Assert.IsTrue(saved.hasSpawned);

            yield return StartHost();

            Assert.AreEqual(parked.x, player.Position.x, 0.05f);
            Assert.AreEqual(parked.y, player.Position.y, 0.05f);
        }

        #endregion
    }
}
