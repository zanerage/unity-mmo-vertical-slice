using UnityEngine;

namespace MmoSlice.Demo
{
    public sealed class FollowCamera : MonoBehaviour
    {
        #region Inspector

        [Header("Framing")]
        [SerializeField, Tooltip("Offset from the followed character to the camera.")]
        internal Vector3 offset = new Vector3(0f, 21f, -13.5f);

        [SerializeField, Tooltip("Point above the character's feet the camera looks at.")]
        internal float lookHeight = 1f;

        [SerializeField, Tooltip("How quickly the camera catches up. Higher is tighter.")]
        internal float followSharpness = 9f;

        [Header("Idle View")]
        [SerializeField, Tooltip("Point the camera rests on while no character is in the world.")]
        internal Vector3 idleFocus = Vector3.zero;

        #endregion

        #region State

        private Vector3 focus;
        private bool hasFocus;

        #endregion

        #region Unity Callbacks

        private void LateUpdate()
        {
            NetEntity player = NetEntity.LocalPlayer;
            Vector3 goal = player != null ? player.transform.position : idleFocus;

            if (!hasFocus)
            {
                focus = goal;
                hasFocus = true;
            }

            focus = Vector3.Lerp(focus, goal, 1f - Mathf.Exp(-followSharpness * Time.deltaTime));
            Vector3 lookAt = focus + Vector3.up * lookHeight;
            transform.position = focus + offset;
            transform.rotation = Quaternion.LookRotation(lookAt - transform.position, Vector3.up);
        }

        #endregion

        #region Public API

        public void SnapTo(Vector3 position)
        {
            focus = position;
            hasFocus = true;
        }

        #endregion
    }
}
