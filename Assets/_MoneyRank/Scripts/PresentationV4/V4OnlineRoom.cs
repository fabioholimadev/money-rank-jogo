using System;
using System.Security.Cryptography;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MoneyRank.Domain.V4.Online;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace MoneyRank.V4.Presentation
{
    /// <summary>
    /// Network side of an online room: Unity session + relay for the code, Netcode named messages for the V4 protocol.
    /// The device that creates the room also runs the authority (<see cref="V4OnlineHost"/>). No rules here.
    /// </summary>
    public sealed class V4OnlineRoom : MonoBehaviour
    {
        private const string Channel = "mr4";
        private const float ConnectTimeoutSeconds = 20f;

        private readonly Dictionary<ulong, NetFraming.Assembler> _incoming = new Dictionary<ulong, NetFraming.Assembler>();
        private ISession _session;
        private V4OnlineHost _host;
        private NetworkManager _network;
        private bool _closing;

        public V4OnlineClient Client { get; private set; }
        public string Code => _session?.Code ?? string.Empty;
        public bool Busy { get; private set; }
        public bool Connected => Client != null;
        public string Status { get; private set; } = string.Empty;

        /// <summary>Anything the lobby must repaint.</summary>
        public event Action Changed;
        /// <summary>The room is gone (host left, network lost or removed).</summary>
        public event Action<string> Lost;

        public Task Create(string nickname) => Open(nickname, null);
        public Task Join(string nickname, string code) => Open(nickname, (code ?? string.Empty).Trim().ToUpperInvariant());

        private async Task Open(string nickname, string code)
        {
            if (Busy || Connected) return;
            if (code != null && code.Length == 0) { Report("Digite o código da sala."); return; }
            Busy = true; _closing = false;
            Report("Conectando aos serviços online...");
            try
            {
                await SignIn();
                _network = EnsureNetworkManager();
                var content = V4Assets.Content;
                _session = code == null
                    ? await MultiplayerService.Instance.CreateSessionAsync(new SessionOptions { Name = "Money Rank", MaxPlayers = content.Rules.PlayersMax }.WithRelayNetwork())
                    : await MultiplayerService.Instance.JoinSessionByCodeAsync(code);
                _session.RemovedFromSession += OnRemoved;
                await WaitForNetwork(code == null);

                _network.CustomMessagingManager.RegisterNamedMessageHandler(Channel, OnMessage);
                _network.OnClientDisconnectCallback += OnDisconnect;
                if (code == null)
                {
                    var local = _network.LocalClientId;
                    _host = new V4OnlineHost(content, SendFromHost, RollDie, () => RollDie(2) == 1, local);
                    Client = new V4OnlineClient(content, Secret(), payload => _host.Receive(local, payload));
                }
                else Client = new V4OnlineClient(content, Secret(), payload => Send(NetworkManager.ServerClientId, payload));
                Client.Changed += Repaint;
                Client.Rejected += Report;
                Status = code == null ? "Sala criada. Compartilhe o código." : "Conectado. Escolha sua profissão e cor.";
                Client.Hello(nickname);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                await Close();
                Status = Friendly(exception);
            }
            finally
            {
                Busy = false;
                Changed?.Invoke();
            }
        }

        public async Task Close()
        {
            _closing = true;
            if (Client != null) { Client.Changed -= Repaint; Client.Rejected -= Report; }
            if (Client != null && _host == null && _network != null && _network.IsConnectedClient) Client.Leave();
            Client = null; _host = null; _incoming.Clear();
            if (_network != null)
            {
                _network.OnClientDisconnectCallback -= OnDisconnect;
                _network.CustomMessagingManager?.UnregisterNamedMessageHandler(Channel);
            }
            var session = _session;
            _session = null;
            if (session != null)
            {
                session.RemovedFromSession -= OnRemoved;
                try { await session.LeaveAsync(); }
                catch (Exception exception) { Debug.LogWarning("Leaving the room failed: " + exception.Message); }
            }
            if (_network != null && _network.IsListening) _network.Shutdown();
        }

        // ------------------------------------------------------------------ messages

        private void SendFromHost(ulong connection, string payload)
        {
            if (connection == _network.LocalClientId) { Client?.Receive(payload); return; }
            Send(connection, payload);
        }

        private void Send(ulong target, string payload)
        {
            var messaging = _network == null ? null : _network.CustomMessagingManager;
            if (messaging == null) return;
            foreach (var chunk in NetFraming.Pack(payload))
            {
                using (var writer = new FastBufferWriter(chunk.Length + sizeof(int), Allocator.Temp))
                {
                    writer.WriteValueSafe(chunk.Length);
                    writer.WriteBytesSafe(chunk, chunk.Length);
                    messaging.SendNamedMessage(Channel, target, writer, NetworkDelivery.ReliableFragmentedSequenced);
                }
            }
        }

        private void OnMessage(ulong sender, FastBufferReader reader)
        {
            if (_host == null && sender != NetworkManager.ServerClientId) return;
            reader.ReadValueSafe(out int length);
            if (length <= 0 || length > NetFraming.ChunkSize + 1) return;
            var chunk = new byte[length];
            reader.ReadBytesSafe(ref chunk, length);
            NetFraming.Assembler assembler;
            if (!_incoming.TryGetValue(sender, out assembler)) _incoming[sender] = assembler = new NetFraming.Assembler();
            var payload = assembler.Push(chunk);
            if (payload == null) return;
            if (_host != null) _host.Receive(sender, payload);
            else Client?.Receive(payload);
        }

        private void OnDisconnect(ulong clientId)
        {
            if (_closing) return;
            if (_host != null && clientId != _network.LocalClientId) { _incoming.Remove(clientId); _host.Disconnect(clientId); }
            else Drop("A conexão com a sala foi perdida.");
        }

        private void OnRemoved() => Drop("A sala foi encerrada.");

        private async void Drop(string reason)
        {
            if (_closing) return;
            await Close();
            Status = reason;
            Lost?.Invoke(reason);
        }

        // ------------------------------------------------------------------ services

        private static async Task SignIn()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
            {
                var options = new InitializationOptions();
                var profile = Profile();
                if (profile.Length > 0) options.SetProfile(profile);
                await UnityServices.InitializeAsync(options);
            }
            if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        /// <summary>"-mrprofile 2" on the command line gives a second instance on the same PC its own identity (for tests).</summary>
        private static string Profile()
        {
            var args = Environment.GetCommandLineArgs();
            var i = Array.IndexOf(args, "-mrprofile");
            return i >= 0 && i + 1 < args.Length ? new string(args[i + 1].Where(char.IsLetterOrDigit).ToArray()) : string.Empty;
        }

        private static string Secret()
        {
            var key = "MoneyRank.SeatSecret" + Profile();
            var secret = PlayerPrefs.GetString(key, string.Empty);
            if (secret.Length > 0) return secret;
            secret = Guid.NewGuid().ToString("N");
            PlayerPrefs.SetString(key, secret); PlayerPrefs.Save();
            return secret;
        }

        private static NetworkManager EnsureNetworkManager()
        {
            if (NetworkManager.Singleton != null) return NetworkManager.Singleton;
            var go = new GameObject("MoneyRank V4 Network");
            DontDestroyOnLoad(go);
            var transport = go.AddComponent<UnityTransport>();
            var manager = go.AddComponent<NetworkManager>();
            manager.NetworkConfig = new NetworkConfig { NetworkTransport = transport, PlayerPrefab = null, EnableSceneManagement = false };
            return manager;
        }

        private async Task WaitForNetwork(bool asHost)
        {
            var until = Time.realtimeSinceStartup + ConnectTimeoutSeconds;
            while (asHost ? !_network.IsListening : !_network.IsConnectedClient)
            {
                if (Time.realtimeSinceStartup > until) throw new TimeoutException("Network timeout.");
                await Task.Delay(100);
            }
        }

        private static int RollDie(int faces)
        {
            using (var random = RandomNumberGenerator.Create())
            {
                var bytes = new byte[4];
                var limit = uint.MaxValue - uint.MaxValue % (uint)faces;   // rejection sampling: no bias
                uint value;
                do { random.GetBytes(bytes); value = BitConverter.ToUInt32(bytes, 0); } while (value >= limit);
                return (int)(value % (uint)faces) + 1;
            }
        }

        private static string Friendly(Exception exception)
        {
            var session = exception as SessionException;
            if (session != null)
            {
                switch (session.Error)
                {
                    case SessionError.SessionNotFound: return "Sala não encontrada. Confira o código.";
                    case SessionError.SessionDeleted: return "Esta sala foi encerrada.";
                    case SessionError.RateLimitExceeded: return "Muitas tentativas. Aguarde um pouco e tente de novo.";
                }
            }
            if (exception is TimeoutException) return "A conexão demorou demais. Verifique a internet e tente de novo.";
            return "Não foi possível conectar: " + exception.Message;
        }

        private void Report(string message) { Status = message ?? string.Empty; Changed?.Invoke(); }
        private void Repaint() => Changed?.Invoke();

        private async void OnDestroy() => await Close();
    }
}
