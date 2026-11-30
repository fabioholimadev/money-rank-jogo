using System;
using System.Collections.Generic;
using System.Linq;
using MoneyRank.Domain.V4;
using MoneyRank.Domain.V4.Online;
using UnityEngine;
using UnityEngine.UI;

namespace MoneyRank.V4.Presentation
{
    /// <summary>Online screens: room entry, lobby, and the parts of the match that differ from the local table.</summary>
    public sealed partial class V4Hud
    {
        private V4OnlineRoom _room;
        private bool _inMatch;
        private string _roomCode = string.Empty;
        private string _lobbyName;

        private V4OnlineRoom Room
        {
            get
            {
                if (_room != null) return _room;
                _room = gameObject.AddComponent<V4OnlineRoom>();
                _room.Changed += OnRoomChanged;
                _room.Lost += reason => { _inMatch = false; _busy = false; BackToSetup?.Invoke(); ShowMenu(reason); };
                return _room;
            }
        }

        /// <summary>Leaves the room (if any). Called when the player goes back to the menu.</summary>
        public async void LeaveRoom()
        {
            _inMatch = false; _busy = false;
            if (_room != null) await _room.Close();
        }

        private void OnRoomChanged()
        {
            var client = _room.Client;
            if (client != null && client.Started)
            {
                if (_inMatch) return;                  // answers during a match are handled by the bound client
                _inMatch = true;
                var session = new V4Session(client);
                HideMenus();
                SessionStarted?.Invoke(session);
                return;
            }
            if (!_inMatch && _menuRoot.gameObject.activeSelf && _onlinePage)
            {
                // Rebuilding while the nickname is being typed would drop the text: wait until the field is released.
                if (_lobbyInput != null && _lobbyInput.isFocused) { _lobbyDirty = true; return; }
                if (client != null) BuildLobby(); else BuildOnlineEntry();
            }
        }

        private V4OnlineClient _boundRemote;
        private bool _animatingRemote;

        /// <summary>
        /// Listens to the room's answers to release the controls. Subscribed after the session, so the new state (or the
        /// start of its animation) is already in place when these run.
        /// </summary>
        private void BindRemote(V4OnlineClient remote)
        {
            if (_boundRemote != null) { _boundRemote.Changed -= OnRemoteAnswer; _boundRemote.Rejected -= OnRemoteRejected; }
            _boundRemote = remote;
            _animatingRemote = false;
            if (remote == null) return;
            remote.Changed += OnRemoteAnswer;
            remote.Rejected += OnRemoteRejected;
        }

        private void OnRemoteAnswer()
        {
            if (_animatingRemote || _session == null) return;
            _busy = false;
            Toast(string.Empty);
            Refresh();
        }

        private void OnRemoteRejected(string reason)
        {
            if (_session == null) return;
            if (!_animatingRemote) _busy = false;
            ToastError(reason);
            Refresh();
        }

        private bool _onlinePage;
        private InputField _lobbyInput;
        private bool _lobbyDirty;

        private void RebuildPendingLobby()
        {
            if (!_lobbyDirty || (_lobbyInput != null && _lobbyInput.isFocused)) return;
            _lobbyDirty = false;
            if (_onlinePage && !_inMatch && _room != null && _room.Connected) BuildLobby();
        }

        public void ShowOnlineEntry()
        {
            _inMatch = false;
            if (Room.Connected) BuildLobby(); else BuildOnlineEntry();
        }

        private void OpenOnlinePage()
        {
            OpenMenuPage(1f);
            _onlinePage = true;
        }

        private void LeaveOnlinePage()
        {
            LeaveRoom();
            ShowMenu();
        }

        private void BuildOnlineEntry()
        {
            OpenOnlinePage();
            V4Ui.Btn(_menuRoot, "Voltar", 22, V4Ui.PanelLight, V4Ui.TextMain, UiAnchor.TL, 24, 24, 160, 52, LeaveOnlinePage);
            V4Ui.Label(_menuRoot, "Jogar Online", 56, V4Ui.Gold, TextAnchor.MiddleCenter, UiAnchor.TC, 0, 60, 900, 76, FontStyle.Bold);
            V4Ui.Label(_menuRoot, "Cada jogador usa o próprio aparelho. A sala rola os dados, lança a moeda e aplica as regras.", 26, V4Ui.TextMuted, TextAnchor.MiddleCenter, UiAnchor.TC, 0, 142, 1400, 40);

            var name = V4Ui.Rect(_menuRoot, "NameBox", UiAnchor.TC, 0, 204, 960, 150);
            V4Ui.Label(name, "Seu apelido (salvo neste aparelho)", 24, V4Ui.TextMain, TextAnchor.MiddleLeft, UiAnchor.TL, 0, 0, 960, 36, FontStyle.Bold);
            V4Ui.Input(name, V4Settings.Nickname, 28, UiAnchor.TL, 0, 42, 960, 64, v => V4Settings.Nickname = v, "Digite seu apelido").characterLimit = 18;
            V4Ui.Label(name, "Troque aqui, em Configurações ou na sala de espera.", 22, V4Ui.TextMuted, TextAnchor.MiddleLeft, UiAnchor.TL, 0, 112, 960, 34);

            var create = V4Ui.Rect(_menuRoot, "CreateBox", UiAnchor.TC, -250, 376, 460, 350);
            V4Ui.Card(create, "Bg", V4Ui.Raised, UiAnchor.Stretch, 0, 0, 0, 0, 22);
            V4Ui.Label(create, "Criar uma sala", 32, V4Ui.Gold, TextAnchor.MiddleCenter, UiAnchor.TC, 0, 24, 420, 44, FontStyle.Bold);
            V4Ui.Label(create, "Você recebe um código para os outros entrarem e também joga.", 22, V4Ui.TextMain, TextAnchor.UpperCenter, UiAnchor.TC, 0, 90, 400, 100);
            var createButton = V4Ui.Btn(create, "Criar sala", 28, V4Ui.Gold, V4Ui.Ink, UiAnchor.BC, 0, 28, 400, 80, async () => await Room.Create(Nickname()));
            createButton.interactable = !Room.Busy;
            FocusTarget(createButton);

            var join = V4Ui.Rect(_menuRoot, "JoinBox", UiAnchor.TC, 250, 376, 460, 350);
            V4Ui.Card(join, "Bg", V4Ui.Raised, UiAnchor.Stretch, 0, 0, 0, 0, 22);
            V4Ui.Label(join, "Entrar com código", 32, V4Ui.Gold, TextAnchor.MiddleCenter, UiAnchor.TC, 0, 24, 420, 44, FontStyle.Bold);
            V4Ui.Label(join, "Código da sala", 24, V4Ui.TextMain, TextAnchor.MiddleLeft, UiAnchor.TC, 0, 86, 400, 36, FontStyle.Bold);
            var input = V4Ui.Input(join, _roomCode, 32, UiAnchor.TC, 0, 128, 400, 68, v => _roomCode = v.Trim().ToUpperInvariant(), "Código da sala");
            input.characterLimit = 16;
            const string askCode = "Peça o código a quem criou a sala.", typeCode = "Digite o código para liberar o botão.";
            var joinHint = V4Ui.Fit(V4Ui.Label(join, _roomCode.Length > 0 ? askCode : typeCode, 22, V4Ui.TextMuted, TextAnchor.MiddleCenter, UiAnchor.TC, 0, 204, 430, 34));
            var joinButton = V4Ui.Btn(join, "Entrar na sala", 28, V4Ui.Gold, V4Ui.Ink, UiAnchor.BC, 0, 20, 400, 80, async () => await Room.Join(Nickname(), _roomCode));
            joinButton.interactable = !Room.Busy && _roomCode.Length > 0;
            input.onValueChanged.AddListener(v => { _roomCode = v.Trim().ToUpperInvariant(); joinButton.interactable = !Room.Busy && _roomCode.Length > 0; joinHint.text = _roomCode.Length > 0 ? askCode : typeCode; });

            var status = Room.Busy && string.IsNullOrEmpty(Room.Status) ? "Aguardando a sala…" : Room.Status;
            if (!string.IsNullOrEmpty(status))
            {
                var plate = V4Ui.Rect(_menuRoot, "Status", UiAnchor.TC, 0, 752, 1100, 90);
                V4Ui.Card(plate, "Bg", V4Ui.Panel, UiAnchor.Stretch, 0, 0, 0, 0);
                V4Ui.Label(plate, status, 24, V4Ui.TextMain, TextAnchor.MiddleCenter, UiAnchor.Stretch, 16, 6, 16, 6, FontStyle.Bold);
            }
        }

        private static string DifficultyName(string id) => id == "facil" ? "Fácil" : id == "medio" ? "Médio" : id == "dificil" ? "Difícil" : id;

        /// <summary>A button that cannot be clicked but still carries information must not fade out.</summary>
        private static void KeepReadable(Button button)
        {
            button.GetComponent<V4ButtonStyle>().KeepColors = true;
        }

        private static string Nickname() => V4Settings.Nickname.Length == 0 ? "Jogador" : V4Settings.Nickname;

        private void BuildLobby() => BuildLobby(Room.Client, Room.Code, Room.Status);

        /// <summary>Draws the waiting room for any client (also used by scene tests, without Unity services).</summary>
        public void BuildLobby(V4OnlineClient client, string code, string status)
        {
            OpenOnlinePage();
            var content = V4Assets.Content;
            var me = client.Me;
            V4Ui.Btn(_menuRoot, "Sair da sala", 22, V4Ui.PanelLight, V4Ui.TextMain, UiAnchor.TL, 24, 24, 200, 52, LeaveOnlinePage);
            V4Ui.Label(_menuRoot, "Sala de espera", 48, V4Ui.Gold, TextAnchor.MiddleCenter, UiAnchor.TC, 0, 30, 900, 64, FontStyle.Bold);

            var side = V4Ui.Rect(_menuRoot, "CodeBox", UiAnchor.TL, 80, 130, 520, 800);
            V4Ui.Card(side, "Bg", V4Ui.Raised, UiAnchor.Stretch, 0, 0, 0, 0, 22);
            V4Ui.Label(side, "CÓDIGO DA SALA", 22, V4Ui.TextMuted, TextAnchor.MiddleCenter, UiAnchor.TC, 0, 30, 480, 36, FontStyle.Bold);
            V4Ui.Label(side, code, 72, V4Ui.Gold, TextAnchor.MiddleCenter, UiAnchor.TC, 0, 76, 500, 100, FontStyle.Bold);
            Button copy = null;
            copy = V4Ui.Btn(side, "Copiar código", 22, V4Ui.PanelLight, V4Ui.TextMain, UiAnchor.TC, 0, 190, 300, 56,
                () => { GUIUtility.systemCopyBuffer = code; copy.GetComponentInChildren<Text>().text = "✓ Código copiado"; });

            V4Ui.Label(side, "Dificuldade", 22, V4Ui.TextMain, TextAnchor.MiddleCenter, UiAnchor.TC, 0, 290, 480, 36, FontStyle.Bold);
            // The room stores one configuration id; the screen splits it into difficulty and battery, like the local setup.
            var current = content.Difficulties.FirstOrDefault(d => d.Id == client.DifficultyId) ?? content.Difficulties.First();
            void Choice(string label, string name, bool selected, string id, float x, float y, float width)
            {
                var button = V4Ui.Btn(side, (selected ? "✓ " : string.Empty) + label, 22, selected ? V4Ui.Gold : V4Ui.PanelLight, selected ? V4Ui.Ink : V4Ui.TextMain,
                    UiAnchor.TL, x, y, width, 54, () => client.Configure(id));
                button.name = name;
                button.interactable = client.IsHost && id != null;
                if (selected) KeepReadable(button);
            }
            var k = 0;
            foreach (var level in content.Difficulties.Select(d => d.Difficulty).Distinct().ToList())
            {
                var target = content.Difficulties.FirstOrDefault(d => d.Difficulty == level && d.Battery == current.Battery);
                Choice(DifficultyName(level), "Difficulty " + level, current.Difficulty == level, target?.Id, 40 + k * 150, 334, 140);
                k++;
            }
            V4Ui.Label(side, "Bateria", 22, V4Ui.TextMain, TextAnchor.MiddleCenter, UiAnchor.TC, 0, 406, 480, 36, FontStyle.Bold);
            k = 0;
            foreach (var battery in content.Difficulties.Select(d => d.Battery).Distinct().ToList())
            {
                var target = content.Difficulties.FirstOrDefault(d => d.Difficulty == current.Difficulty && d.Battery == battery);
                Choice("B" + battery, "Battery " + battery, current.Battery == battery, target?.Id, 40 + k * 225, 450, 215);
                k++;
            }
            V4Ui.Label(side, "B1: linha de base do pré-teste. B2: segunda configuração.", 22, V4Ui.TextMuted, TextAnchor.UpperCenter, UiAnchor.TC, 0, 524, 470, 66);
            if (client.IsHost)
            {
                var start = V4Ui.Btn(side, "INICIAR PARTIDA ONLINE", 28, V4Ui.Gold, V4Ui.Ink, UiAnchor.BC, 0, 90, 440, 84, client.Start);
                start.interactable = string.IsNullOrEmpty(client.LobbyMessage);
                FocusTarget(start);
            }
            else V4Ui.Label(side, "Quem criou a sala inicia a partida.", 22, V4Ui.TextMuted, TextAnchor.MiddleCenter, UiAnchor.BC, 0, 100, 480, 60);
            V4Ui.Label(side, string.IsNullOrEmpty(client.LobbyMessage) ? "✓ Todos prontos." : client.LobbyMessage, 22, string.IsNullOrEmpty(client.LobbyMessage) ? V4Ui.Good : V4Ui.TextMain, TextAnchor.MiddleCenter, UiAnchor.BC, 0, 24, 480, 56);

            // seats
            for (var i = 0; i < content.Rules.PlayersMax; i++)
            {
                var row = V4Ui.Rect(_menuRoot, "Seat" + i, UiAnchor.TL, 630, 130 + i * 112, 1210, 100);
                V4Ui.Card(row, "Bg", V4Ui.Panel, UiAnchor.Stretch, 0, 0, 0, 0);
                if (i >= client.Seats.Count)
                {
                    V4Ui.Label(row, "Aguardando jogador…", 24, V4Ui.TextMuted, TextAnchor.MiddleCenter, UiAnchor.Stretch, 0, 0, 0, 0);
                    continue;
                }
                var seat = client.Seats[i];
                var profession = content.Profession(seat.ProfessionId);
                V4Ui.Card(row, "Stripe", V4Assets.PawnColor(seat.Color), UiAnchor.TL, 0, 10, 10, 80, 4);
                V4Ui.Label(row, seat.Name + (me != null && seat.PlayerId == me.PlayerId ? " (você)" : string.Empty) + (seat.IsHost ? " · criou a sala" : string.Empty), 28, V4Ui.TextMain, TextAnchor.MiddleLeft, UiAnchor.TL, 32, 12, 720, 40, FontStyle.Bold);
                V4Ui.Label(row, profession.Name + " · peões " + seat.Color + " · " + profession.Ability, 22, V4Ui.TextMuted, TextAnchor.MiddleLeft, UiAnchor.TL, 32, 54, 820, 34);
                var state = seat.IsHost ? "ANFITRIÃO" : seat.Ready ? "✓ PRONTO" : "escolhendo…";
                V4Ui.Label(row, state, 24, seat.IsHost || seat.Ready ? V4Ui.Good : V4Ui.TextMuted, TextAnchor.MiddleRight, UiAnchor.TR, 24, 28, 300, 44, FontStyle.Bold);
            }

            if (me != null) BuildMySeat(client, me, content);
            V4Ui.Label(_menuRoot, status, 24, V4Ui.TextMain, TextAnchor.MiddleCenter, UiAnchor.BC, 0, 20, 1500, 48);
        }

        private void BuildMySeat(V4OnlineClient client, NetSeat me, V4ContentSet content)
        {
            var box = V4Ui.Rect(_menuRoot, "Mine", UiAnchor.TL, 630, 590, 1210, 340);
            V4Ui.Card(box, "Bg", V4Ui.Raised, UiAnchor.Stretch, 0, 0, 0, 0, 22);
            V4Ui.Label(box, "MINHA ESCOLHA", 22, V4Ui.Gold, TextAnchor.MiddleLeft, UiAnchor.TL, 30, 14, 400, 32, FontStyle.Bold);
            V4Ui.Label(box, "Apelido", 22, V4Ui.TextMuted, TextAnchor.MiddleLeft, UiAnchor.TL, 30, 60, 120, 48);
            _lobbyName = me.Name;
            var input = V4Ui.Input(box, _lobbyName, 24, UiAnchor.TL, 150, 60, 360, 48, v =>
            {
                if (string.IsNullOrWhiteSpace(v) || v.Trim() == me.Name) return;
                V4Settings.Nickname = v;
                client.Select(v, null, null, me.Ready);
            });
            input.characterLimit = 18;
            _lobbyInput = input;

            var k = 0;
            foreach (var profession in content.Professions)
            {
                var id = profession.Id;
                var selected = me.ProfessionId == id;
                var taken = client.Seats.Any(x => x.PlayerId != me.PlayerId && x.ProfessionId == id);
                var button = V4Ui.Btn(box, (selected ? "✓ " : string.Empty) + profession.Name + (taken ? " (em uso)" : string.Empty), 22, selected ? V4Ui.Gold : V4Ui.PanelLight, selected ? V4Ui.Ink : V4Ui.TextMain,
                    UiAnchor.TL, 30 + (k % 3) * 386, 124 + (k / 3) * 58, 374, 50, () => client.Select(null, id, null, me.Ready));
                button.interactable = !taken;
                k++;
            }
            var c = 0;
            foreach (var color in V4Engine.Colors)
            {
                var name = color;
                var taken = client.Seats.Any(x => x.PlayerId != me.PlayerId && x.Color == name);
                var surface = V4Assets.PawnColor(name);
                var ink = V4Ui.OnColor(ref surface);
                var button = V4Ui.Btn(box, taken ? name + " (em uso)" : me.Color == name ? "✓ " + name : name, 20, taken ? V4Ui.Track : surface, taken ? V4Ui.TextMain : ink,
                    UiAnchor.TL, 30 + c * 190, 256, 178, 56, () => client.Select(null, null, name, me.Ready));
                button.interactable = !taken;
                if (taken) { KeepReadable(button); V4Ui.Box(button.transform, "Swatch", V4Assets.PawnColor(name), UiAnchor.BC, 0, 4, 140, 6); }
                c++;
            }
            if (!me.IsHost)
                V4Ui.Btn(box, me.Ready ? "Ainda escolhendo" : "ESTOU PRONTO", 26, me.Ready ? V4Ui.PanelLight : V4Ui.Good, me.Ready ? V4Ui.TextMain : V4Ui.Ink,
                    UiAnchor.TR, 24, 256, 360, 56, () => client.Select(null, null, null, !me.Ready));
        }

        // ------------------------------------------------------------------ match

        /// <summary>Locks the controls until the room answers (new state or refusal).</summary>
        private void SendAndWait(Action send)
        {
            _busy = true;
            Toast("Aguardando a sala…");
            Refresh();
            send();
        }

        private void PresentRemoteResult(V4State next, RngRecord record, Action apply)
        {
            _busy = true;
            _animatingRemote = true;
            Refresh();
            var coin = record.Kind == "coin";
            var happy = coin && string.Equals(record.Value, "feliz", StringComparison.OrdinalIgnoreCase);
            Action done = () =>
            {
                _busy = false;
                _animatingRemote = false;
                Toast(string.Empty);
                apply();
                if (coin) ShowBanner(happy ? "MOEDA: FELIZ" : "MOEDA: TRISTE", 2.2f);
                else ShowRollBanner(next, next.LastDie1, next.LastDie2);
            };
            if (V4Settings.ReducedAnimations) done();
            else if (coin && AnimateCoin != null) AnimateCoin(happy, done);
            else if (!coin && AnimateDice != null) AnimateDice(next.LastDie1, next.LastDie2, done);
            else done();
        }

        /// <summary>Side block of an online match: public balances and who is connected.</summary>
        private void BuildRoomStatus(Transform bank)
        {
            var y = 212f;
            V4Ui.Label(bank, "Sala " + (_room == null ? string.Empty : _room.Code), 18, V4Ui.Gold, TextAnchor.MiddleLeft, UiAnchor.TL, 16, y, 360, 26, FontStyle.Bold);
            var connected = _session.Remote.Seats.Count(x => x.Connected);
            var missing = _session.Remote.Seats.Where(x => !x.Connected).Select(x => x.Name).ToList();
            V4Ui.Label(bank, connected + " de " + _session.Remote.Seats.Count + " conectados" + (missing.Count > 0 ? "\nAguardando voltar: " + string.Join(", ", missing) : string.Empty),
                18, missing.Count > 0 ? V4Ui.Bad : V4Ui.Good, TextAnchor.UpperLeft, UiAnchor.TL, 16, y + 28, 360, 52);
        }

        /// <summary>Draws the control bar when this device has nothing to do. Returns false when it is this player's turn.</summary>
        private bool BuildWaitingControl(V4State s, PlayerState current)
        {
            string title, detail;
            if (s.Pending != null)
            {
                if (_session.Controls(s.Pending.PlayerId)) return false;
                var who = s.Players.First(p => p.Id == s.Pending.PlayerId);
                title = "Aguardando " + who.Name + " decidir";
                detail = s.Pending.HouseId == "SYS_IR" ? "Imposto de renda anual."
                    : string.IsNullOrEmpty(s.Pending.HouseId) ? "Habilidade profissional." : "Casa: " + _session.Content.House(s.Pending.HouseId).Title + ".";
            }
            else
            {
                if (s.Phase != V4Phase.AwaitRoll || _session.Controls(current.Id)) return false;
                title = "Vez de " + current.Name;
                detail = "Os dados aparecem aqui quando forem lançados.";
            }
            V4Ui.Label(_controlRoot, title, 34, V4Ui.TextMain, TextAnchor.MiddleCenter, UiAnchor.TC, 0, 50, 1040, 52, FontStyle.Bold);
            V4Ui.Label(_controlRoot, detail, 24, V4Ui.TextMuted, TextAnchor.MiddleCenter, UiAnchor.TC, 0, 112, 1040, 44);
            return true;
        }
    }
}
