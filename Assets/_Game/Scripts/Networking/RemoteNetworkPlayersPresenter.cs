using System.Collections.Generic;
using UnityEngine;
using VakaOdasi.Data;
using VakaOdasi.Player;
using VakaOdasi.Room;

namespace VakaOdasi.Networking
{
    /// <summary>
    /// Odadaki diğer gerçek oyuncuları (en fazla 5 uzak oyuncu + 1 yerel oyuncu = 6 kişi)
    /// konum, yön, animasyon, oturma ve eldeki fiziksel belge ile senkronize eder.
    /// Bir oyuncunun belge açması diğer 5 oyuncunun ekranını veya hareketini değiştirmez.
    /// </summary>
    public sealed class RemoteNetworkPlayersPresenter : MonoBehaviour
    {
        private sealed class RemoteAvatarEntry
        {
            public string MemberId;
            public string CharacterId;
            public GameObject Root;
            public DetectiveHumanoidRig Rig;
            public Vector3 TargetPosition;
            public float TargetYaw;
            public string LastHeldEvidenceId = string.Empty;
        }

        [SerializeField] private VakaOdasiNetworkClient networkClient;
        [SerializeField] private CharacterCatalog characterCatalog;
        [SerializeField] private InspectableDocument[] roomDocuments;
        [SerializeField] private RemoteDetectiveTestActor offlineTestActor;

        private readonly Dictionary<string, RemoteAvatarEntry> avatarsByMemberId = new Dictionary<string, RemoteAvatarEntry>();

        public void Configure(
            VakaOdasiNetworkClient client,
            CharacterCatalog catalog,
            InspectableDocument[] docs,
            RemoteDetectiveTestActor testActor)
        {
            if (networkClient != null)
            {
                networkClient.OnRoomSnapshotUpdated -= HandleRoomSnapshot;
                networkClient.OnConnectionLost -= HandleConnectionLost;
            }

            networkClient = client;
            characterCatalog = catalog;
            roomDocuments = docs;
            offlineTestActor = testActor;

            if (networkClient != null)
            {
                networkClient.OnRoomSnapshotUpdated += HandleRoomSnapshot;
                networkClient.OnConnectionLost += HandleConnectionLost;
            }
        }

        private void OnDestroy()
        {
            if (networkClient != null)
            {
                networkClient.OnRoomSnapshotUpdated -= HandleRoomSnapshot;
                networkClient.OnConnectionLost -= HandleConnectionLost;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            foreach (RemoteAvatarEntry entry in avatarsByMemberId.Values)
            {
                if (entry.Root == null) continue;
                entry.Root.transform.position = Vector3.Lerp(entry.Root.transform.position, entry.TargetPosition, Mathf.Clamp01(dt * 12f));
                Quaternion targetRot = Quaternion.Euler(0f, entry.TargetYaw, 0f);
                entry.Root.transform.rotation = Quaternion.Slerp(entry.Root.transform.rotation, targetRot, Mathf.Clamp01(dt * 12f));
            }
        }

        public void ClearAllRemoteAvatars()
        {
            foreach (RemoteAvatarEntry entry in avatarsByMemberId.Values)
            {
                if (entry.Root != null) Destroy(entry.Root);
            }
            avatarsByMemberId.Clear();

            if (offlineTestActor != null)
            {
                offlineTestActor.gameObject.SetActive(true);
            }

            if (roomDocuments != null)
            {
                for (int i = 0; i < roomDocuments.Length; i++)
                {
                    if (roomDocuments[i] != null)
                    {
                        roomDocuments[i].SetRemoteHolderState(string.Empty);
                    }
                }
            }
        }

        private void HandleConnectionLost(string _)
        {
            // Yeniden bağlanma sürecinde son bilinen avatarları koru veya odadan çıkıldıysa temizle
            if (networkClient == null || !networkClient.CanReconnect)
            {
                ClearAllRemoteAvatars();
            }
        }

        private void HandleRoomSnapshot(RoomStateSnapshotDto snap)
        {
            if (snap == null || networkClient == null) return;

            // Canlı ağ odasındayken çevrim dışı test mankenini gizle ki yalnızca gerçek ağ oyuncuları görünsün
            if (offlineTestActor != null)
            {
                offlineTestActor.gameObject.SetActive(false);
            }

            string localId = networkClient.LocalMemberId;
            var activeRemoteIds = new HashSet<string>();

            for (int i = 0; i < snap.members.Count; i++)
            {
                RoomMemberStateDto m = snap.members[i];
                if (m.memberId == localId) continue;

                activeRemoteIds.Add(m.memberId);
                RemoteAvatarEntry entry = GetOrCreateAvatar(m);
                entry.TargetPosition = new Vector3(m.posX, m.posY, m.posZ);
                entry.TargetYaw = m.yaw;
                entry.Root.SetActive(m.isConnected);

                // Belge tutma ve okuma pozu senkronizasyonu
                if (!string.IsNullOrEmpty(m.heldEvidenceId))
                {
                    if (entry.LastHeldEvidenceId != m.heldEvidenceId)
                    {
                        entry.LastHeldEvidenceId = m.heldEvidenceId;
                        entry.Rig.PlayPickUp(m.heldEvidenceId, DetectiveAnimState.Read);
                    }
                }
                else
                {
                    if (!string.IsNullOrEmpty(entry.LastHeldEvidenceId))
                    {
                        entry.LastHeldEvidenceId = string.Empty;
                        entry.Rig.PlayRelease();
                    }
                    else
                    {
                        DetectiveAnimState st = (DetectiveAnimState)Mathf.Clamp(m.animState, 0, 6);
                        if (entry.Rig.CurrentState != st && entry.Rig.CurrentState != DetectiveAnimState.Release)
                        {
                            entry.Rig.SetAnimState(st);
                        }
                    }
                }
            }

            // Ayrılan oyuncuları temizle
            var toRemove = new List<string>();
            foreach (string id in avatarsByMemberId.Keys)
            {
                if (!activeRemoteIds.Contains(id)) toRemove.Add(id);
            }
            for (int i = 0; i < toRemove.Count; i++)
            {
                if (avatarsByMemberId.TryGetValue(toRemove[i], out RemoteAvatarEntry rem) && rem.Root != null)
                {
                    Destroy(rem.Root);
                }
                avatarsByMemberId.Remove(toRemove[i]);
            }

            // Fiziksel belgelerin uzak sahiplik görünümü ("Bu belgeyi Deniz inceliyor" ve masadan kalkması)
            if (roomDocuments != null && snap.evidenceLocks != null)
            {
                for (int i = 0; i < roomDocuments.Length; i++)
                {
                    InspectableDocument doc = roomDocuments[i];
                    if (doc == null) continue;

                    string remoteHolderName = string.Empty;
                    for (int j = 0; j < snap.evidenceLocks.Count; j++)
                    {
                        EvidenceLockStateDto lk = snap.evidenceLocks[j];
                        if (lk.evidenceId == doc.InteractableId &&
                            !string.IsNullOrEmpty(lk.holderMemberId) &&
                            lk.holderMemberId != localId)
                        {
                            remoteHolderName = lk.holderNickname;
                            break;
                        }
                    }
                    doc.SetRemoteHolderState(remoteHolderName);
                }
            }
        }

        private RemoteAvatarEntry GetOrCreateAvatar(RoomMemberStateDto member)
        {
            string charId = string.IsNullOrEmpty(member.characterId) ? "det_m01" : member.characterId;
            DetectiveCharacterDefinition def = characterCatalog != null
                ? characterCatalog.GetById(charId)
                : CharacterCatalog.CreateDefaultRoster()[0];

            if (avatarsByMemberId.TryGetValue(member.memberId, out RemoteAvatarEntry existing))
            {
                if (existing.CharacterId != def.CharacterId)
                {
                    existing.CharacterId = def.CharacterId;
                    existing.Rig.RebuildWithDefinition(def);
                }
                return existing;
            }

            GameObject avatarRoot = new GameObject($"RemotePlayer_{member.nickname}_{member.memberId}");
            avatarRoot.transform.SetParent(transform, false);
            avatarRoot.transform.position = new Vector3(member.posX, member.posY, member.posZ);
            avatarRoot.transform.rotation = Quaternion.Euler(0f, member.yaw, 0f);

            DetectiveHumanoidRig rig = DetectiveHumanoidRig.BuildCharacter(avatarRoot.transform, def);
            var created = new RemoteAvatarEntry
            {
                MemberId = member.memberId,
                CharacterId = def.CharacterId,
                Root = avatarRoot,
                Rig = rig,
                TargetPosition = avatarRoot.transform.position,
                TargetYaw = member.yaw
            };
            avatarsByMemberId[member.memberId] = created;
            return created;
        }
    }
}
