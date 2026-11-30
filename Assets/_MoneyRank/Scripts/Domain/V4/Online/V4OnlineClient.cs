using System;
using System.Collections.Generic;
using System.Linq;

namespace MoneyRank.Domain.V4.Online
{
    /// <summary>
    /// A player's view of the online session. Never mutates rules: it sends intents and replaces its copy of the state with
    /// whatever the authority broadcasts.
    /// </summary>
    public sealed class V4OnlineClient
    {
        private readonly V4ContentSet _content;
        private readonly Action<string> _send;
        private readonly string _secret;

        public string PlayerId { get; private set; }
        public bool Started { get; private set; }
        public int Revision { get; private set; }
        public string DifficultyId { get; private set; }
        public string LobbyMessage { get; private set; }
        public IReadOnlyList<NetSeat> Seats { get; private set; } = new List<NetSeat>();
        public V4State State { get; private set; }
        public IReadOnlyList<string> LastEvents { get; private set; } = new List<string>();

        /// <summary>Raised for every snapshot (lobby or match).</summary>
        public event Action Changed;
        /// <summary>Raised when the authority refuses something this player asked for.</summary>
        public event Action<string> Rejected;

        public V4OnlineClient(V4ContentSet content, string secret, Action<string> send)
        {
            _content = content ?? throw new ArgumentNullException(nameof(content));
            if (string.IsNullOrEmpty(secret)) throw new ArgumentException("Secret cannot be empty.", nameof(secret));
            _secret = secret;
            _send = send ?? throw new ArgumentNullException(nameof(send));
        }

        public NetSeat Me => Seats.FirstOrDefault(s => s.PlayerId == PlayerId);
        public bool IsHost => Me != null && Me.IsHost;

        public bool IsMyTurn =>
            State != null && State.TurnOrder.Count > 0 && State.Phase != V4Phase.GameEnd && State.TurnOrder[State.CurrentIndex] == PlayerId;

        public bool IsMyDecision => State?.Pending != null && State.Pending.PlayerId == PlayerId;

        public void Hello(string name) => Send(new NetMessage { Type = NetType.Hello, Secret = _secret, ContentHash = _content.ContentHash, Name = name });

        public void Select(string name, string professionId, string color, bool ready) =>
            Send(new NetMessage { Type = NetType.Select, Name = name, ProfessionId = professionId, Color = color, Ready = ready });

        public void Configure(string difficultyId) => Send(new NetMessage { Type = NetType.Config, DifficultyId = difficultyId });
        public void Start() => Send(new NetMessage { Type = NetType.Start });
        public void Leave() => Send(new NetMessage { Type = NetType.Leave });

        public void SendIntent(string kind, string decisionId = null, string optionId = null, string fromOptionId = null, int amount = 0, int attribute = 0)
        {
            Send(new NetMessage
            {
                Type = NetType.Intent,
                Intent = new NetIntent
                {
                    Kind = kind, CommandId = Guid.NewGuid().ToString("N"), Revision = Revision, DecisionId = decisionId,
                    OptionId = optionId, FromOptionId = fromOptionId, Amount = amount, Attribute = attribute
                }
            });
        }

        public void Receive(string payload)
        {
            var m = NetCodec.TryRead(payload);
            if (m == null) return;
            if (m.Type == NetType.Reject) { Rejected?.Invoke(m.Error); return; }
            if (m.Type != NetType.Lobby && m.Type != NetType.State) return;
            // Late packets of an older revision are ignored.
            if (m.Type == NetType.State && Started && m.Revision < Revision) return;
            PlayerId = m.YourPlayerId;
            Started = m.Started;
            Revision = m.Revision;
            DifficultyId = m.DifficultyId;
            Seats = m.Seats ?? new List<NetSeat>();
            State = m.State;
            LastEvents = m.Events ?? new List<string>();
            LobbyMessage = m.Error;
            Changed?.Invoke();
        }

        private void Send(NetMessage message) => _send(NetCodec.Write(message));
    }
}
