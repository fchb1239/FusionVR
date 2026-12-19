using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

using Fusion;
using Fusion.VR;
using Fusion.VR.Cosmetics;

using TMPro;

namespace Fusion.VR.Player
{
    // Fusion 2 port notes:
    //  - [Networked(OnChanged=...)] -> [Networked, OnChangedRender(...)] (instance callbacks, render-side).
    //  - Head/hand NetworkTransforms replaced by one networked pose struct the host copies from the player's input.
    //    The *Target transforms are plain transforms that FusionVRInterpolation smooths the visuals towards.
    //  - Colour is Color32, cosmetics go over one RPC per slot (no array RPC).
    public class FusionVRPlayer : NetworkBehaviour
    {
        public static FusionVRPlayer localPlayer;

        public int PlayerId { get; private set; }

        [Header("Objects")]
        public Transform Head;
        public Transform Body;
        public Transform LeftHand;
        public Transform RightHand;

        [Header("Colour Objects")]
        public List<Renderer> renderers = new List<Renderer>();

        [Header("Pose targets (visuals interpolate towards these)")]
        public Transform HeadTarget;
        public Transform LeftHandTarget;
        public Transform RightHandTarget;

        [Header("Cosmetics")]
        public List<PlayerCosmeticSlot> cosmeticSlots = new List<PlayerCosmeticSlot>();

        [Header("Other")]
        public TextMeshPro NameText;
        public bool HideLocalName = true;
        public bool HideLocalPlayer = false;

        [Header("Networked Variables")]
        public bool isLocalPlayer;
        [Networked] public FusionVRNetworkedPlayerData Pose { get; set; }
        [Networked, OnChangedRender(nameof(OnNickNameChanged))]
        public NetworkString<_32> NickName { get; set; }
        [Networked, OnChangedRender(nameof(OnColourChanged))]
        public Color32 Colour { get; set; }
        [Networked, Capacity(10), OnChangedRender(nameof(OnCosmeticsChanged))]
        public NetworkDictionary<NetworkString<_16>, NetworkString<_32>> Cosmetics => default;

        public override void Spawned()
        {
            PlayerId = Object.InputAuthority.PlayerId;

            if (Object.HasInputAuthority)
            {
                localPlayer = this;
                isLocalPlayer = true;
                FusionVRManager.LoadPlayer();

                if (NameText != null)
                    NameText.gameObject.SetActive(!HideLocalName);

                Head.gameObject.SetActive(!HideLocalPlayer);
                Body.gameObject.SetActive(!HideLocalPlayer);
                LeftHand.gameObject.SetActive(!HideLocalPlayer);
                RightHand.gameObject.SetActive(!HideLocalPlayer);
            }

            // Late joiners: OnChangedRender only fires on changes, so apply what is already in the state.
            OnNickNameChanged();
            OnColourChanged();
            OnCosmeticsChanged();

            FusionVRManager.OnPlayerSpawned?.Invoke(this);
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            if (localPlayer == this)
                localPlayer = null;
        }

        public override void FixedUpdateNetwork()
        {
            // The host owns the state; it copies the pose out of the player's input each tick.
            if (Object.HasStateAuthority && GetInput(out FusionVRNetworkedPlayerData data))
                Pose = data;
        }

        private void LateUpdate()
        {
            if (!Object.IsValid)
                return;

            if (Object.HasInputAuthority)
            {
                // Local tracked transforms are the source of truth: no network latency on your own avatar.
                var m = FusionVRManager.Manager;
                Apply(m.Head.position, m.Head.rotation, m.LeftHand.position, m.LeftHand.rotation, m.RightHand.position, m.RightHand.rotation);
                return;
            }

            FusionVRNetworkedPlayerData p = Pose;
            if (p.frame.IsValid && Runner.TryFindObject(p.frame, out NetworkObject frameObj))
            {
                Transform f = frameObj.transform;
                Apply(f.TransformPoint(p.headPosition), f.rotation * p.headRotation,
                      f.TransformPoint(p.leftHandPosition), f.rotation * p.leftHandRotation,
                      f.TransformPoint(p.rightHandPosition), f.rotation * p.rightHandRotation);
            }
            else
            {
                Apply(p.headPosition, p.headRotation, p.leftHandPosition, p.leftHandRotation, p.rightHandPosition, p.rightHandRotation);
            }
        }

        private void Apply(Vector3 hp, Quaternion hr, Vector3 lp, Quaternion lr, Vector3 rp, Quaternion rr)
        {
            HeadTarget.SetPositionAndRotation(hp, hr);
            LeftHandTarget.SetPositionAndRotation(lp, lr);
            RightHandTarget.SetPositionAndRotation(rp, rr);
        }

        public void OnNickNameChanged()
        {
            string n = NickName.Value;
            if (NameText != null)
                NameText.text = n;
            gameObject.name = $"Player ({n})";
        }

        public void OnColourChanged()
        {
            Color c = Colour;
            foreach (Renderer renderer in renderers)
                renderer.material.color = c;
        }

        public void OnCosmeticsChanged()
        {
            foreach (KeyValuePair<NetworkString<_16>, NetworkString<_32>> cosmetic in Cosmetics)
            {
                foreach (PlayerCosmeticSlot slot in cosmeticSlots)
                {
                    if (cosmetic.Key == slot.SlotName)
                    {
                        foreach (Transform t in slot.Slot)
                        {
                            GameObject obj = t.gameObject;
                            obj.SetActive(obj.name == cosmetic.Value);

                            if (t.GetComponentInChildren<Collider>() != null)
                                Debug.LogWarning($"It is not recommended to have a collider on a cosmetic ({obj.name})");
                        }
                        break;
                    }
                }
            }
        }

        [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
        public void RPCSetNickName(string name, RpcInfo info = default)
        {
            NickName = name;
        }

        [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
        public void RPCSetColour(Color32 colour, RpcInfo info = default)
        {
            Colour = colour;
        }

        [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
        public void RPCSetCosmetic(NetworkString<_16> slotName, NetworkString<_32> cosmeticName, RpcInfo info = default)
        {
            if (Cosmetics.ContainsKey(slotName) || Cosmetics.Count < Cosmetics.Capacity)
                Cosmetics.Set(slotName, cosmeticName);
        }

        /// <summary>Sends every slot (V1 sent one array RPC and never advanced its index).</summary>
        public void RPCSetCosmetics(CosmeticSlot[] cosmetics)
        {
            foreach (CosmeticSlot cos in cosmetics)
                RPCSetCosmetic(cos.SlotName, cos.CosmeticName);
        }
    }
}
