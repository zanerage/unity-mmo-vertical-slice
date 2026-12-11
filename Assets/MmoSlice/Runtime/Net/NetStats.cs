using UnityEngine;

namespace MmoSlice
{
    public static class NetStats
    {
        #region State

        public static float TransportRttMs;
        public static float AckDelayMs;
        public static int Reconciliations;
        public static float LastCorrection;
        public static uint ServerTick;
        public static int SnapshotsReceived;
        public static int InputsSent;
        public static int PendingInputs;

        #endregion

        #region Unity Callbacks

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset()
        {
            TransportRttMs = 0f;
            AckDelayMs = 0f;
            Reconciliations = 0;
            LastCorrection = 0f;
            ServerTick = 0;
            SnapshotsReceived = 0;
            InputsSent = 0;
            PendingInputs = 0;
        }

        #endregion
    }
}
