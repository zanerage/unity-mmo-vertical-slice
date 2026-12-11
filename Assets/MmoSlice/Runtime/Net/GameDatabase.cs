using System;
using Unity.Netcode;
using UnityEngine;

namespace MmoSlice
{
    [CreateAssetMenu(menuName = "MMO Slice/Game Database", fileName = "GameDatabase")]
    public sealed class GameDatabase : ScriptableObject
    {
        #region Inspector

        [Header("Settings")]
        [SerializeField, Tooltip("Tick rates, prediction, interest and gameplay tuning.")]
        internal NetSettings settings;

        [SerializeField, Tooltip("The zone every client and the server simulate.")]
        internal ZoneDefinition zone;

        [Header("Content")]
        [SerializeField, Tooltip("Playable classes. The index is sent over the network, so keep the order stable.")]
        internal ClassDefinition[] classes = new ClassDefinition[0];

        [SerializeField, Tooltip("Mob types. The index is sent over the network, so keep the order stable.")]
        internal MobDefinition[] mobs = new MobDefinition[0];

        [Header("Prefabs")]
        [SerializeField, Tooltip("Network prefab spawned for every player.")]
        internal NetworkObject playerPrefab;

        [SerializeField, Tooltip("Network prefab spawned for every mob.")]
        internal NetworkObject mobPrefab;

        #endregion

        #region Properties

        public NetSettings Settings => settings;
        public ZoneDefinition Zone => zone;
        public ClassDefinition[] Classes => classes;
        public MobDefinition[] Mobs => mobs;
        public NetworkObject PlayerPrefab => playerPrefab;
        public NetworkObject MobPrefab => mobPrefab;

        #endregion

        #region Public API

        public int ClassIndex(string classId)
        {
            for (int i = 0; i < classes.Length; i++)
            {
                if (classes[i] != null && classes[i].ClassId == classId)
                {
                    return i;
                }
            }

            return 0;
        }

        public ClassDefinition GetClass(int index)
        {
            return index >= 0 && index < classes.Length ? classes[index] : null;
        }

        public int MobIndex(MobDefinition mob)
        {
            return Array.IndexOf(mobs, mob);
        }

        public MobDefinition GetMob(int index)
        {
            return index >= 0 && index < mobs.Length ? mobs[index] : null;
        }

        #endregion
    }
}
