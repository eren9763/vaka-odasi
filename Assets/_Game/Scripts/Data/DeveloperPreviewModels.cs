using System;

namespace VakaOdasi.Data
{
    public enum JoinCodePreviewState
    {
        None = 0,
        EmptyField = 1,
        InvalidFormat = 2,
        RoomFull = 3,
        RoomExpired = 4,
        ConnectionError = 5
    }

    [Serializable]
    public sealed class PublicRoomSampleRow
    {
        public string RoomCode;
        public string CaseLabel;
        public string Language;
        public int CurrentPlayers;
        public int MaxPlayers;
        public string StatusLabel;
        public bool IsJoinable;
    }

    [Serializable]
    public sealed class LobbySeatPreview
    {
        public int SeatIndex;
        public bool IsOccupied;
        public bool IsLocalPlayer;
        public string Nickname;
        public string CharacterId;
        public bool IsReady;
        public bool MicOffline;
    }

    public static class DeveloperPreviewData
    {
        // Yalnızca geliştirici arayüz önizlemesi için kullanılır; gerçek dava adı üretmez.
        public static PublicRoomSampleRow[] CreateSamplePublicRooms()
        {
            return new[]
            {
                new PublicRoomSampleRow
                {
                    RoomCode = "ORNEK-104",
                    CaseLabel = "Arayüz Örneği · Test Dosyası #1",
                    Language = "TR",
                    CurrentPlayers = 3,
                    MaxPlayers = 6,
                    StatusLabel = "Bekleme Odası",
                    IsJoinable = true
                },
                new PublicRoomSampleRow
                {
                    RoomCode = "ORNEK-208",
                    CaseLabel = "Arayüz Örneği · Test Dosyası #2",
                    Language = "TR",
                    CurrentPlayers = 6,
                    MaxPlayers = 6,
                    StatusLabel = "Dolu",
                    IsJoinable = false
                },
                new PublicRoomSampleRow
                {
                    RoomCode = "ORNEK-315",
                    CaseLabel = "Arayüz Örneği · Test Dosyası #3",
                    Language = "EN",
                    CurrentPlayers = 2,
                    MaxPlayers = 6,
                    StatusLabel = "Bekleme Odası",
                    IsJoinable = true
                }
            };
        }

        public static LobbySeatPreview[] CreateSampleLobbySeats(string localNickname, string localCharacterId, bool includeUnreadyAndReserved)
        {
            var seats = new LobbySeatPreview[6];
            seats[0] = new LobbySeatPreview
            {
                SeatIndex = 0,
                IsOccupied = true,
                IsLocalPlayer = true,
                Nickname = string.IsNullOrWhiteSpace(localNickname) ? "Dedektif" : localNickname,
                CharacterId = string.IsNullOrWhiteSpace(localCharacterId) ? "det_f01" : localCharacterId,
                IsReady = true,
                MicOffline = true
            };

            if (includeUnreadyAndReserved)
            {
                string reserved1 = localCharacterId == "det_m01" ? "det_m02" : "det_m01";
                string reserved2 = localCharacterId == "det_f02" ? "det_f03" : "det_f02";
                seats[1] = new LobbySeatPreview
                {
                    SeatIndex = 1,
                    IsOccupied = true,
                    IsLocalPlayer = false,
                    Nickname = "ÖrnekOyuncu_A",
                    CharacterId = reserved1,
                    IsReady = true,
                    MicOffline = true
                };
                seats[2] = new LobbySeatPreview
                {
                    SeatIndex = 2,
                    IsOccupied = true,
                    IsLocalPlayer = false,
                    Nickname = "ÖrnekOyuncu_B",
                    CharacterId = reserved2,
                    IsReady = false,
                    MicOffline = true
                };
            }

            for (int i = 0; i < seats.Length; i++)
            {
                if (seats[i] == null)
                {
                    seats[i] = new LobbySeatPreview
                    {
                        SeatIndex = i,
                        IsOccupied = false,
                        IsLocalPlayer = false,
                        Nickname = "Boş Koltuk",
                        CharacterId = string.Empty,
                        IsReady = false,
                        MicOffline = true
                    };
                }
            }

            return seats;
        }
    }
}
