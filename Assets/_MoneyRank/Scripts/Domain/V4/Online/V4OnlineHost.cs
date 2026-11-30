using System;
using System.Collections.Generic;
using System.Linq;

namespace MoneyRank.Domain.V4.Online
{
    /// <summary>
    /// Session authority of the online mode. Owns the only engine that mutates state, rolls dice and coin, checks that each
    /// intent comes from the player allowed to make it and broadcasts the resulting snapshot. Transport agnostic.
    /// The host is technical (it also plays), never a pedagogical master: no undo, no manual dice or coin.
    /// </summary>
    public sealed class V4OnlineHost
    {
        private sealed class Seat
        {
            public NetSeat Data;
            public string Secret;
            public ulong Connection;
        }

        private readonly V4ContentSet _content;
        private readonly Action<ulong, string> _send;
        private readonly Func<int, int> _die;      // faces -> 1..faces
        private readonly Func<bool> _coin;
        private readonly List<Seat> _seats = new List<Seat>();
        private readonly ulong _hostConnection;

        public V4Engine Engine { get; private set; }
        public int Revision { get; private set; }
        public string DifficultyId { get; private set; } = "B1_medio";
        public bool Started => Engine != null;
        /// <summary>DECISION_REQUIRED (OPEN_DECISIONS): whether the technical host may release a liquidity pause online.</summary>
        public bool HostMayClearLiquidity = true;

        public IReadOnlyList<NetSeat> Seats => _seats.Select(s => s.Data).ToList();

        public V4OnlineHost(V4ContentSet content, Action<ulong, string> send, Func<int, int> die, Func<bool> coin, ulong hostConnection = 0)
        {
            _content = content ?? throw new ArgumentNullException(nameof(content));
            _send = send ?? throw new ArgumentNullException(nameof(send));
            _die = die ?? throw new ArgumentNullException(nameof(die));
            _coin = coin ?? throw new ArgumentNullException(nameof(coin));
            _hostConnection = hostConnection;
        }

        public void Receive(ulong connection, string payload)
        {
            var m = NetCodec.TryRead(payload);
            if (m == null) { Reject(connection, "Mensagem inválida."); return; }
            if (m.Type == NetType.Hello) { Hello(connection, m); return; }
            var seat = _seats.FirstOrDefault(s => s.Data.Connected && s.Connection == connection);
            if (seat == null) { Reject(connection, "Você não está nesta sala."); return; }
            switch (m.Type)
            {
                case NetType.Select: Select(seat, m); break;
                case NetType.Config: Configure(seat, m); break;
                case NetType.Start: Start(seat); break;
                case NetType.Intent: Intent(seat, m.Intent); break;
                case NetType.Leave: Disconnect(connection); break;
                default: Reject(connection, "Tipo de mensagem desconhecido."); break;
            }
        }

        /// <summary>Lobby: the seat is freed. Match: the seat waits for the same player to come back (nothing is decided for them).</summary>
        public void Disconnect(ulong connection)
        {
            var seat = _seats.FirstOrDefault(s => s.Data.Connected && s.Connection == connection);
            if (seat == null) return;
            if (!Started) _seats.Remove(seat);
            else seat.Data.Connected = false;
            Broadcast(null);
        }

        // ------------------------------------------------------------------ lobby

        private void Hello(ulong connection, NetMessage m)
        {
            if (m.ContentHash != _content.ContentHash) { Reject(connection, "Versão do jogo diferente da sala. Atualize os dois aparelhos."); return; }
            if (string.IsNullOrEmpty(m.Secret)) { Reject(connection, "Identificação ausente."); return; }
            if (_seats.Any(s => s.Data.Connected && s.Connection == connection && s.Secret != m.Secret)) { Reject(connection, "Conexão já em uso."); return; }
            var seat = _seats.FirstOrDefault(s => s.Secret == m.Secret);
            if (seat != null)
            {
                seat.Connection = connection;
                seat.Data.Connected = true;
                Broadcast(null);
                return;
            }
            // DECISION_REQUIRED (OPEN_DECISIONS): joining a running online match.
            if (Started) { Reject(connection, "A partida já começou."); return; }
            if (_seats.Count >= _content.Rules.PlayersMax) { Reject(connection, "A sala está cheia."); return; }
            var number = 1;
            while (_seats.Any(s => s.Data.PlayerId == "p" + number)) number++;
            seat = new Seat
            {
                Secret = m.Secret,
                Connection = connection,
                Data = new NetSeat
                {
                    PlayerId = "p" + number,
                    Name = CleanName(m.Name, "Jogador " + number),
                    ProfessionId = _content.Professions.Select(p => p.Id).First(id => _seats.All(s => s.Data.ProfessionId != id)),
                    Color = V4Engine.Colors.First(c => _seats.All(s => s.Data.Color != c)),
                    IsHost = connection == _hostConnection,
                    Connected = true
                }
            };
            _seats.Add(seat);
            Broadcast(null);
        }

        private static string CleanName(string name, string fallback)
        {
            var clean = new string((name ?? string.Empty).Where(c => !char.IsControl(c) && c != '<' && c != '>').ToArray()).Trim();
            if (clean.Length == 0) return fallback;
            return clean.Length > 18 ? clean.Substring(0, 18) : clean;
        }

        private void Select(Seat seat, NetMessage m)
        {
            if (Started) { Reject(seat.Connection, "A partida já começou."); return; }
            var others = _seats.Where(s => s != seat).ToList();
            if (!string.IsNullOrEmpty(m.ProfessionId))
            {
                if (_content.Professions.All(p => p.Id != m.ProfessionId) || others.Any(s => s.Data.ProfessionId == m.ProfessionId)) { Reject(seat.Connection, "Profissão indisponível."); return; }
            }
            if (!string.IsNullOrEmpty(m.Color))
            {
                if (!V4Engine.Colors.Contains(m.Color) || others.Any(s => s.Data.Color == m.Color)) { Reject(seat.Connection, "Cor indisponível."); return; }
            }
            if (!string.IsNullOrEmpty(m.ProfessionId)) seat.Data.ProfessionId = m.ProfessionId;
            if (!string.IsNullOrEmpty(m.Color)) seat.Data.Color = m.Color;
            if (!string.IsNullOrWhiteSpace(m.Name)) seat.Data.Name = CleanName(m.Name, seat.Data.Name);
            seat.Data.Ready = m.Ready;
            Broadcast(null);
        }

        private void Configure(Seat seat, NetMessage m)
        {
            if (Started || !seat.Data.IsHost) { Reject(seat.Connection, "Somente quem criou a sala ajusta a partida, antes de começar."); return; }
            if (_content.Difficulties.All(d => d.Id != m.DifficultyId)) { Reject(seat.Connection, "Dificuldade desconhecida."); return; }
            DifficultyId = m.DifficultyId;
            foreach (var s in _seats) s.Data.Ready = false;
            Broadcast(null);
        }

        /// <summary>Null when the match can start; otherwise the reason shown in the lobby.</summary>
        public string StartBlockReason()
        {
            if (Started) return "A partida já começou.";
            if (_seats.Count < _content.Rules.PlayersMin) return "Aguardando pelo menos " + _content.Rules.PlayersMin + " jogadores.";
            var waiting = _seats.Count(s => !s.Data.IsHost && !s.Data.Ready);
            return waiting > 0 ? "Aguardando " + waiting + " jogador(es) marcar(em) Pronto." : null;
        }

        private void Start(Seat seat)
        {
            if (!seat.Data.IsHost) { Reject(seat.Connection, "Somente quem criou a sala inicia a partida."); return; }
            var block = StartBlockReason();
            if (block != null) { Reject(seat.Connection, block); return; }
            var engine = new V4Engine(_content);
            var players = _seats.Select(s => new V4PlayerSetup { Id = s.Data.PlayerId, Name = s.Data.Name, ProfessionId = s.Data.ProfessionId, Color = s.Data.Color }).ToList();
            var result = engine.Setup(players, new V4Config { DifficultyId = DifficultyId, Mode = "online", FiscalPrivateToMaster = false });
            if (!result.Ok) { Reject(seat.Connection, result.Error); return; }
            Engine = engine;
            Revision = 1;
            Broadcast(result.Events);
        }

        // ------------------------------------------------------------------ match

        private void Intent(Seat seat, NetIntent intent)
        {
            if (!Started) { Reject(seat.Connection, "A partida ainda não começou."); return; }
            if (intent == null || string.IsNullOrEmpty(intent.Kind) || string.IsNullOrEmpty(intent.CommandId)) { Reject(seat.Connection, "Comando inválido."); return; }
            // Namespaced per player, so one client can never collide with (or replay) another one's command id.
            var commandId = "net:" + seat.Data.PlayerId + ":" + intent.CommandId;
            if (Engine.State.ProcessedCommands.Contains(commandId)) { SendSnapshot(seat, null); return; }
            if (intent.Revision != Revision) { Reject(seat.Connection, "A partida mudou antes do seu clique. Confira a tela e tente de novo."); return; }
            var error = Permission(seat, intent);
            if (error != null) { Reject(seat.Connection, error); return; }

            var result = Apply(seat.Data.PlayerId, commandId, intent);
            if (result.Ok) { Revision++; Broadcast(result.Events); return; }
            // A liquidity failure changes the state (the match is paused): everyone has to see it.
            if (result.Liquidity) { Revision++; Broadcast(new List<string> { result.Error }); }
            Reject(seat.Connection, result.Error);
        }

        private string Permission(Seat seat, NetIntent intent)
        {
            var s = Engine.State;
            var me = seat.Data.PlayerId;
            if (s.Phase == V4Phase.GameEnd) return "A partida terminou.";
            var current = Engine.CurrentPlayer;
            switch (intent.Kind)
            {
                case IntentKind.Roll:
                case IntentKind.DriverFlex:
                    return current != null && current.Id == me ? null : "Não é a sua vez.";
                case IntentKind.Checkpoint:
                    return current != null && current.Id == me ? null : "Só durante o seu turno.";
                case IntentKind.Redeem:
                    var owner = s.Pending != null ? s.Pending.PlayerId : current?.Id;
                    return owner == me ? null : "Resgate apenas na sua vez ou na sua decisão.";
                case IntentKind.Choose:
                case IntentKind.Swap:
                case IntentKind.Coin:
                case IntentKind.Hospital:
                case IntentKind.Ability:
                    if (s.Pending == null || s.Pending.Id != intent.DecisionId) return "Essa decisão não está mais aberta.";
                    return s.Pending.PlayerId == me ? null : "Essa decisão é de outro jogador.";
                case IntentKind.ClearLiquidity:
                    return seat.Data.IsHost && HostMayClearLiquidity && s.LiquidityBlocked ? null : "Ação indisponível.";
                default:
                    return "Comando desconhecido.";
            }
        }

        private V4Result Apply(string playerId, string commandId, NetIntent i)
        {
            switch (i.Kind)
            {
                case IntentKind.Roll:
                    // Check the phase before drawing, so a refused roll never consumes a random result.
                    if (Engine.State.Phase != V4Phase.AwaitRoll) return V4Result.Fail("Não é o momento de lançar os dados.");
                    var a = _die(_content.Rules.DieFaces);
                    var b = _content.Rules.DiceCount >= 2 ? _die(_content.Rules.DieFaces) : 0;
                    return Engine.RegisterRoll(commandId, playerId, a, b);
                case IntentKind.Choose: return Engine.ChooseOption(commandId, i.DecisionId, playerId, i.OptionId);
                case IntentKind.Swap: return Engine.SwapWithEntrepreneur(commandId, i.DecisionId, playerId, i.FromOptionId, i.OptionId);
                case IntentKind.Coin:
                    var kind = Engine.State.Pending.Kind;
                    if (kind != DecisionKind.TaxCoin && kind != DecisionKind.FiscalCoin) return V4Result.Fail("Não há moeda para lançar agora.");
                    return Engine.RegisterCoin(commandId, i.DecisionId, playerId, _coin());
                case IntentKind.Hospital: return Engine.ChooseHospital(commandId, i.DecisionId, playerId, i.OptionId);
                case IntentKind.Ability: return Engine.ChooseAbility(commandId, i.DecisionId, i.OptionId);
                case IntentKind.DriverFlex: return Engine.UseDriverFlex(commandId, playerId, (AttributeId)i.Attribute);
                case IntentKind.Checkpoint: return Engine.InstallCheckpoint(commandId, playerId);
                case IntentKind.Redeem: return Engine.RedeemReserve(commandId, playerId, i.Amount);
                case IntentKind.ClearLiquidity: return Engine.ClearLiquidityBlock(commandId, "liberado pelo anfitrião da sala");
                default: return V4Result.Fail("Comando desconhecido.");
            }
        }

        // ------------------------------------------------------------------ outgoing

        private void Broadcast(List<string> events)
        {
            foreach (var seat in _seats.Where(s => s.Data.Connected).ToList()) SendSnapshot(seat, events);
        }

        private void SendSnapshot(Seat seat, List<string> events)
        {
            _send(seat.Connection, NetCodec.Write(new NetMessage
            {
                Type = Started ? NetType.State : NetType.Lobby,
                YourPlayerId = seat.Data.PlayerId,
                Started = Started,
                Revision = Revision,
                DifficultyId = DifficultyId,
                Seats = Seats.ToList(),
                State = Engine?.State,
                Events = events ?? new List<string>(),
                Error = Started ? null : StartBlockReason()
            }));
        }

        private void Reject(ulong connection, string error) =>
            _send(connection, NetCodec.Write(new NetMessage { Type = NetType.Reject, Error = error, Revision = Revision }));
    }
}
