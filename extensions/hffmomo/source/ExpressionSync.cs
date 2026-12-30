using System;
using System.Collections.Generic;
using System.Globalization;
// BepInEx-free extension build: no external logger required
using UnityEngine;
using Steamworks;
using Multiplayer;
using HFFHairPatch;

namespace HFFMomo.Extension
{
    // HFFMomo expression sync v1.0-local.
    // Custom small protocol on Steam P2P channel 3 (HFF uses 0/1, YxMod ModChannel uses 2).
    // Only the selected gesture/expression mode (an integer) is synced; random blinking is
    // evaluated independently by each installed client. Nailong has no facial driver and is skipped.
    internal sealed class ExpressionSync : MonoBehaviour
    {
        private const string Magic = "HFFE";
        private const byte ProtocolVersion = 1;
        private const byte TypeHello = 1;
        private const byte TypeState = 2;
        private const byte TypeSnapshot = 3;
        private const int Channel = 3;
        private const int HeaderSize = 7;
        private const int EntrySize = 12;
        private const int MaxEntries = 32;
        private const int MaxPacketBytes = 1200;
        private const byte KindKipfel = 0;
        private const byte KindJinmei = 1;
        private const float RefreshInterval = 0.25f;
        private const float HelloInterval = 0.65f;
        private const float SendFailLogInterval = 5f;

        private static ExpressionSync instance;
        private static bool startTried;

        private struct PlayerKey : IEquatable<PlayerKey>
        {
            public ulong SteamId;
            public uint CoopIndex;
            public byte Kind;

            public bool Equals(PlayerKey other) { return SteamId == other.SteamId && CoopIndex == other.CoopIndex && Kind == other.Kind; }
            public override bool Equals(object obj) { return obj is PlayerKey && Equals((PlayerKey)obj); }
            public override int GetHashCode()
            {
                unchecked
                {
                    int h = (int)(SteamId ^ (SteamId >> 32));
                    h = h * 397 ^ (int)CoopIndex;
                    return h * 397 ^ (int)Kind;
                }
            }
        }

        private sealed class DriverBinding
        {
            public MonoBehaviour Driver;
            public KipfelFaceDriver Kipfel;
            public JinmeiFaceDriver Jinmei;
            public byte Kind;
            public PlayerKey Key;
            public bool IsLocal;
        }

        private sealed class StateEntry
        {
            public PlayerKey Key;
            public int Mode;
        }

        private readonly List<DriverBinding> bindings = new List<DriverBinding>();
        private readonly Dictionary<PlayerKey, int> localModes = new Dictionary<PlayerKey, int>();
        private readonly Dictionary<PlayerKey, int> remoteStates = new Dictionary<PlayerKey, int>();
        private readonly Dictionary<PlayerKey, float> remoteUpdatedAt = new Dictionary<PlayerKey, float>();
        private readonly HashSet<ulong> knownRemotePeers = new HashSet<ulong>();
        private readonly HashSet<ulong> syncCapablePeers = new HashSet<ulong>();

        private bool sessionActive;
        private ulong sessionLobby;
        private ulong sessionHost;
        private ulong sessionLocal;
        private bool roleHost;
        private bool helloAcked;
        private bool helloGaveUp;
        private int helloAttempts;
        private float helloStartTime;
        private float nextHelloTime;
        private float nextRefreshTime;
        private float nextFailLogTime;
        private float nextErrorLogTime;

        public static void EnsureStarted()
        {
            if (instance != null) return;
            if (startTried && instance == null) return;
            startTried = true;
            try
            {
                GameObject go = new GameObject("HFFMomo Expression Sync");
                UnityEngine.Object.DontDestroyOnLoad(go);
                instance = go.AddComponent<ExpressionSync>();
                Debug.Log("[HFFMomo.ExprSync] v1.0-local started singleton channel=" + Channel + " scope=installed-clients-only");
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[HFFMomo.ExprSync] startup failed: " + ex);
            }
        }

        public static void Shutdown()
        {
            if (instance == null) return;
            instance.enabled = false;
            if (instance.sessionActive) instance.EndSession("shutdown");
            UnityEngine.Object.Destroy(instance.gameObject);
            instance = null;
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        private void Update()
        {
            try
            {
                Tick();
            }
            catch (Exception ex)
            {
                if (Time.unscaledTime >= nextErrorLogTime)
                {
                    nextErrorLogTime = Time.unscaledTime + 5f;
                    Debug.LogWarning("[HFFMomo.ExprSync] Update error (throttled): " + ex);
                }
            }
        }

        private void Tick()
        {
            NetGame ng = NetGame.instance;
            if (ng == null || !NetGame.isNetStarted)
            {
                if (sessionActive) EndSession("network stopped");
                return;
            }
            NetTransportSteam transport = ng.transport as NetTransportSteam;
            if (transport == null || !transport.lobbyID.IsValid()) return;
            CSteamID owner = SteamMatchmaking.GetLobbyOwner(transport.lobbyID);
            CSteamID me = SteamUser.GetSteamID();
            if (owner.m_SteamID == 0 || me.m_SteamID == 0) return;

            ulong lobby = transport.lobbyID.m_SteamID;
            ulong host = owner.m_SteamID;
            ulong local = me.m_SteamID;
            bool nowHost = NetGame.isServer || local == host;
            if (!sessionActive || lobby != sessionLobby || host != sessionHost || local != sessionLocal || nowHost != roleHost)
            {
                ResetSession(lobby, host, local, nowHost);
            }

            if (Time.unscaledTime >= nextRefreshTime)
            {
                nextRefreshTime = Time.unscaledTime + RefreshInterval;
                RefreshDrivers(ng);
                PruneRemoteStates(ng);
            }

            // Drain only our channel. Other channels belong to HFF / YxMod and are untouched.
            int guard = 0;
            uint available;
            while (guard++ < 64 && SteamNetworking.IsP2PPacketAvailable(out available, Channel))
            {
                if (available == 0 || available > MaxPacketBytes)
                {
                    byte[] discard = new byte[Mathf.Max(1, (int)available)];
                    uint got; CSteamID badSender;
                    SteamNetworking.ReadP2PPacket(discard, (uint)discard.Length, out got, out badSender, Channel);
                    Debug.LogWarning("[HFFMomo.ExprSync] dropped oversized/empty packet size=" + available + " on channel " + Channel);
                    continue;
                }
                byte[] buf = new byte[available];
                uint read; CSteamID sender;
                if (!SteamNetworking.ReadP2PPacket(buf, available, out read, out sender, Channel)) break;
                HandlePacket(ng, buf, (int)read, sender.m_SteamID);
            }

            // Local drivers: poll selected mode (integer only). Alt+wheel changes the mode; blink does not.
            for (int i = 0; i < bindings.Count; i++)
            {
                DriverBinding b = bindings[i];
                if (b == null || b.Driver == null || !b.IsLocal) continue;
                int mode = ReadMode(b);
                if (mode < 0) continue;
                int prev;
                bool changed = false;
                if (!localModes.TryGetValue(b.Key, out prev)) { localModes[b.Key] = mode; changed = true; }
                else if (prev != mode) { localModes[b.Key] = mode; changed = true; }
                if (!changed) continue;
                if (roleHost) BroadcastState(b.Key, mode, 0UL);
                else if (helloAcked) SendStateToHost(b.Key, mode);
            }

            // A joining client (even one wearing Nailong with no face driver) requests a snapshot.
            // Retry for a few seconds only: a vanilla host never reads channel 3, so do not keep queueing packets.
            if (!roleHost && !helloAcked && !helloGaveUp)
            {
                if (Time.unscaledTime - helloStartTime >= 6f)
                {
                    helloGaveUp = true;
                    Debug.Log("[HFFMomo.ExprSync] host=" + host + " did not answer HELLO after " + helloAttempts + " attempts; expression sync inactive for this host (host probably does not have HFFMomo installed)");
                }
                else if (Time.unscaledTime >= nextHelloTime)
                {
                    nextHelloTime = Time.unscaledTime + HelloInterval;
                    helloAttempts++;
                    SendHello(local, host);
                }
            }

            // Apply the latest synchronized selection/count mode to remote drivers in this process.
            for (int i = 0; i < bindings.Count; i++)
            {
                DriverBinding b = bindings[i];
                if (b == null || b.Driver == null || b.IsLocal) continue;
                int mode;
                if (!remoteStates.TryGetValue(b.Key, out mode)) continue;
                if (ReadMode(b) == mode) continue;
                ApplyMode(b, mode);
            }
        }

        private void ResetSession(ulong lobby, ulong host, ulong local, bool isHost)
        {
            sessionActive = true;
            sessionLobby = lobby;
            sessionHost = host;
            sessionLocal = local;
            roleHost = isHost;
            helloAcked = false;
            helloGaveUp = false;
            helloAttempts = 0;
            helloStartTime = Time.unscaledTime;
            nextHelloTime = 0f;
            nextRefreshTime = 0f;
            localModes.Clear();
            remoteStates.Clear();
            remoteUpdatedAt.Clear();
            knownRemotePeers.Clear();
            syncCapablePeers.Clear();
            bindings.Clear();
            Debug.Log("[HFFMomo.ExprSync] session started role=" + (roleHost ? "host" : "client") + " lobby=" + lobby + " host=" + host + " local=" + local + " channel=" + Channel + " protocol=" + ProtocolVersion);
        }

        private void EndSession(string reason)
        {
            Debug.Log("[HFFMomo.ExprSync] session ended reason=" + reason + " lobby=" + sessionLobby);
            sessionActive = false; helloAcked = false; helloGaveUp = false; helloAttempts = 0; sessionLobby = 0; sessionHost = 0; sessionLocal = 0;
            localModes.Clear(); remoteStates.Clear(); remoteUpdatedAt.Clear(); knownRemotePeers.Clear(); syncCapablePeers.Clear(); bindings.Clear();
        }

        private static bool IsModeValid(byte kind, int mode)
        {
            if (kind == KindKipfel) return mode >= 0 && mode <= 9;
            if (kind == KindJinmei) return mode >= 0 && mode <= 8;
            return false;
        }

        private static int ReadMode(DriverBinding b)
        {
            try
            {
                if (b.Kind == KindKipfel && b.Kipfel != null) return b.Kipfel.GetExpressionMode();
                if (b.Kind == KindJinmei && b.Jinmei != null) return b.Jinmei.GetExpressionMode();
            }
            catch { }
            return -1;
        }

        private static void ApplyMode(DriverBinding b, int mode)
        {
            try
            {
                if (!IsModeValid(b.Kind, mode)) return;
                if (b.Kind == KindKipfel && b.Kipfel != null)
                {
                    b.Kipfel.ApplyRemoteExpression(mode);
                    Debug.Log("[HFFMomo.ExprSync] applied remote state -> Kipfel player=" + b.Key.SteamId + "/" + b.Key.CoopIndex + " mode=#" + mode + " local=" + b.IsLocal);
                }
                else if (b.Kind == KindJinmei && b.Jinmei != null)
                {
                    b.Jinmei.ApplyRemoteExpression(mode);
                    Debug.Log("[HFFMomo.ExprSync] applied remote state -> Jinmei player=" + b.Key.SteamId + "/" + b.Key.CoopIndex + " mode=#" + mode + " local=" + b.IsLocal);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[HFFMomo.ExprSync] apply failed: " + ex.Message);
            }
        }

        private void RefreshDrivers(NetGame ng)
        {
            bindings.Clear();
            Dictionary<ulong, uint> localSteamCoops = null;
            HashSet<ulong> remoteSteamIds = new HashSet<ulong>();
            if (ng.players != null)
            {
                for (int i = 0; i < ng.players.Count; i++)
                {
                    Multiplayer.NetPlayer p = ng.players[i];
                    if (p == null) continue;
                    ulong sid;
                    if (!ulong.TryParse(p.skinUserId ?? "", NumberStyles.None, CultureInfo.InvariantCulture, out sid) || sid == 0) continue;
                    if (p.isLocalPlayer)
                    {
                        if (localSteamCoops == null) localSteamCoops = new Dictionary<ulong, uint>();
                        localSteamCoops[sid * 8UL + (p.localCoopIndex & 7U)] = p.localCoopIndex;
                    }
                    else remoteSteamIds.Add(sid);
                }
            }
            knownRemotePeers.Clear();
            foreach (ulong sid in remoteSteamIds) if (sid != sessionLocal) knownRemotePeers.Add(sid);
            if (syncCapablePeers.Count > 0)
            {
                List<ulong> stalePeers = null;
                foreach (ulong sid in syncCapablePeers) if (!knownRemotePeers.Contains(sid)) { if (stalePeers == null) stalePeers = new List<ulong>(); stalePeers.Add(sid); }
                if (stalePeers != null) for (int i = 0; i < stalePeers.Count; i++) syncCapablePeers.Remove(stalePeers[i]);
            }

            KipfelFaceDriver[] ks = UnityEngine.Object.FindObjectsOfType<KipfelFaceDriver>();
            for (int i = 0; i < ks.Length; i++) AddBinding(ks[i], KindKipfel, null, ks[i] != null ? ks[i].GetComponentInParent<Multiplayer.NetPlayer>() : null);
            JinmeiFaceDriver[] js = UnityEngine.Object.FindObjectsOfType<JinmeiFaceDriver>();
            for (int i = 0; i < js.Length; i++) AddBinding(null, KindJinmei, js[i], js[i] != null ? js[i].GetComponentInParent<Multiplayer.NetPlayer>() : null);

            // Keep localModes bounded to currently present local drivers.
            if (localModes.Count > 0)
            {
                List<PlayerKey> stale = null;
                foreach (PlayerKey k in localModes.Keys)
                {
                    bool found = false;
                    for (int i = 0; i < bindings.Count; i++) if (bindings[i].IsLocal && bindings[i].Key.Equals(k)) { found = true; break; }
                    if (!found) { if (stale == null) stale = new List<PlayerKey>(); stale.Add(k); }
                }
                if (stale != null) for (int i = 0; i < stale.Count; i++) localModes.Remove(stale[i]);
            }
            // If knownRemotePeers changed, keep known peers fresh for host broadcasts.
            if (roleHost)
            {
                // Nothing cached here; broadcasts enumerate knownRemotePeers live.
            }
        }

        private void AddBinding(KipfelFaceDriver k, byte kind, JinmeiFaceDriver j, Multiplayer.NetPlayer np)
        {
            MonoBehaviour drv = (MonoBehaviour)(k != null ? (UnityEngine.Object)k : (UnityEngine.Object)j);
            if (drv == null || np == null) return;
            ulong sid;
            if (!ulong.TryParse(np.skinUserId ?? "", NumberStyles.None, CultureInfo.InvariantCulture, out sid) || sid == 0) return;
            DriverBinding b = new DriverBinding();
            b.Driver = drv; b.Kind = kind; b.Kipfel = k; b.Jinmei = j; b.IsLocal = np.isLocalPlayer;
            b.Key = new PlayerKey { SteamId = sid, CoopIndex = np.localCoopIndex, Kind = kind };
            bindings.Add(b);
        }

        private void PruneRemoteStates(NetGame ng)
        {
            if (remoteStates.Count == 0 || ng.players == null) return;
            List<PlayerKey> stale = null;
            foreach (PlayerKey k in remoteStates.Keys)
            {
                bool present = false;
                for (int i = 0; i < ng.players.Count; i++)
                {
                    Multiplayer.NetPlayer p = ng.players[i];
                    if (p == null) continue;
                    ulong sid;
                    if (!ulong.TryParse(p.skinUserId ?? "", NumberStyles.None, CultureInfo.InvariantCulture, out sid)) continue;
                    if (sid == k.SteamId && p.localCoopIndex == k.CoopIndex) { present = true; break; }
                }
                float updated;
                bool oldEnough = !remoteUpdatedAt.TryGetValue(k, out updated) || Time.unscaledTime - updated > 5f;
                if (!present && oldEnough) { if (stale == null) stale = new List<PlayerKey>(); stale.Add(k); }
            }
            if (stale != null) for (int i = 0; i < stale.Count; i++) { remoteStates.Remove(stale[i]); remoteUpdatedAt.Remove(stale[i]); }
        }

        private static byte[] BuildPacket(byte type, List<StateEntry> entries)
        {
            if (entries == null) entries = new List<StateEntry>();
            int count = Mathf.Min(entries.Count, MaxEntries);
            byte[] data = new byte[HeaderSize + count * EntrySize];
            data[0] = (byte)'H'; data[1] = (byte)'F'; data[2] = (byte)'F'; data[3] = (byte)'E';
            data[4] = ProtocolVersion; data[5] = type; data[6] = (byte)count;
            for (int i = 0; i < count; i++)
            {
                StateEntry e = entries[i];
                int o = HeaderSize + i * EntrySize;
                data[o] = e.Key.Kind; data[o + 1] = (byte)e.Mode; data[o + 2] = (byte)e.Key.CoopIndex; data[o + 3] = 0;
                ulong sid = e.Key.SteamId;
                for (int b = 0; b < 8; b++) data[o + 4 + b] = (byte)(sid >> (8 * b));
            }
            return data;
        }

        private static List<StateEntry> ParsePacket(byte[] data, int length, byte expectedType)
        {
            if (data == null || length < HeaderSize || length > MaxPacketBytes) return null;
            if (data[0] != (byte)'H' || data[1] != (byte)'F' || data[2] != (byte)'F' || data[3] != (byte)'E') return null;
            if (data[4] != ProtocolVersion || data[5] != expectedType) return null;
            int count = data[6];
            if (count > MaxEntries || length != HeaderSize + count * EntrySize) return null;
            List<StateEntry> list = new List<StateEntry>(count);
            for (int i = 0; i < count; i++)
            {
                int o = HeaderSize + i * EntrySize;
                StateEntry e = new StateEntry();
                e.Key.Kind = data[o]; e.Mode = data[o + 1]; e.Key.CoopIndex = data[o + 2];
                if (!IsModeValid(e.Key.Kind, e.Mode) || e.Key.CoopIndex > 7) return null;
                ulong sid = 0;
                for (int b = 0; b < 8; b++) sid |= ((ulong)data[o + 4 + b]) << (8 * b);
                if (sid == 0) return null;
                e.Key.SteamId = sid;
                list.Add(e);
            }
            return list;
        }

        private static byte[] BuildState(PlayerKey key, int mode)
        {
            List<StateEntry> list = new List<StateEntry>(1);
            list.Add(new StateEntry { Key = key, Mode = mode });
            return BuildPacket(TypeState, list);
        }

        private static bool SendRaw(ulong steamId, byte[] data, string what)
        {
            if (steamId == 0 || data == null) return false;
            try
            {
                bool ok = SteamNetworking.SendP2PPacket(new CSteamID(steamId), data, (uint)data.Length, EP2PSend.k_EP2PSendReliable, Channel);
                if (!ok)
                {
                    if (Time.unscaledTime >= instance.nextFailLogTime)
                    {
                        instance.nextFailLogTime = Time.unscaledTime + SendFailLogInterval;
                        Debug.LogWarning("[HFFMomo.ExprSync] send failed what=" + what + " to=" + steamId + " bytes=" + data.Length + " channel=" + Channel);
                    }
                }
                return ok;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[HFFMomo.ExprSync] send exception what=" + what + " to=" + steamId + ": " + ex.Message);
                return false;
            }
        }

        private void SendStateToHost(PlayerKey key, int mode)
        {
            byte[] p = BuildState(key, mode);
            if (SendRaw(sessionHost, p, "STATE"))
                Debug.Log("[HFFMomo.ExprSync] sent STATE kind=" + KindName(key.Kind) + " mode=#" + mode + " coop=" + key.CoopIndex + " local=" + sessionLocal + " -> host=" + sessionHost);
        }

        private void BroadcastState(PlayerKey key, int mode, ulong excludeSteam)
        {
            if (!roleHost) return;
            byte[] p = BuildState(key, mode);
            int sent = 0;
            // Only send to peers that proved they run HFFMomo (HELLO/STATE on channel 3). Vanilla clients never read it.
            foreach (ulong peer in syncCapablePeers)
            {
                if (peer == 0 || peer == sessionLocal || peer == excludeSteam) continue;
                if (SendRaw(peer, p, "STATE-relay")) sent++;
            }
            Debug.Log("[HFFMomo.ExprSync] host broadcast STATE kind=" + KindName(key.Kind) + " mode=#" + mode + " player=" + key.SteamId + "/" + key.CoopIndex + " peersSent=" + sent);
        }

        private void SendHello(ulong local, ulong host)
        {
            List<StateEntry> entries = new List<StateEntry>();
            foreach (KeyValuePair<PlayerKey, int> kv in localModes)
                if (kv.Key.SteamId == local) entries.Add(new StateEntry { Key = kv.Key, Mode = kv.Value });
            byte[] p = BuildPacket(TypeHello, entries);
            if (SendRaw(host, p, "HELLO"))
                Debug.Log("[HFFMomo.ExprSync] sent HELLO local=" + local + " -> host=" + host + " entries=" + entries.Count);
        }

        private void SendSnapshot(ulong toSteam)
        {
            List<StateEntry> entries = new List<StateEntry>();
            foreach (KeyValuePair<PlayerKey, int> kv in remoteStates) entries.Add(new StateEntry { Key = kv.Key, Mode = kv.Value });
            foreach (KeyValuePair<PlayerKey, int> kv in localModes)
            {
                if (kv.Key.SteamId == sessionLocal)
                {
                    bool dup = false;
                    for (int i = 0; i < entries.Count; i++) if (entries[i].Key.Equals(kv.Key)) { dup = true; break; }
                    if (!dup) entries.Add(new StateEntry { Key = kv.Key, Mode = kv.Value });
                }
            }
            byte[] p = BuildPacket(TypeSnapshot, entries);
            if (SendRaw(toSteam, p, "SNAPSHOT"))
                Debug.Log("[HFFMomo.ExprSync] host sent SNAPSHOT to=" + toSteam + " entries=" + entries.Count + " bytes=" + p.Length);
        }

        private bool IsKnownRemotePlayer(NetGame ng, ulong steamId)
        {
            if (steamId == 0 || steamId == sessionLocal) return false;
            if (ng.players == null) return false;
            string sidText = steamId.ToString(CultureInfo.InvariantCulture);
            for (int i = 0; i < ng.players.Count; i++)
            {
                Multiplayer.NetPlayer p = ng.players[i];
                if (p == null || p.isLocalPlayer) continue;
                if (p.skinUserId == sidText) return true;
                if (p.host != null && p.host.connection is CSteamID && ((CSteamID)p.host.connection).m_SteamID == steamId) return true;
            }
            return false;
        }

        private static string KindName(byte kind) { return kind == KindKipfel ? "Kipfel" : (kind == KindJinmei ? "Jinmei" : ("kind" + kind)); }

        private void HandlePacket(NetGame ng, byte[] data, int length, ulong sender)
        {
            if (length < HeaderSize) return;
            if (data[0] != (byte)'H' || data[1] != (byte)'F' || data[2] != (byte)'F' || data[3] != (byte)'E') return;
            if (data[4] != ProtocolVersion) return;
            byte type = data[5];
            if (!roleHost)
            {
                if (sender != sessionHost) return; // clients trust only the lobby host
                if (type == TypeState)
                {
                    List<StateEntry> list = ParsePacket(data, length, TypeState);
                    if (list == null || list.Count != 1) return;
                    StateEntry e = list[0];
                    bool changed = StoreRemote(e.Key, e.Mode);
                    if (changed) Debug.Log("[HFFMomo.ExprSync] client recv STATE from host=" + sender + " player=" + e.Key.SteamId + "/" + e.Key.CoopIndex + " kind=" + KindName(e.Key.Kind) + " mode=#" + e.Mode);
                }
                else if (type == TypeSnapshot)
                {
                    List<StateEntry> list = ParsePacket(data, length, TypeSnapshot);
                    if (list == null) return;
                    for (int i = 0; i < list.Count; i++) StoreRemote(list[i].Key, list[i].Mode);
                    if (!helloAcked) Debug.Log("[HFFMomo.ExprSync] client snapshot from host=" + sender + " entries=" + list.Count + " helloAck=true");
                    helloAcked = true;
                }
                return;
            }

            // Host: only accept HELLO/STATE from a currently connected remote client.
            if (type != TypeHello && type != TypeState) return;
            if (!IsKnownRemotePlayer(ng, sender)) return;
            syncCapablePeers.Add(sender);
            if (type == TypeHello)
            {
                List<StateEntry> list = ParsePacket(data, length, TypeHello);
                if (list == null) return;
                for (int i = 0; i < list.Count; i++)
                {
                    StateEntry e = list[i];
                    if (e.Key.SteamId != sender) continue; // a client may announce only itself
                    if (StoreRemote(e.Key, e.Mode))
                    {
                        Debug.Log("[HFFMomo.ExprSync] host recv HELLO state from=" + sender + "/" + e.Key.CoopIndex + " kind=" + KindName(e.Key.Kind) + " mode=#" + e.Mode);
                        BroadcastState(e.Key, e.Mode, sender);
                    }
                }
                Debug.Log("[HFFMomo.ExprSync] host recv HELLO from=" + sender + " entries=" + list.Count + " -> snapshot");
                SendSnapshot(sender);
                return;
            }
            // STATE
            List<StateEntry> st = ParsePacket(data, length, TypeState);
            if (st == null || st.Count != 1) return;
            StateEntry se = st[0];
            if (se.Key.SteamId != sender) return;
            if (StoreRemote(se.Key, se.Mode))
                Debug.Log("[HFFMomo.ExprSync] host recv STATE from=" + sender + "/" + se.Key.CoopIndex + " kind=" + KindName(se.Key.Kind) + " mode=#" + se.Mode + " -> relay");
            BroadcastState(se.Key, se.Mode, sender);
        }

        private bool StoreRemote(PlayerKey key, int mode)
        {
            // Own entries can echo back in snapshots; never treat them as remote.
            if (key.SteamId == sessionLocal) return false;
            int prev;
            if (remoteStates.TryGetValue(key, out prev) && prev == mode) { remoteUpdatedAt[key] = Time.unscaledTime; return false; }
            remoteStates[key] = mode;
            remoteUpdatedAt[key] = Time.unscaledTime;
            return true;
        }
    }
}
