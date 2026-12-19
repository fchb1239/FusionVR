using UnityEngine;
using Fusion;

namespace Fusion.VR.Player
{
    /// <summary>
    /// Head/hand pose of one player. Used both as the per-tick input a client sends and as the networked
    /// state the host replicates (Fusion 2 port: the V1 per-limb NetworkTransforms are gone).
    /// If <see cref="frame"/> is valid the positions/rotations are local to that NetworkObject (e.g. a vehicle),
    /// otherwise they are world space.
    /// </summary>
    public struct FusionVRNetworkedPlayerData : INetworkInput
    {
        public NetworkId frame;
        public Vector3 headPosition;
        public Quaternion headRotation;
        public Vector3 leftHandPosition;
        public Quaternion leftHandRotation;
        public Vector3 rightHandPosition;
        public Quaternion rightHandRotation;

        public override string ToString()
        {
            return JsonUtility.ToJson(this);
        }
    }
}
