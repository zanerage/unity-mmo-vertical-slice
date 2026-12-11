using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace MmoSlice
{
    public struct PartyMemberInfo : INetworkSerializable
    {
        public ulong EntityId;
        public FixedString32Bytes Name;
        public int Level;
        public float HealthFraction;
        public float ManaFraction;
        public bool Dead;
        public bool Leader;
        public byte ClassIndex;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref EntityId);
            serializer.SerializeValue(ref Name);
            serializer.SerializeValue(ref Level);
            serializer.SerializeValue(ref HealthFraction);
            serializer.SerializeValue(ref ManaFraction);
            serializer.SerializeValue(ref Dead);
            serializer.SerializeValue(ref Leader);
            serializer.SerializeValue(ref ClassIndex);
        }
    }

    public struct PartySnapshot : INetworkSerializable
    {
        public PartyMemberInfo[] Members;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            if (!serializer.IsReader && Members == null)
            {
                Members = new PartyMemberInfo[0];
            }

            int count = Members != null ? Members.Length : 0;
            serializer.SerializeValue(ref count);

            if (serializer.IsReader)
            {
                Members = new PartyMemberInfo[Mathf.Clamp(count, 0, 16)];
            }

            for (int i = 0; i < Members.Length; i++)
            {
                Members[i].NetworkSerialize(serializer);
            }
        }
    }

    [RequireComponent(typeof(NetEntity))]
    public sealed class PlayerLink : NetworkBehaviour
    {
        #region State

        private static readonly PartyMemberInfo[] emptyParty = new PartyMemberInfo[0];

        private readonly NetworkVariable<int> experience = new NetworkVariable<int>(0, NetworkVariableReadPermission.Owner);
        private readonly NetworkVariable<int> gold = new NetworkVariable<int>(0, NetworkVariableReadPermission.Owner);

        private NetEntity entity;
        private PartyMemberInfo[] party = emptyParty;

        #endregion

        #region Events

        public static event Action<ChatChannel, string, string> ChatReceived;
        public static event Action<IReadOnlyList<PartyMemberInfo>> PartyChanged;
        public static event Action<string> InviteReceived;

        #endregion

        #region Properties

        public static PlayerLink Local { get; private set; }

        public NetEntity Entity => entity;
        public int Experience => experience.Value;
        public int Gold => gold.Value;
        public int ExperienceToNextLevel => ExperienceCurve.RequiredFor(entity.Level);
        public IReadOnlyList<PartyMemberInfo> Party => party;
        public bool InParty => party.Length > 0;
        public string PendingInviteFrom { get; private set; } = string.Empty;

        #endregion

        #region Unity Callbacks

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Local = null;
            ChatReceived = null;
            PartyChanged = null;
            InviteReceived = null;
        }

        private void Awake()
        {
            entity = GetComponent<NetEntity>();
        }

        public override void OnNetworkSpawn()
        {
            if (entity == null)
            {
                entity = GetComponent<NetEntity>();
            }

            party = emptyParty;

            if (IsOwner && IsClient)
            {
                Local = this;
            }
        }

        public override void OnNetworkDespawn()
        {
            if (Local == this)
            {
                Local = null;
            }
        }

        #endregion

        #region Public API

        public void Submit(string rawInput, ChatChannel defaultChannel)
        {
            ChatCommand command = ChatCommandParser.Parse(rawInput, defaultChannel);

            switch (command.Kind)
            {
                case ChatCommandKind.Invalid:
                    ChatReceived?.Invoke(ChatChannel.System, string.Empty, command.Error);
                    break;
                case ChatCommandKind.Message:
                    SendChat(command.Channel, command.Target, command.Text);
                    break;
                default:
                    SendPartyCommand(command.Kind, command.Target);
                    break;
            }
        }

        public void SendChat(ChatChannel channel, string target, string text)
        {
            if (!IsOwner || !IsSpawned || string.IsNullOrEmpty(text))
            {
                return;
            }

            if (text.Length > 512)
            {
                text = text.Substring(0, 512);
            }

            SendChatRpc((byte)channel, ToFixed(target), text);
        }

        public void SendPartyCommand(ChatCommandKind kind, string target)
        {
            if (!IsOwner || !IsSpawned)
            {
                return;
            }

            if (kind == ChatCommandKind.Accept || kind == ChatCommandKind.Decline)
            {
                PendingInviteFrom = string.Empty;
            }

            PartyCommandRpc((byte)kind, ToFixed(target));
        }

        internal void ServerSetProgress(int newExperience, int newGold)
        {
            experience.Value = newExperience;
            gold.Value = newGold;
        }

        internal void ServerDeliver(ChatChannel channel, string sender, string text)
        {
            ReceiveChatRpc((byte)channel, ToFixed(sender), text ?? string.Empty);
        }

        internal void ServerSendParty(PartyMemberInfo[] members)
        {
            PartyStateRpc(new PartySnapshot { Members = members ?? emptyParty });
        }

        internal void ServerSendInvite(string from)
        {
            PartyInviteRpc(ToFixed(from));
        }

        #endregion

        #region Private Methods

        private static FixedString32Bytes ToFixed(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return default;
            }

            return new FixedString32Bytes(value.Length > 24 ? value.Substring(0, 24) : value);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void SendChatRpc(byte channel, FixedString32Bytes target, string text)
        {
            if (GameServer.Instance != null)
            {
                GameServer.Instance.HandleChat(OwnerClientId, (ChatChannel)channel, target.ToString(), text);
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void PartyCommandRpc(byte kind, FixedString32Bytes target)
        {
            if (GameServer.Instance != null)
            {
                GameServer.Instance.HandlePartyCommand(OwnerClientId, (ChatCommandKind)kind, target.ToString());
            }
        }

        [Rpc(SendTo.Owner)]
        private void ReceiveChatRpc(byte channel, FixedString32Bytes sender, string text)
        {
            ChatReceived?.Invoke((ChatChannel)channel, sender.ToString(), text);
        }

        [Rpc(SendTo.Owner)]
        private void PartyStateRpc(PartySnapshot snapshot)
        {
            party = snapshot.Members ?? emptyParty;
            PartyChanged?.Invoke(party);
        }

        [Rpc(SendTo.Owner)]
        private void PartyInviteRpc(FixedString32Bytes from)
        {
            PendingInviteFrom = from.ToString();
            InviteReceived?.Invoke(PendingInviteFrom);
        }

        #endregion
    }
}
