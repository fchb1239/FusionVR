using System;
using System.Collections.Generic;

using UnityEngine;

using Fusion;
using Fusion.Sockets;

using Fusion.VR;
using Fusion.VR.Player;

namespace Fusion.VR.Networking
{
    // Fusion 2 port: callbacks updated to the 2.1 INetworkRunnerCallbacks surface, host migration dropped,
    // input is sent every tick (V2 zeroes input that OnInput doesn't set).
    public class FusionVRRunner : MonoBehaviour, INetworkRunnerCallbacks
    {
        // Hooks for game code (Stoneworks vehicle networking) so it needs no second INetworkRunnerCallbacks object.
        public static event Action<NetworkRunner, PlayerRef> PlayerJoined, PlayerLeft;
        public static event Action<NetworkRunner> RunnerShutdown;
        public static event Action<NetworkRunner, List<SessionInfo>> SessionListChanged;
        public static event Action<NetworkRunner, PlayerRef, ReliableKey, byte[]> ReliableReceived;

        public void OnPlayerJoined(NetworkRunner runner, PlayerRef player)
        {
            Debug.Log("Player entered");
            PlayerJoined?.Invoke(runner, player);

            if (!runner.IsRunning)
                return;

            // Host / client-server topologies: the server spawns everyone's avatar. Shared mode: each peer spawns its own.
            bool spawnHere = runner.GameMode == GameMode.Shared ? player == runner.LocalPlayer : runner.IsServer;
            if (!spawnHere)
                return;

            Debug.Log("Spawning player");
            NetworkObject networkedPlayer = runner.Spawn(FusionVRManager.Manager.NetworkedPlayerPrefab, Vector3.zero, Quaternion.identity, player);
            FusionVRManager.Manager.playerCache[player] = networkedPlayer;
        }

        public void OnPlayerLeft(NetworkRunner runner, PlayerRef player)
        {
            PlayerLeft?.Invoke(runner, player);
            if (FusionVRManager.Manager.playerCache.TryGetValue(player, out NetworkObject networkedPlayer))
            {
                runner.Despawn(networkedPlayer);
                FusionVRManager.Manager.playerCache.Remove(player);
            }
        }

        public void OnInput(NetworkRunner runner, NetworkInput input)
        {
            FusionVRManager m = FusionVRManager.Manager;
            if (m == null || m.Head == null)
                return;

            FusionVRNetworkedPlayerData data = new FusionVRNetworkedPlayerData();
            Transform frame = FusionVRManager.PoseFrame;

            if (frame != null)
            {
                // Seated (or otherwise attached): send poses relative to the vehicle so peers re-anchor them.
                data.frame = FusionVRManager.PoseFrameId;
                Quaternion inv = Quaternion.Inverse(frame.rotation);
                data.headPosition = frame.InverseTransformPoint(m.Head.position);
                data.headRotation = inv * m.Head.rotation;
                data.leftHandPosition = frame.InverseTransformPoint(m.LeftHand.position);
                data.leftHandRotation = inv * m.LeftHand.rotation;
                data.rightHandPosition = frame.InverseTransformPoint(m.RightHand.position);
                data.rightHandRotation = inv * m.RightHand.rotation;
            }
            else
            {
                data.headPosition = m.Head.position;
                data.headRotation = m.Head.rotation;
                data.leftHandPosition = m.LeftHand.position;
                data.leftHandRotation = m.LeftHand.rotation;
                data.rightHandPosition = m.RightHand.position;
                data.rightHandRotation = m.RightHand.rotation;
            }

            input.Set(data);
        }

        public void OnInputMissing(NetworkRunner runner, PlayerRef player, NetworkInput input) { }

        public void OnShutdown(NetworkRunner runner, ShutdownReason shutdownReason)
        {
            Debug.Log($"Runner shutdown: {shutdownReason}");
            RunnerShutdown?.Invoke(runner);
            // a late shutdown from an old runner must not clear the manager's *new* runner
            if (FusionVRManager.Manager != null && (FusionVRManager.Manager.Runner == runner || FusionVRManager.Manager.Runner == null))
            {
                FusionVRManager.Manager.playerCache.Clear();
                FusionVRManager.Manager.Runner = null;
                FusionVRManager.SetPoseFrame(null, default);
            }
            Destroy(gameObject);
        }

        public void OnConnectedToServer(NetworkRunner runner) { }
        public void OnDisconnectedFromServer(NetworkRunner runner, NetDisconnectReason reason) { }
        public void OnConnectRequest(NetworkRunner runner, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token) { }
        public void OnConnectFailed(NetworkRunner runner, NetAddress remoteAddress, NetConnectFailedReason reason) { }
#pragma warning disable CS0618 // SimulationMessagePtr is obsolete in 2.x but still part of the interface
        public void OnUserSimulationMessage(NetworkRunner runner, SimulationMessagePtr message) { }
#pragma warning restore CS0618
        public void OnSessionListUpdated(NetworkRunner runner, List<SessionInfo> sessionList) => SessionListChanged?.Invoke(runner, sessionList);
        public void OnCustomAuthenticationResponse(NetworkRunner runner, Dictionary<string, object> data) { }
        // Host migration is not part of this port; with a lost host the session ends (OnShutdown).
        public void OnHostMigration(NetworkRunner runner, HostMigrationToken hostMigrationToken) { }
        public void OnReliableDataReceived(NetworkRunner runner, PlayerRef player, ReliableKey key, ArraySegment<byte> data) { }
        // Fusion 2.1 delivers reliable data through this ReadOnlySpan overload (the ArraySegment ones are legacy).
        public void OnReliableDataReceived(NetworkRunner runner, PlayerRef player, ReliableKey key, ReadOnlySpan<byte> data) => ReliableReceived?.Invoke(runner, player, key, data.ToArray());
        public void OnReliableDataReceived(NetworkRunner runner, PlayerRef player, ArraySegment<byte> data) { }
        public void OnReliableDataProgress(NetworkRunner runner, PlayerRef player, ReliableKey key, float progress) { }
        public void OnObjectEnterAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
        public void OnObjectExitAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
        public void OnSceneLoadDone(NetworkRunner runner) { }
        public void OnSceneLoadStart(NetworkRunner runner) { }
    }
}
