using NUnit.Framework;
using VakaOdasi.Networking;

namespace VakaOdasi.Tests.EditMode
{
    public sealed class Stage3NetworkingEditModeTests
    {
        [Test]
        public void PrivateRoom_IsHiddenFromDirectory_AndEnforcesPasswordAndCapacity6()
        {
            var server = new AuthoritativeRoomServerEngine();
            long t0 = 1_700_000_000_000L;

            var hostAuth = server.Auth.Authenticate(new AuthHelloPayload { nickname = "Kurucu" }, t0);
            var created = server.CreateRoom(hostAuth.authToken, new CreateRoomPayload
            {
                isPublic = false,
                plainPassword = "DogruSifre99",
                maxPlayers = 6,
                durationSeconds = 7200,
                preferredCharacterId = "det_f01"
            }, t0);

            Assert.IsTrue(created.success);
            Assert.AreEqual(0, server.QueryPublicRooms(false).Count);

            // 5 ek oyuncu katılır (toplam 6)
            for (int i = 2; i <= 6; i++)
            {
                var pAuth = server.Auth.Authenticate(new AuthHelloPayload { nickname = "Oyuncu" + i }, t0);
                var badJoin = server.JoinRoom(pAuth.authToken, "ip_" + i, new JoinRoomPayload
                {
                    roomCode = created.roomCode,
                    plainPassword = "Yanlis"
                }, t0);
                Assert.IsFalse(badJoin.success);

                var okJoin = server.JoinRoom(pAuth.authToken, "ip_" + i, new JoinRoomPayload
                {
                    roomCode = created.roomCode,
                    plainPassword = "DogruSifre99"
                }, t0);
                Assert.IsTrue(okJoin.success);
            }

            // 7. oyuncu reddedilir
            var p7 = server.Auth.Authenticate(new AuthHelloPayload { nickname = "Yedinci" }, t0);
            var join7 = server.JoinRoom(p7.authToken, "ip_7", new JoinRoomPayload
            {
                roomCode = created.roomCode,
                plainPassword = "DogruSifre99"
            }, t0);
            Assert.IsFalse(join7.success);
        }

        [Test]
        public void EvidenceAuthority_EnforcesSingleHold_ShowsHolderName_AndIgnoresStaleRelease()
        {
            var server = new AuthoritativeRoomServerEngine();
            long t0 = 1_700_000_000_000L;

            var a1 = server.Auth.Authenticate(new AuthHelloPayload { nickname = "Deniz" }, t0);
            var a2 = server.Auth.Authenticate(new AuthHelloPayload { nickname = "Selin" }, t0);

            var room = server.CreateRoom(a1.authToken, new CreateRoomPayload { isPublic = true, maxPlayers = 6, durationSeconds = 7200 }, t0);
            server.JoinRoom(a2.authToken, "ip2", new JoinRoomPayload { roomCode = room.roomCode }, t0);

            server.SetReady(a1.authToken, room.roomCode, true, t0);
            server.SetReady(a2.authToken, room.roomCode, true, t0);
            Assert.IsTrue(server.StartSession(a1.authToken, room.roomCode, t0).success);

            var win = server.AcquireEvidence(a1.authToken, new AcquireEvidencePayload
            {
                roomCode = room.roomCode,
                evidenceId = "test_doc_a",
                playerX = -0.34f,
                playerY = 0.80f,
                playerZ = 0.10f,
                hasClearLineOfSight = true
            }, t0);
            Assert.IsTrue(win.success);

            var lose = server.AcquireEvidence(a2.authToken, new AcquireEvidencePayload
            {
                roomCode = room.roomCode,
                evidenceId = "test_doc_a",
                playerX = -0.30f,
                playerY = 0.80f,
                playerZ = 0.10f,
                hasClearLineOfSight = true
            }, t0);
            Assert.IsFalse(lose.success);
            Assert.AreEqual("Bu belgeyi Deniz inceliyor", lose.message);

            // Deniz bırakır, Selin alır, sonra Deniz'in eski holdId bırakma mesajı yoksayılır
            Assert.IsTrue(server.ReleaseEvidence(a1.authToken, new ReleaseEvidencePayload { roomCode = room.roomCode, evidenceId = "test_doc_a", holdId = win.holdId }, t0).released);
            var selinHold = server.AcquireEvidence(a2.authToken, new AcquireEvidencePayload
            {
                roomCode = room.roomCode,
                evidenceId = "test_doc_a",
                playerX = -0.30f,
                playerY = 0.80f,
                playerZ = 0.10f,
                hasClearLineOfSight = true
            }, t0);
            Assert.IsTrue(selinHold.success);

            var staleRel = server.ReleaseEvidence(a1.authToken, new ReleaseEvidencePayload { roomCode = room.roomCode, evidenceId = "test_doc_a", holdId = win.holdId }, t0);
            Assert.IsFalse(staleRel.released);
            Assert.IsTrue(staleRel.ignoredStaleHoldId);
        }
    }
}
