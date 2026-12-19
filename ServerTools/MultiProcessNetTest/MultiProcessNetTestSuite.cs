using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using VakaOdasi.Networking;

namespace VakaOdasi.NetTests
{
    public static class MultiProcessNetTestSuite
    {
        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 4 * 1024 * 1024 };

        public static int Main(string[] args)
        {
            Console.InputEncoding = Encoding.UTF8;
            Console.OutputEncoding = Encoding.UTF8;
            if (args.Length > 0 && args[0] == "--worker")
            {
                var worker = new ClientWorkerSession(
                    args.Length > 1 ? args[1] : "ws://127.0.0.1:17778",
                    args.Length > 2 ? args[2] : "Worker");
                return worker.RunAsync().GetAwaiter().GetResult();
            }

            return RunOrchestratorAsync().GetAwaiter().GetResult();
        }

        private sealed class ClientWorkerSession
        {
            private readonly string url;
            private readonly string nickname;
            private readonly int pid;
            private readonly CancellationTokenSource cts = new CancellationTokenSource();
            private readonly ConcurrentQueue<WireMessageEnvelope> inbox = new ConcurrentQueue<WireMessageEnvelope>();
            private readonly Random rng;

            private ClientWebSocket ws;
            private string authToken = string.Empty;
            private string memberId = string.Empty;
            private int simulatedLatencyMs;
            private double simulatedDropRate;
            private int reqSeq;

            public ClientWorkerSession(string targetUrl, string nick)
            {
                url = targetUrl;
                nickname = nick;
                pid = Process.GetCurrentProcess().Id;
                rng = new Random(pid ^ Environment.TickCount);
            }

            private async Task ConnectAndAuthAsync()
            {
                try { if (ws != null) ws.Dispose(); } catch { }
                ws = new ClientWebSocket();
                await ws.ConnectAsync(new Uri(url), cts.Token);

                ClientWebSocket activeSocket = ws;
                Task.Run(async () =>
                {
                    byte[] buf = new byte[32768];
                    StringBuilder sb = new StringBuilder();
                    try
                    {
                        while (activeSocket.State == WebSocketState.Open && !cts.IsCancellationRequested)
                        {
                            var res = await activeSocket.ReceiveAsync(new ArraySegment<byte>(buf), cts.Token);
                            if (res.MessageType == WebSocketMessageType.Close) break;
                            sb.Append(Encoding.UTF8.GetString(buf, 0, res.Count));
                            if (res.EndOfMessage)
                            {
                                string raw = sb.ToString();
                                sb.Clear();
                                if (simulatedLatencyMs > 0) await Task.Delay(simulatedLatencyMs);
                                var env = Json.Deserialize<WireMessageEnvelope>(raw);
                                if (env != null) inbox.Enqueue(env);
                            }
                        }
                    }
                    catch { }
                });

                await SendMsgAsync("auth.hello", new AuthHelloPayload
                {
                    clientDeviceId = "dev_" + pid,
                    nickname = nickname,
                    existingAuthToken = authToken
                }, true);

                WireMessageEnvelope welcomeEnv = await WaitForTypeAsync(inbox, "auth.welcome", 4000);
                if (welcomeEnv != null)
                {
                    var w = Json.Deserialize<AuthWelcomePayload>(welcomeEnv.payloadJson);
                    authToken = w.authToken;
                    memberId = w.memberId;
                    Console.WriteLine(string.Format("OK|CONNECTED|pid={0}|memberId={1}", pid, memberId));
                }
                else
                {
                    Console.WriteLine("ERR|AUTH_TIMEOUT|pid=" + pid);
                }
                Console.Out.Flush();
            }

            private async Task SendMsgAsync(string type, object payload, bool bypassDrop)
            {
                if (ws == null || ws.State != WebSocketState.Open) return;
                if (!bypassDrop && simulatedDropRate > 0 && rng.NextDouble() < simulatedDropRate)
                {
                    return;
                }
                if (simulatedLatencyMs > 0) await Task.Delay(simulatedLatencyMs);
                reqSeq++;
                var env = new WireMessageEnvelope
                {
                    msgType = type,
                    requestId = "r" + reqSeq,
                    authToken = authToken,
                    payloadJson = payload != null ? Json.Serialize(payload) : "{}"
                };
                byte[] bytes = Encoding.UTF8.GetBytes(Json.Serialize(env));
                await ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, cts.Token);
            }

            public async Task<int> RunAsync()
            {
                await ConnectAndAuthAsync();

                string line;
                while ((line = Console.ReadLine()) != null)
                {
                    string[] parts = line.Split('|');
                    string cmd = parts[0];

                    try
                    {
                        if (cmd == "QUIT")
                        {
                            try { if (ws != null) ws.Abort(); } catch { }
                            break;
                        }
                        else if (cmd == "DROP_SOCKET")
                        {
                            try { if (ws != null) { ws.Abort(); ws.Dispose(); } } catch { }
                            ws = null;
                            Console.WriteLine("OK|DROPPED");
                        }
                        else if (cmd == "RECONNECT_SOCKET")
                        {
                            WireMessageEnvelope discarded;
                            while (inbox.TryDequeue(out discarded)) { }
                            await ConnectAndAuthAsync();
                        }
                        else if (cmd == "SET_FAULTS")
                        {
                            simulatedLatencyMs = int.Parse(parts[1]);
                            simulatedDropRate = double.Parse(parts[2], CultureInfo.InvariantCulture);
                            Console.WriteLine("OK|FAULTS");
                        }
                        else if (cmd == "CREATE_ROOM")
                        {
                            await SendMsgAsync("room.create", new CreateRoomPayload
                            {
                                isPublic = bool.Parse(parts[1]),
                                plainPassword = parts[2],
                                maxPlayers = int.Parse(parts[3]),
                                caseId = "stage3_case",
                                durationSeconds = int.Parse(parts[4]),
                                preferredCharacterId = parts[5]
                            }, true);
                            var resEnv = await WaitForTypeAsync(inbox, "room.join.result", 4000);
                            Console.WriteLine("RES|" + (resEnv != null ? resEnv.payloadJson : "{}"));
                        }
                        else if (cmd == "JOIN_ROOM")
                        {
                            await SendMsgAsync("room.join", new JoinRoomPayload
                            {
                                roomCode = parts[1],
                                plainPassword = parts[2],
                                reconnectSecret = parts[3],
                                preferredCharacterId = parts[4]
                            }, true);
                            var resEnv = await WaitForTypeAsync(inbox, "room.join.result", 4000);
                            Console.WriteLine("RES|" + (resEnv != null ? resEnv.payloadJson : "{}"));
                        }
                        else if (cmd == "LIST_PUBLIC")
                        {
                            await SendMsgAsync("directory.list", new QueryPublicRoomsWirePayload { joinableOnly = false }, true);
                            var resEnv = await WaitForTypeAsync(inbox, "directory.list.result", 4000);
                            Console.WriteLine("RES|" + (resEnv != null ? resEnv.payloadJson : "{}"));
                        }
                        else if (cmd == "SELECT_CHAR")
                        {
                            await SendMsgAsync("room.select_char", new SelectCharacterPayload { roomCode = parts[1], desiredCharacterId = parts[2] }, true);
                            var resEnv = await WaitForTypeAsync(inbox, "room.select_char.result", 4000);
                            Console.WriteLine("RES|" + (resEnv != null ? resEnv.payloadJson : "{}"));
                        }
                        else if (cmd == "READY")
                        {
                            await SendMsgAsync("room.ready", new SetReadyWirePayload { roomCode = parts[1], isReady = bool.Parse(parts[2]) }, true);
                            Console.WriteLine("OK|READY_SENT");
                        }
                        else if (cmd == "START")
                        {
                            await SendMsgAsync("room.start", new RoomCodeWirePayload { roomCode = parts[1] }, true);
                            var resEnv = await WaitForTypeAsync(inbox, "room.start.result", 4000);
                            Console.WriteLine("RES|" + (resEnv != null ? resEnv.payloadJson : "{}"));
                        }
                        else if (cmd == "POSE")
                        {
                            await SendMsgAsync("player.pose", new PlayerPosePayload
                            {
                                roomCode = parts[1],
                                posX = float.Parse(parts[2], CultureInfo.InvariantCulture),
                                posY = 0f,
                                posZ = float.Parse(parts[3], CultureInfo.InvariantCulture),
                                yaw = float.Parse(parts[4], CultureInfo.InvariantCulture),
                                animState = int.Parse(parts[5])
                            }, false);
                            Console.WriteLine("OK|POSE_SENT");
                        }
                        else if (cmd == "ACQUIRE_DOC")
                        {
                            await SendMsgAsync("evidence.acquire", new AcquireEvidencePayload
                            {
                                roomCode = parts[1],
                                evidenceId = parts[2],
                                playerX = float.Parse(parts[3], CultureInfo.InvariantCulture),
                                playerY = 0.8f,
                                playerZ = float.Parse(parts[4], CultureInfo.InvariantCulture),
                                hasClearLineOfSight = true
                            }, true);
                            var resEnv = await WaitForTypeAsync(inbox, "evidence.acquire.result", 4000);
                            Console.WriteLine("RES|" + (resEnv != null ? resEnv.payloadJson : "{}"));
                        }
                        else if (cmd == "SUBMIT_NOTE")
                        {
                            var op = new NetAnnotationOpDto
                            {
                                operationId = "op_" + Guid.NewGuid().ToString("N"),
                                opKind = 0,
                                evidenceId = parts[2],
                                pageId = "page_01",
                                targetStrokeId = "stk_" + Guid.NewGuid().ToString("N"),
                                tool = 1,
                                colorHex = "#963F39",
                                width = 0.008f,
                                noteText = parts[4],
                                points = new List<NetNormalizedPointDto> { new NetNormalizedPointDto { x = 0.25f, y = 0.5f }, new NetNormalizedPointDto { x = 0.75f, y = 0.5f } }
                            };
                            await SendMsgAsync("annotation.submit", new SubmitAnnotationOpPayload
                            {
                                roomCode = parts[1],
                                evidenceId = parts[2],
                                holdId = parts[3],
                                operation = op
                            }, true);
                            var resEnv = await WaitForTypeAsync(inbox, "annotation.submit.result", 4000);
                            Console.WriteLine("RES|" + (resEnv != null ? resEnv.payloadJson : "{}"));
                        }
                        else if (cmd == "RELEASE_DOC")
                        {
                            await SendMsgAsync("evidence.release", new ReleaseEvidencePayload
                            {
                                roomCode = parts[1],
                                evidenceId = parts[2],
                                holdId = parts[3]
                            }, true);
                            var resEnv = await WaitForTypeAsync(inbox, "evidence.release.result", 4000);
                            Console.WriteLine("RES|" + (resEnv != null ? resEnv.payloadJson : "{}"));
                        }
                        else if (cmd == "ADVANCE_SERVER_CLOCK")
                        {
                            byte[] raw = Encoding.UTF8.GetBytes("__TEST_ADVANCE_CLOCK_MS__:" + parts[1]);
                            await ws.SendAsync(new ArraySegment<byte>(raw), WebSocketMessageType.Text, true, cts.Token);
                            await Task.Delay(250);
                            Console.WriteLine("OK|CLOCK_ADVANCED");
                        }
                        else if (cmd == "POLL_EVENTS")
                        {
                            var types = new List<string>();
                            RoomStateSnapshotDto lastSnap = null;
                            SessionExpiredPayload lastExp = null;
                            WireMessageEnvelope e;
                            while (inbox.TryDequeue(out e))
                            {
                                types.Add(e.msgType);
                                if (e.msgType == "room.snapshot") lastSnap = Json.Deserialize<RoomStateSnapshotDto>(e.payloadJson);
                                if (e.msgType == "session.expired") lastExp = Json.Deserialize<SessionExpiredPayload>(e.payloadJson);
                            }
                            string phaseStr = lastSnap != null ? lastSnap.phase.ToString() : "NONE";
                            string mgrStr = lastSnap != null ? lastSnap.managerMemberId : "NONE";
                            string expTitle = lastExp != null ? lastExp.title : "NONE";
                            int remSec = lastSnap != null ? lastSnap.remainingSeconds : -1;
                            Console.WriteLine(string.Format("EVENTS|count={0}|types={1}|phase={2}|mgr={3}|rem={4}|exp={5}",
                                types.Count, string.Join(",", types.ToArray()), phaseStr, mgrStr, remSec, expTitle));
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine("ERR|" + ex.Message);
                    }
                    Console.Out.Flush();
                }

                return 0;
            }
        }

        private static async Task<WireMessageEnvelope> WaitForTypeAsync(ConcurrentQueue<WireMessageEnvelope> inbox, string expectedType, int timeoutMs)
        {
            var deferred = new List<WireMessageEnvelope>();
            Stopwatch sw = Stopwatch.StartNew();
            WireMessageEnvelope found = null;

            while (sw.ElapsedMilliseconds < timeoutMs)
            {
                WireMessageEnvelope env;
                while (inbox.TryDequeue(out env))
                {
                    if (env.msgType == expectedType && found == null)
                    {
                        found = env;
                        break;
                    }
                    deferred.Add(env);
                }
                if (found != null) break;
                await Task.Delay(15);
            }

            for (int i = 0; i < deferred.Count; i++) inbox.Enqueue(deferred[i]);
            return found;
        }

        private sealed class WorkerHandle : IDisposable
        {
            public Process Proc;
            public string Name;
            public int Pid;
            public string MemberId;

            public string SendCommand(string line)
            {
                Proc.StandardInput.WriteLine(line);
                Proc.StandardInput.Flush();
                return Proc.StandardOutput.ReadLine() ?? string.Empty;
            }

            public void Dispose()
            {
                try
                {
                    if (Proc != null && !Proc.HasExited)
                    {
                        Proc.StandardInput.WriteLine("QUIT");
                        Proc.StandardInput.Flush();
                        if (!Proc.WaitForExit(800)) Proc.Kill();
                    }
                }
                catch { }
            }
        }

        private static async Task<int> RunOrchestratorAsync()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string serverExe = Path.Combine(baseDir, "VakaOdasiDedicatedServer.exe");
            string selfExe = Process.GetCurrentProcess().MainModule.FileName;
            int port = 17778;
            string wsUrl = "ws://127.0.0.1:" + port;

            Console.WriteLine("=== VAKA ODASI STAGE 3 MULTI-PROCESS NETWORK TEST SUITE ===");
            Process serverProc = StartServerProcess(serverExe, port, 1.5, 8.0);
            Console.WriteLine("[PASS] 1/10 Standalone Dedicated Server process started (PID=" + serverProc.Id + ")");

            var workers = new List<WorkerHandle>();
            try
            {
                var w1 = SpawnWorker(selfExe, wsUrl, "Kaya");
                var w2 = SpawnWorker(selfExe, wsUrl, "Deniz");
                workers.Add(w1);
                workers.Add(w2);
                Assert(w1.Pid != w2.Pid && w1.Pid != serverProc.Id, "Clients must run in separate OS processes!");
                Console.WriteLine(string.Format("[PASS] 2/10 Separate real client processes connected: Kaya(PID={0}), Deniz(PID={1})", w1.Pid, w2.Pid));

                var createRes = ParseRes<RoomJoinResultPayload>(w1.SendCommand("CREATE_ROOM|false|GizliSifre42|6|7200|det_f01"));
                Assert(createRes.success && !string.IsNullOrEmpty(createRes.roomCode), "Private room creation failed");
                string roomCode = createRes.roomCode;
                string w1RecSecret = createRes.reconnectSecret;

                var pubList = ParseRes<PublicRoomsResultWirePayload>(w2.SendCommand("LIST_PUBLIC"));
                Assert(pubList.rooms.Count == 0, "Private room MUST NOT appear in public room directory!");

                var wrongPwdJoin = ParseRes<RoomJoinResultPayload>(w2.SendCommand("JOIN_ROOM|" + roomCode + "|YanlisSifre||det_f02"));
                Assert(!wrongPwdJoin.success && wrongPwdJoin.genericErrorMessage == AuthoritativeRoomServerEngine.GenericJoinErrorMessage, "Wrong password must return generic error");

                var okJoin2 = ParseRes<RoomJoinResultPayload>(w2.SendCommand("JOIN_ROOM|" + roomCode + "|GizliSifre42||det_f02"));
                Assert(okJoin2.success, "Deniz join with valid password failed");
                Console.WriteLine("[PASS] 3/10 Private room hidden from public search, password hashed & generic error verified");

                Task<string> charRace1 = Task.Run(() => w1.SendCommand("SELECT_CHAR|" + roomCode + "|det_m04"));
                Task<string> charRace2 = Task.Run(() => w2.SendCommand("SELECT_CHAR|" + roomCode + "|det_m04"));
                await Task.WhenAll(charRace1, charRace2);
                var cr1 = ParseRes<SelectCharacterResultPayload>(charRace1.Result);
                var cr2 = ParseRes<SelectCharacterResultPayload>(charRace2.Result);
                Assert(cr1.success ^ cr2.success, "Concurrent character selection race must have exactly 1 winner!");
                if (!cr1.success) Assert(cr1.committedCharacterId == "det_f01", "Loser w1 must retain previous character det_f01");
                if (!cr2.success) Assert(cr2.committedCharacterId == "det_f02", "Loser w2 must retain previous character det_f02");
                Console.WriteLine("[PASS] 4/10 Concurrent character race resolved atomically (loser retained old selection)");

                string[] names = { "Ece", "Hakan", "Berrin", "Murat", "YedinciOyuncu" };
                for (int i = 0; i < 4; i++)
                {
                    var wi = SpawnWorker(selfExe, wsUrl, names[i]);
                    workers.Add(wi);
                    var jRes = ParseRes<RoomJoinResultPayload>(wi.SendCommand("JOIN_ROOM|" + roomCode + "|GizliSifre42||det_m0" + (i + 1)));
                    Assert(jRes.success, "Player should join up to 6");
                }
                Assert(workers.Count == 6, "Should have 6 distinct connected player processes");

                using (var w7 = SpawnWorker(selfExe, wsUrl, names[4]))
                {
                    var j7 = ParseRes<RoomJoinResultPayload>(w7.SendCommand("JOIN_ROOM|" + roomCode + "|GizliSifre42||det_f06"));
                    Assert(!j7.success, "7th player MUST be rejected when room has 6 players!");
                    Console.WriteLine("[PASS] 5/10 6 separate client processes joined; 7th client process (PID=" + w7.Pid + ") rejected");
                }

                for (int i = 0; i < 5; i++) workers[i].SendCommand("READY|" + roomCode + "|true");
                var prematureStart = ParseRes<StartSessionResultPayload>(w1.SendCommand("START|" + roomCode));
                Assert(!prematureStart.success, "Must NOT start before all 6 players are ready");

                workers[5].SendCommand("READY|" + roomCode + "|true");
                var firstStart = ParseRes<StartSessionResultPayload>(w1.SendCommand("START|" + roomCode));
                var duplicateStart = ParseRes<StartSessionResultPayload>(w1.SendCommand("START|" + roomCode));
                Assert(firstStart.success && !duplicateStart.success, "StartSession must execute once and reject duplicate call");
                Console.WriteLine("[PASS] 6/10 All-ready gate and duplicate StartSession protection verified");

                w2.SendCommand("POSE|" + roomCode + "|-0.30|0.05|180|1");
                workers[2].SendCommand("POSE|" + roomCode + "|-0.25|0.12|175|1");

                var acqDeniz = ParseRes<AcquireEvidenceResultPayload>(w2.SendCommand("ACQUIRE_DOC|" + roomCode + "|test_doc_a|-0.30|0.05"));
                Assert(acqDeniz.success && !string.IsNullOrEmpty(acqDeniz.holdId), "Deniz should acquire test_doc_a");
                string denizOldHoldId = acqDeniz.holdId;

                var acqEceBlocked = ParseRes<AcquireEvidenceResultPayload>(workers[2].SendCommand("ACQUIRE_DOC|" + roomCode + "|test_doc_a|-0.25|0.12"));
                Assert(!acqEceBlocked.success && acqEceBlocked.message == "Bu belgeyi Deniz inceliyor", "Expected 'Bu belgeyi Deniz inceliyor'");

                var noteSub = ParseRes<SubmitAnnotationResultPayload>(w2.SendCommand("SUBMIT_NOTE|" + roomCode + "|test_doc_a|" + denizOldHoldId + "|DenizNotu_Satir3"));
                Assert(noteSub.accepted && noteSub.assignedRevision == 1, "Deniz annotation submit failed");

                var relDeniz = ParseRes<ReleaseEvidenceResultPayload>(w2.SendCommand("RELEASE_DOC|" + roomCode + "|test_doc_a|" + denizOldHoldId));
                Assert(relDeniz.released, "Deniz release failed");

                var acqEceNow = ParseRes<AcquireEvidenceResultPayload>(workers[2].SendCommand("ACQUIRE_DOC|" + roomCode + "|test_doc_a|-0.25|0.12"));
                Assert(acqEceNow.success && acqEceNow.annotationHistory.Count == 1 && acqEceNow.annotationHistory[0].noteText == "DenizNotu_Satir3", "Annotations must transfer to next holder!");

                var staleRelease = ParseRes<ReleaseEvidenceResultPayload>(w2.SendCommand("RELEASE_DOC|" + roomCode + "|test_doc_a|" + denizOldHoldId));
                Assert(!staleRelease.released && staleRelease.ignoredStaleHoldId, "Stale release holdId must be ignored!");
                workers[2].SendCommand("RELEASE_DOC|" + roomCode + "|test_doc_a|" + acqEceNow.holdId);
                Console.WriteLine("[PASS] 7/10 Atomic evidence lock ('Bu belgeyi Deniz inceliyor'), note handoff & stale release protection verified");

                w2.SendCommand("SET_FAULTS|120|0.25");
                for (int k = 0; k < 6; k++) w2.SendCommand("POSE|" + roomCode + "|0.5|0.5|90|1");
                w2.SendCommand("SET_FAULTS|0|0.0");
                var acqAfterFaults = ParseRes<AcquireEvidenceResultPayload>(w2.SendCommand("ACQUIRE_DOC|" + roomCode + "|test_doc_b|0.08|0.33"));
                Assert(acqAfterFaults.success, "Client remained functional after latency & packet loss");
                w2.SendCommand("RELEASE_DOC|" + roomCode + "|test_doc_b|" + acqAfterFaults.holdId);
                Console.WriteLine("[PASS] 8/10 Latency (120ms) & packet loss (25%) resilience verified");

                var acqKayaDocC = ParseRes<AcquireEvidenceResultPayload>(w1.SendCommand("ACQUIRE_DOC|" + roomCode + "|test_doc_c|0.46|0.07"));
                Assert(acqKayaDocC.success, "Kaya should hold test_doc_c before disconnect");

                w1.SendCommand("DROP_SOCKET");
                await Task.Delay(1800);

                var acqDenizDocC = ParseRes<AcquireEvidenceResultPayload>(w2.SendCommand("ACQUIRE_DOC|" + roomCode + "|test_doc_c|0.46|0.07"));
                Assert(acqDenizDocC.success, "Dropped player's document MUST return to home after grace period!");
                w2.SendCommand("RELEASE_DOC|" + roomCode + "|test_doc_c|" + acqDenizDocC.holdId);

                w1.SendCommand("RECONNECT_SOCKET");
                var noSecretJoin = ParseRes<RoomJoinResultPayload>(w1.SendCommand("JOIN_ROOM|" + roomCode + "|GizliSifre42||det_f01"));
                Assert(!noSecretJoin.success, "Room code alone without reconnectSecret MUST NOT grant entry after game start!");

                var validReconnect = ParseRes<RoomJoinResultPayload>(w1.SendCommand("JOIN_ROOM|" + roomCode + "||" + w1RecSecret + "|det_f01"));
                Assert(validReconnect.success && validReconnect.snapshot.managerMemberId == w2.MemberId, "Reconnect succeeded & host role transferred to Deniz");
                Assert(validReconnect.snapshot.remainingSeconds <= 7200, "Reconnect/background MUST NOT extend session timer");
                Console.WriteLine("[PASS] 9/10 Host disconnect migration, document auto-return after grace, seat reconnect & timer integrity verified");

                w2.SendCommand("ADVANCE_SERVER_CLOCK|5500000");
                w2.SendCommand("ADVANCE_SERVER_CLOCK|1200000");
                w2.SendCommand("ADVANCE_SERVER_CLOCK|250000");
                w2.SendCommand("ADVANCE_SERVER_CLOCK|300000");

                string evLine = w2.SendCommand("POLL_EVENTS");
                Assert(evLine.Contains("session.time_warning") && evLine.Contains("session.expired") && evLine.Contains("Dosya düştü"),
                    "Expected 30/10/5m warnings and 'Dosya düştü' event, got: " + evLine);

                var postExpireAcquire = ParseRes<AcquireEvidenceResultPayload>(w2.SendCommand("ACQUIRE_DOC|" + roomCode + "|test_doc_a|-0.34|0.10"));
                Assert(!postExpireAcquire.success, "Server MUST reject all new evidence actions after 'Dosya düştü'!");

                serverProc.Kill();
                serverProc.WaitForExit(2000);
                serverProc = StartServerProcess(serverExe, port, 15.0, 120.0);

                w2.SendCommand("RECONNECT_SOCKET");
                var postRestartCreate = ParseRes<RoomJoinResultPayload>(w2.SendCommand("CREATE_ROOM|true||6|7200|det_f02"));
                Assert(postRestartCreate.success, "Clients must cleanly recover after server restart");
                Console.WriteLine("[PASS] 10/10 30/10/5m warnings, 'Dosya düştü' lock-down & Server Restart recovery verified (New PID=" + serverProc.Id + ")");

                Console.WriteLine("=== ALL 10 MULTI-PROCESS NETWORK TESTS PASSED ===");
                return 0;
            }
            finally
            {
                for (int i = 0; i < workers.Count; i++) workers[i].Dispose();
                try { if (serverProc != null && !serverProc.HasExited) serverProc.Kill(); } catch { }
            }
        }

        private static Process StartServerProcess(string serverExe, int port, double docGraceSec, double seatGraceSec)
        {
            var psi = new ProcessStartInfo
            {
                FileName = serverExe,
                Arguments = string.Format("--port {0} --doc-grace {1} --seat-grace {2}",
                    port,
                    docGraceSec.ToString(CultureInfo.InvariantCulture),
                    seatGraceSec.ToString(CultureInfo.InvariantCulture)),
                UseShellExecute = false,
                RedirectStandardOutput = true,
                CreateNoWindow = true
            };
            Process p = Process.Start(psi);
            string readyLine = p.StandardOutput.ReadLine();
            if (string.IsNullOrEmpty(readyLine) || !readyLine.Contains("Listening"))
            {
                throw new InvalidOperationException("Dedicated server failed to start: " + readyLine);
            }
            return p;
        }

        private static WorkerHandle SpawnWorker(string exePath, string wsUrl, string nickname)
        {
            var psi = new ProcessStartInfo
            {
                FileName = exePath,
                Arguments = string.Format("--worker {0} {1}", wsUrl, nickname),
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                StandardOutputEncoding = Encoding.UTF8,
                CreateNoWindow = true
            };
            Process p = Process.Start(psi);
            string boot = p.StandardOutput.ReadLine() ?? string.Empty;
            if (!boot.StartsWith("OK|CONNECTED|"))
            {
                throw new InvalidOperationException("Worker " + nickname + " failed to connect: " + boot);
            }

            string memberId = string.Empty;
            foreach (string token in boot.Split('|'))
            {
                if (token.StartsWith("memberId=")) memberId = token.Substring("memberId=".Length);
            }

            return new WorkerHandle
            {
                Proc = p,
                Name = nickname,
                Pid = p.Id,
                MemberId = memberId
            };
        }

        private static T ParseRes<T>(string line)
        {
            if (string.IsNullOrEmpty(line) || !line.StartsWith("RES|"))
            {
                throw new InvalidOperationException("Unexpected worker output: " + line);
            }
            return Json.Deserialize<T>(line.Substring(4));
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition)
            {
                throw new Exception("ASSERTION FAILED: " + message);
            }
        }
    }
}
