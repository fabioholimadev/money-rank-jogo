using System;
using System.Collections.Generic;
using System.Linq;
using MoneyRank.Domain.V4;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace MoneyRank.V4.Presentation
{
    /// <summary>Master HUD (uGUI built in code): setup, match, decision modal, fiscal/history panels. Never calculates rules.</summary>
    public sealed partial class V4Hud : MonoBehaviour
    {
        private enum SidePanel { None, Fiscal, History, Rules, Players, YearSummary }

        public Action<V4Session> SessionStarted;
        public Action BackToSetup;

        private V4Session _session;
        private Canvas _canvas;
        private RectTransform _setupRoot, _matchRoot, _modalRoot, _panelRoot, _endRoot;
        private RectTransform _cardsRoot, _sideRoot, _controlRoot;
        private Text _toast;
        private SidePanel _panel = SidePanel.None;
        private bool _modalDismissed;
        private string _lastDecisionId;
        private string _selectedOption;
        private string _swapFrom;
        private bool _swapMode;

        public void Init()
        {
            var cgo = new GameObject("V4Canvas");
            cgo.transform.SetParent(transform, false);
            _canvas = cgo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = cgo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            // Expand keeps the whole 1920x1080 design area visible on any aspect ratio (4:3 tablet, 16:10, ultrawide): no clipping/overlap.
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            cgo.AddComponent<GraphicRaycaster>();

            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<InputSystemUIInputModule>();
            }
            _setupRoot = V4Ui.Rect(_canvas.transform, "Setup", UiAnchor.Stretch, 0, 0, 0, 0);
            _matchRoot = V4Ui.Rect(_canvas.transform, "Match", UiAnchor.Stretch, 0, 0, 0, 0);
            _panelRoot = V4Ui.Rect(_canvas.transform, "SidePanel", UiAnchor.Stretch, 0, 0, 0, 0);
            _modalRoot = V4Ui.Rect(_canvas.transform, "Modal", UiAnchor.Stretch, 0, 0, 0, 0);
            _endRoot = V4Ui.Rect(_canvas.transform, "End", UiAnchor.Stretch, 0, 0, 0, 0);
            _matchRoot.gameObject.SetActive(false);
            InitMenus();
            InitOverlay();
        }

        // ================================================================== SETUP

        private int _setupCount = 2;
        private bool _setupSolo;
        private string _setupDifficulty = "medio";
        private int _setupBattery = 1;
        private readonly string[] _setupProf = { "P01", "P02", "P03", "P04" };
        private readonly string[] _setupColor = { "verde", "vermelho", "azul", "amarelo" };
        private readonly string[] _setupName = { "Jogador 1", "Jogador 2", "Jogador 3", "Jogador 4" };
        private string _setupMessage;

        public void ShowSetup(string message = null)
        {
            _session = null;
            _setupMessage = message;
            HideMenus();
            _matchRoot.gameObject.SetActive(false);
            V4Ui.Clear(_modalRoot); V4Ui.Clear(_panelRoot); V4Ui.Clear(_endRoot);
            _setupRoot.gameObject.SetActive(true);
            BuildSetup();
        }

        private void BuildSetup()
        {
            V4Ui.Clear(_setupRoot);
            ResetFocusTargets();
            var content = V4Assets.Content;
            V4Ui.Box(_setupRoot, "Bg", new Color(0.02f, 0.02f, 0.025f, 1f), UiAnchor.Stretch, 0, 0, 0, 0);
            V4Ui.Label(_setupRoot, "MONEY RANK", 80, V4Ui.Gold, TextAnchor.MiddleCenter, UiAnchor.TC, 0, 14, 1200, 106, FontStyle.Bold);
            V4Ui.Btn(_setupRoot, "Voltar", 22, V4Ui.PanelLight, V4Ui.TextMain, UiAnchor.TL, 24, 24, 160, 52, () => ShowMenu());
            V4Ui.Label(_setupRoot, "Jogar Local (Mestrando) · painel do mestre com tabuleiro físico", 26, V4Ui.TextMuted, TextAnchor.MiddleCenter, UiAnchor.TC, 0, 118, 1400, 40);

            V4Ui.Label(_setupRoot, "Jogadores", 28, V4Ui.TextMain, TextAnchor.MiddleLeft, UiAnchor.TL, 140, 170, 200, 48, FontStyle.Bold);
            for (var n = 2; n <= 4; n++)
            {
                var count = n;
                V4Ui.Btn(_setupRoot, n.ToString(), 28, _setupCount == n && !_setupSolo ? V4Ui.Gold : V4Ui.PanelLight, _setupCount == n && !_setupSolo ? V4Ui.Ink : V4Ui.TextMain,
                    UiAnchor.TL, 330 + (n - 2) * 70, 170, 60, 48, () => { _setupSolo = false; _setupCount = count; BuildSetup(); });
            }
            V4Ui.Btn(_setupRoot, "Solo (demonstração)", 22, _setupSolo ? V4Ui.Gold : V4Ui.PanelLight, _setupSolo ? V4Ui.Ink : V4Ui.TextMain,
                UiAnchor.TL, 560, 170, 260, 48, () => { _setupSolo = true; _setupCount = 1; BuildSetup(); });

            for (var i = 0; i < _setupCount; i++)
            {
                var idx = i;
                var y = 236 + i * 128;
                V4Ui.Card(_setupRoot, "Row" + i, V4Ui.Panel, UiAnchor.TL, 120, y, 1690, 120);
                V4Ui.Box(_setupRoot, "Stripe" + i, V4Assets.PawnColor(_setupColor[i]), UiAnchor.TL, 120, y, 10, 120);
                V4Ui.Label(_setupRoot, "Jogador " + (i + 1), 24, V4Ui.TextMain, TextAnchor.MiddleLeft, UiAnchor.TL, 148, y + 10, 200, 36, FontStyle.Bold);
                V4Ui.Input(_setupRoot, _setupName[i], 24, UiAnchor.TL, 148, y + 56, 250, 50, v => _setupName[idx] = string.IsNullOrWhiteSpace(v) ? "Jogador " + (idx + 1) : v.Trim());
                var k = 0;
                foreach (var prof in content.Professions)
                {
                    var pid = prof.Id;
                    var taken = Enumerable.Range(0, _setupCount).Any(j => j != idx && _setupProf[j] == pid);
                    var selected = _setupProf[idx] == pid;
                    var b = V4Ui.Btn(_setupRoot, prof.Name, 20, selected ? V4Ui.Gold : V4Ui.PanelLight,
                        selected ? V4Ui.Ink : V4Ui.TextMain, UiAnchor.TL, 416 + k * 174, y + 10, 166, 48, () => { _setupProf[idx] = pid; BuildSetup(); });
                    b.name = "Prof " + idx + " " + pid;
                    b.interactable = !taken;
                    V4Ui.Label(_setupRoot, prof.Ability, 18, selected ? V4Ui.Gold : V4Ui.TextMuted, TextAnchor.UpperCenter, UiAnchor.TL, 416 + k * 174, y + 66, 166, 50);
                    k++;
                }
                var ck = 0;
                foreach (var col in V4Engine.Colors)
                {
                    var cname = col;
                    var takenColor = Enumerable.Range(0, _setupCount).Any(j => j != idx && _setupColor[j] == cname);
                    var sel = _setupColor[idx] == cname;
                    var surface = V4Assets.PawnColor(cname);
                    var ink = V4Ui.OnColor(ref surface);
                    var cb = V4Ui.Btn(_setupRoot, sel ? "✓" : string.Empty, 26, surface, ink, UiAnchor.TL, 1466 + ck * 84, y + 10, 76, 48, () => { _setupColor[idx] = cname; BuildSetup(); });
                    cb.name = "Color " + idx + " " + cname;
                    cb.GetComponent<V4ButtonStyle>().KeepColors = true;
                    cb.interactable = !takenColor;
                    V4Ui.Label(_setupRoot, takenColor ? cname + "\nem uso" : cname, 18, takenColor ? V4Ui.TextMuted : V4Ui.TextMain, TextAnchor.UpperCenter, UiAnchor.TL, 1462 + ck * 84, y + 66, 84, 50);
                    ck++;
                }
            }

            var by = 236 + _setupCount * 128 + 14;
            V4Ui.Label(_setupRoot, "Dificuldade", 26, V4Ui.TextMain, TextAnchor.MiddleLeft, UiAnchor.TL, 140, by, 200, 48, FontStyle.Bold);
            var diffs = new[] { ("facil", "Fácil"), ("medio", "Médio"), ("dificil", "Difícil") };
            for (var d = 0; d < diffs.Length; d++)
            {
                var id = diffs[d].Item1; var sel = _setupDifficulty == id;
                V4Ui.Btn(_setupRoot, diffs[d].Item2, 24, sel ? V4Ui.Gold : V4Ui.PanelLight, sel ? V4Ui.Ink : V4Ui.TextMain, UiAnchor.TL, 340 + d * 150, by, 140, 48, () => { _setupDifficulty = id; BuildSetup(); });
            }
            V4Ui.Label(_setupRoot, "Bateria", 26, V4Ui.TextMain, TextAnchor.MiddleLeft, UiAnchor.TL, 820, by, 120, 48, FontStyle.Bold);
            for (var b = 1; b <= 2; b++)
            {
                var bat = b;
                V4Ui.Btn(_setupRoot, "B" + b, 24, _setupBattery == b ? V4Ui.Gold : V4Ui.PanelLight, _setupBattery == b ? V4Ui.Ink : V4Ui.TextMain, UiAnchor.TL, 950 + (b - 1) * 90, by, 80, 48, () => { _setupBattery = bat; BuildSetup(); });
            }
            V4Ui.Label(_setupRoot, "Bateria = conjunto de valores do pré-teste (B1: linha de base; B2: segunda configuração).", 20, V4Ui.TextMuted, TextAnchor.MiddleLeft, UiAnchor.TL, 1140, by - 4, 660, 58);

            FocusTarget(V4Ui.Btn(_setupRoot, "INICIAR PARTIDA", 40, V4Ui.Gold, V4Ui.Ink, UiAnchor.BC, 0, 96, 520, 84, StartMatch));
            if (!string.IsNullOrEmpty(_setupMessage))
                V4Ui.Label(_setupRoot, "Erro: " + _setupMessage, 22, V4Ui.Bad, TextAnchor.MiddleCenter, UiAnchor.BC, 0, 20, 1500, 56);
        }

        private void StartMatch()
        {
            var content = V4Assets.Content;
            var diffId = "B" + _setupBattery + "_" + _setupDifficulty;
            var setups = new List<V4PlayerSetup>();
            for (var i = 0; i < _setupCount; i++)
                setups.Add(new V4PlayerSetup { Id = "p" + (i + 1), Name = _setupName[i], ProfessionId = _setupProf[i], Color = _setupColor[i] });
            string error;
            var session = V4Session.StartNew(setups, new V4Config { DifficultyId = diffId, Mode = "local", SoloDemo = _setupSolo }, out error);
            if (session == null) { _setupMessage = error; BuildSetup(); return; }
            SessionStarted?.Invoke(session);
        }

        private void ContinueLast()
        {
            var ids = V4Session.NewSaveList();
            if (ids.Count == 0) return;
            string error;
            var session = V4Session.Resume(ids[ids.Count - 1], out error);
            if (session == null) { ShowMenu(error); return; }
            SessionStarted?.Invoke(session);
        }

        // ================================================================== MATCH

        public void Bind(V4Session session)
        {
            if (_session != null) _session.Changed -= Refresh;
            _session = session;
            _session.Changed += Refresh;
            HideMenus();
            _setupRoot.gameObject.SetActive(false);
            _matchRoot.gameObject.SetActive(true);
            _panel = SidePanel.None; _modalDismissed = false; _lastDecisionId = null; _selectedOption = null; _swapMode = false;
            _seenHistory = session.S.History.Count;
            _summaryYearShown = session.S.YearIndex - 1;
            // Initial reading (playtest): a new match opens on the rules, attributes and abilities of each player.
            if (!session.S.History.Any(h => h.Kind == "move")) _panel = SidePanel.Rules;
            V4Ui.Clear(_matchRoot);
            BuildMatchFrame();
            // A new session starts with no display link: reuse the port of the previous match, or follow the saved setting.
            var previousPort = _serialPort;
            ReleaseDisplay();
            _busy = false;
            BindRemote(session.Remote);
            if (session.IsOnline) session.Presenter = PresentRemoteResult;
            Refresh();
            if (session.IsOnline) return;                                   // online has no physical coffer display
            var preferred = previousPort ?? V4Settings.CofferPort;
            if (preferred == V4Settings.CofferNone) return;
            if (preferred != V4Settings.CofferAuto) ConnectDisplay(preferred, quiet: true);
            else if (!Application.isEditor) AutoDetectDisplayOnStart();     // in the Editor (tests) the master clicks "Detectar display"
        }

        private void ReleaseDisplay()
        {
            if (_detect != null) { StopCoroutine(_detect); _detect = null; _detectingPort = null; }
            _serial?.Dispose(); _serial = null; _serialPort = null; _lastLinkKey = null;
        }

        private void BuildMatchFrame()
        {
            // Opaque: the 3D laptop's "MONEY RANK" screen sits behind the bar and showed through, cut by the buttons.
            var bar = V4Ui.Box(_matchRoot, "TopBar", V4Ui.Panel, UiAnchor.TL, 0, 0, 1920, 72).rectTransform;
            bar.anchorMax = new Vector2(1f, 1f); bar.sizeDelta = new Vector2(0f, 72f);
            V4Ui.Label(_matchRoot, "MONEY RANK", 34, V4Ui.Gold, TextAnchor.MiddleLeft, UiAnchor.TL, 24, 0, 270, 72, FontStyle.Bold);
            BuildTopButtons();
            _cardsRoot = V4Ui.Rect(_matchRoot, "Cards", UiAnchor.TL, 12, 84, 392, 980);
            _sideRoot = V4Ui.Rect(_matchRoot, "Side", UiAnchor.TR, 12, 84, 392, 980);
            _controlRoot = V4Ui.Rect(_matchRoot, "Control", UiAnchor.BC, 0, 8, 1100, 212);
            ClearNotices();
        }

        /// <summary>Height left for the side columns under the top bar (taller than 980 on 4:3 screens).</summary>
        private float ColumnHeight => Mathf.Max(980f, ((RectTransform)_canvas.transform).rect.height - 100f);

        private void BuildTopButtons()
        {
            var x = 16f;
            void Add(string label, float width, Action click, bool primary = false)
            {
                V4Ui.Btn(_matchRoot, label, 22, primary ? V4Ui.Gold : V4Ui.PanelLight, primary ? V4Ui.Ink : V4Ui.TextMain, UiAnchor.TR, x, 12, width, 48, () => click());
                x += width + 8f;
            }
            if (_session.IsOnline)
            {
                _leaveArmed = false;
                Add("Sair da sala", 150f, ConfirmLeave);
                Add("Histórico", 120f, () => TogglePanel(SidePanel.History));
                Add("Fiscal", 100f, () => TogglePanel(SidePanel.Fiscal));
            }
            else
            {
                Add("Menu", 100f, () => BackToSetup?.Invoke());
                Add("Histórico", 120f, () => TogglePanel(SidePanel.History));
                Add("Fiscal", 100f, () => TogglePanel(SidePanel.Fiscal));
                Add("Exportar", 120f, DoExport);
                Add("Desfazer", 120f, DoUndo);
                Add("Salvar", 100f, () => { _session.Persist(); if (_session.LastSaveError == null) Toast("✓ Partida salva."); else ToastError("Falha ao salvar: " + _session.LastSaveError); });
                Add("Jogadores", 130f, () => TogglePanel(SidePanel.Players));
            }
            Add("Regras", 110f, () => TogglePanel(SidePanel.Rules), true);
        }

        private bool _leaveArmed;
        private float _leaveArmedUntil;

        /// <summary>Leaving a running room needs a second click, so nobody drops out by accident.</summary>
        private void ConfirmLeave()
        {
            if (_leaveArmed && Time.unscaledTime < _leaveArmedUntil) { _leaveArmed = false; BackToSetup?.Invoke(); return; }
            _leaveArmed = true; _leaveArmedUntil = Time.unscaledTime + 4f;
            Toast("Clique em \"Sair da sala\" de novo para confirmar.");
        }

        private void DoUndo()
        {
            var r = _session.Undo("correção do mestre");
            if (r.Ok) Toast("Última ação desfeita (histórico e ledger preservados)."); else ToastError(r.Error);
        }

        private void DoExport()
        {
            try { var files = _session.Export(); Toast("Exportado: " + files[0].Replace('\\', '/')); }
            catch (Exception ex) { ToastError("Falha na exportação: " + ex.Message); }
        }

        private PlayerState Current => _session.S.TurnOrder.Count == 0 ? null : _session.Engine.CurrentPlayer;

        private void Refresh()
        {
            if (_session == null || _cardsRoot == null) return;
            var s = _session.S;
            RememberCanvasSize();
            AnnounceNewEvents();
            BuildTopBarInfo();
            BuildCards();
            BuildSide();
            BuildControl();
            BuildPanel();
            if (s.Pending != null && s.Pending.Id != _lastDecisionId) { _lastDecisionId = s.Pending.Id; _modalDismissed = false; _selectedOption = null; _swapMode = false; }
            if (s.Pending == null) { _lastDecisionId = null; _selectedOption = null; _swapMode = false; }
            BuildModal();
            BuildEnd();
            ApplyBlocking();
            if (!string.IsNullOrEmpty(_session.LastMessage) && _toast != null && string.IsNullOrEmpty(_toast.text)) Toast(_session.LastMessage);
            else PlaceNotices();
        }

        private Transform _topInfo;
        private void BuildTopBarInfo()
        {
            if (_topInfo != null) Destroy(_topInfo.gameObject);
            var s = _session.S;
            var root = V4Ui.Rect(_matchRoot, "TopInfo", UiAnchor.TL, 300, 0, 636, 72);
            _topInfo = root;
            var diff = _session.Engine.Difficulty;
            var cur = Current;
            var turn = cur == null ? "—" : cur.Name + " · " + _session.Content.Profession(cur.ProfessionId).Name;
            var left = _session.Engine.Rules.RoundsPerYear - (s.CompletedRounds % _session.Engine.Rules.RoundsPerYear);
            V4Ui.Fit(V4Ui.Label(root, (_session.IsOnline ? "Online · " : string.Empty) + "Rodada " + s.RoundIndex + " · Ano " + s.YearIndex + " · fecha em " + left + (left == 1 ? " rodada" : " rodadas"), 22, V4Ui.TextMain, TextAnchor.MiddleLeft, UiAnchor.TL, 0, 4, 636, 32));
            V4Ui.Fit(V4Ui.Label(root, "VEZ: " + turn + " · " + DifficultyName(diff.Difficulty) + " (B" + diff.Battery + ")", 22, V4Ui.Gold, TextAnchor.MiddleLeft, UiAnchor.TL, 0, 36, 636, 32, FontStyle.Bold));
        }

        // ------------------------------------------------------------------ side column (bank, cofre, log)

        private void BuildSide()
        {
            V4Ui.Clear(_sideRoot);
            var s = _session.S;
            var bankHeight = _session.IsOnline ? 300f : 340f;
            var bank = V4Ui.Rect(_sideRoot, "Bank", UiAnchor.TL, 0, 0, 392, bankHeight);
            V4Ui.Card(bank, "Bg", V4Ui.Panel, UiAnchor.Stretch, 0, 0, 0, 0);
            V4Ui.Label(bank, "BANCO E COFRE", 18, V4Ui.Gold, TextAnchor.MiddleLeft, UiAnchor.TL, 16, 6, 360, 26, FontStyle.Bold);
            V4Ui.Label(bank, "Banco", 18, V4Ui.TextMuted, TextAnchor.MiddleLeft, UiAnchor.TL, 16, 34, 360, 24);
            V4Ui.Label(bank, V4Ui.Money(s.BankCash), 28, V4Ui.TextMain, TextAnchor.MiddleLeft, UiAnchor.TL, 16, 56, 360, 38, FontStyle.Bold);
            V4Ui.Label(bank, "Cofre público", 18, V4Ui.TextMuted, TextAnchor.MiddleLeft, UiAnchor.TL, 16, 96, 360, 24);
            V4Ui.Label(bank, V4Ui.Money(s.FundCash), 28, V4Ui.Good, TextAnchor.MiddleLeft, UiAnchor.TL, 16, 118, 360, 38, FontStyle.Bold);
            var reserves = s.Players.Sum(p => p.ReserveBalance);
            var receivables = s.Players.Sum(p => p.Receivables.Where(r => !r.Paid).Sum(r => r.TotalReturn));
            V4Ui.Label(bank, "Reservas guardadas: " + V4Ui.Number(reserves) + "\nParcerias a pagar: " + V4Ui.Number(receivables), 18, V4Ui.TextMuted, TextAnchor.UpperLeft, UiAnchor.TL, 16, 160, 360, 50);
            if (_session.IsOnline) BuildRoomStatus(bank);
            else BuildTableStatus(bank);
            if (s.LiquidityBlocked)
            {
                Button pause;
                if (!_session.IsOnline)
                    pause = V4Ui.Btn(_sideRoot, "PAUSADO: falta de troco/caixa — ajustei fisicamente", 18, V4Ui.Bad, V4Ui.Ink, UiAnchor.TL, 0, bankHeight + 8, 392, 54, () => { if (_session.ClearLiquidity("ajuste físico pelo mestre").Ok) Toast("Pausa liberada."); else ToastError("Falha."); });
                else
                {
                    pause = V4Ui.Btn(_sideRoot, _session.Remote.IsHost ? "PAUSADO: falta de caixa no banco — liberar" : "PAUSADO: falta de caixa no banco", 18, V4Ui.Bad, V4Ui.Ink, UiAnchor.TL, 0, bankHeight + 8, 392, 54, () => Run(() => _session.ClearLiquidity("liberado pelo anfitrião")));
                    pause.interactable = _session.Remote.IsHost;
                }
            }
            BuildLog(s, bankHeight + 8 + (s.LiquidityBlocked ? 62 : 0));
        }

        private void BuildTableStatus(Transform bank)
        {
            var ok = _session.Engine.TotalCash() == _session.Engine.Rules.PhysicalMoneyTotal;
            V4Ui.Fit(V4Ui.Label(bank, "Caixa total " + V4Ui.Number(_session.Engine.TotalCash()) + (ok ? "  ✓ conferido" : "  ✗ DIVERGENTE"), 18, ok ? V4Ui.Good : V4Ui.Bad, TextAnchor.MiddleLeft, UiAnchor.TL, 16, 212, 360, 26));
            Color linkColor;
            var link = DisplayLinkText(out linkColor);
            V4Ui.Label(bank, link, 18, linkColor, TextAnchor.MiddleLeft, UiAnchor.TL, 16, 238, 368, 46, FontStyle.Bold);
            BuildDisplayPicker(bank);
        }

        private void BuildLog(V4State s, float top)
        {
            var lines = s.History.Where(x => !x.Undone && !string.IsNullOrEmpty(x.Detail)).Reverse().Take(6).ToList();
            var log = V4Ui.Rect(_sideRoot, "Log", UiAnchor.TL, 0, top, 392, 120);
            var background = V4Ui.Card(log, "Bg", V4Ui.Panel, UiAnchor.Stretch, 0, 0, 0, 0);
            V4Ui.Label(log, "EVENTOS RECENTES", 18, V4Ui.Gold, TextAnchor.MiddleLeft, UiAnchor.TL, 16, 6, 360, 28, FontStyle.Bold);
            var y = 42f;
            if (lines.Count == 0) y += V4Ui.Flow(log, "Nenhum evento ainda. Lance os dados para começar.", 22, V4Ui.TextMuted, 16, y, 360);
            var max = ColumnHeight - top;
            for (var i = 0; i < lines.Count; i++)
            {
                var h = lines[i];
                var used = V4Ui.Flow(log, h.Detail, 22, i == 0 || h.Kind == "undo" ? V4Ui.Gold : V4Ui.TextMain, 16, y, 362);
                if (y + used > max - 8f) { var cut = log.GetChild(log.childCount - 1).gameObject; cut.SetActive(false); Destroy(cut); break; }
                if (i == 0) V4Ui.Box(log, "Newest", V4Ui.Gold, UiAnchor.TL, 6, y + 2, 4, used - 4);
                y += used + 12f;
            }
            log.sizeDelta = new Vector2(392f, Mathf.Max(120f, y + 4f));
            background.raycastTarget = false;
        }

        // ------------------------------------------------------------------ coffer display (serial)

        private IDisposable _serial;
        private string _serialPort;
        private string _detectingPort;
        private Coroutine _detect;
        private float _nextLinkCheck;
        private string _lastLinkKey;
        /// <summary>Ticks connected without any valid reply before the HUD says the Arduino is not answering (~5 s).</summary>
        private const int NoReplyTicks = 300;

        /// <summary>Real link state for the master: port, whether the coffer sketch answered and what the display confirmed.</summary>
        private string DisplayLinkText(out Color color)
        {
            var c = _session.Coffer;
            color = V4Ui.TextMuted;
            if (_detectingPort != null) { color = V4Ui.Gold; return "Procurando o display… testando " + _detectingPort; }
            if (_serialPort == null) return "Display do cofre: sem display (saldo só na tela)";
            if (c.Status != CofferLinkStatus.Connected) { color = V4Ui.Bad; return "Display (" + _serialPort + "): porta indisponível, tentando de novo…"; }
            if (c.IsConfirmed) { color = V4Ui.Good; return "Display (" + _serialPort + "): ✓ mostrando " + V4Ui.Money(c.LastAckedBalance); }
            if (!c.DisplayAnswered && c.TicksWithoutReply > NoReplyTicks) { color = V4Ui.Bad; return "Display (" + _serialPort + "): porta aberta, Arduino não responde"; }
            color = V4Ui.Gold;
            return "Display (" + _serialPort + "): conectando…";
        }

        private void BuildDisplayPicker(Transform bank)
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            var detect = V4Ui.Btn(bank, _detect != null ? "Procurando…" : "Detectar display", 18, V4Ui.Gold, V4Ui.Ink, UiAnchor.TL, 10, 288, 160, 46, StartDisplayDetection);
            detect.interactable = _detect == null;
            // Only real serial/USB ports: the Bluetooth virtual ports (COM3..COM8 on this PC) can never be the Arduino.
            var ports = MoneyRank.Infrastructure.V4.WindowsSerialCofferTransport.ListCandidatePorts();
            var x = 176f;
            foreach (var port in ports.Take(2))
            {
                var name = port;
                var selected = name == _serialPort;
                V4Ui.Fit(V4Ui.Btn(bank, name, 18, selected ? V4Ui.Good : V4Ui.PanelLight, selected ? V4Ui.Ink : V4Ui.TextMain, UiAnchor.TL, x, 288, 52, 46, () => ConnectDisplay(name)).GetComponentInChildren<Text>(), 14);
                x += 58f;
            }
            if (ports.Count == 0) V4Ui.Label(bank, "Nenhuma porta USB", 18, V4Ui.TextMuted, TextAnchor.MiddleLeft, UiAnchor.TL, 178, 288, 100, 46);
            V4Ui.Btn(bank, "Sem display", 18, _serialPort == null ? V4Ui.Teal : V4Ui.PanelLight, V4Ui.TextMain, UiAnchor.TR, 10, 288, 90, 46, () => ConnectDisplay(null));
#endif
        }

        private void ConnectDisplay(string port, bool quiet = false)
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if (!quiet && _detect != null) { StopCoroutine(_detect); _detect = null; _detectingPort = null; }
            _serial?.Dispose();
            _serial = null;
            _serialPort = port;
            if (port == null) { _session.Coffer.SetTransport(null); if (!quiet) Toast("Display do cofre desconectado."); }
            else
            {
                var transport = new MoneyRank.Infrastructure.V4.WindowsSerialCofferTransport(port);
                _serial = transport;
                _session.Coffer.SetTransport(transport);
                if (!quiet) Toast("Conectando ao display em " + port + "… o status mostra quando ele confirmar o saldo.");
            }
            Refresh();
#endif
        }

        /// <summary>Tries every USB/serial port until the coffer sketch answers (PRONTO/ACK), so the master never needs to know the COM number.</summary>
        private void StartDisplayDetection()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if (_detect != null) return;
            _detect = StartCoroutine(DetectDisplay());
#endif
        }

        private System.Collections.IEnumerator DetectDisplay()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            var candidates = MoneyRank.Infrastructure.V4.WindowsSerialCofferTransport.ListCandidatePorts();
            foreach (var port in candidates)
            {
                _detectingPort = port;
                ConnectDisplay(port, quiet: true);
                var until = Time.realtimeSinceStartup + 4.5f;      // the Uno resets when the port opens (~2 s of bootloader)
                while (Time.realtimeSinceStartup < until && !_session.Coffer.DisplayAnswered) yield return null;
                if (_session.Coffer.DisplayAnswered)
                {
                    _detectingPort = null; _detect = null;
                    Toast("Display do cofre encontrado na " + port + ".");
                    Refresh();
                    yield break;
                }
            }
            _detectingPort = null; _detect = null;
            ConnectDisplay(null, quiet: true);
            Toast(candidates.Count == 0
                ? "Nenhuma porta USB encontrada: confira o cabo do Arduino."
                : "O display não respondeu em " + string.Join(", ", candidates) + ". Feche o Serial Monitor/Arduino IDE e confira se o sketch do cofre está gravado.");
            Refresh();
#else
            yield break;
#endif
        }

        /// <summary>The link changes without engine events (ACKs arrive on the serial thread): repaint the side column when it does.</summary>
        private void RefreshDisplayLinkIfChanged()
        {
            if (_session == null || _session.IsOnline || _sideRoot == null || Time.unscaledTime < _nextLinkCheck) return;
            _nextLinkCheck = Time.unscaledTime + 0.4f;
            var c = _session.Coffer;
            var key = _serialPort + "|" + _detectingPort + "|" + c.Status + "|" + c.DisplayAnswered + "|" + c.IsConfirmed + "|" + c.LastAckedBalance + "|" + (c.TicksWithoutReply > NoReplyTicks);
            if (key == _lastLinkKey) return;
            _lastLinkKey = key;
            BuildSide();
        }

        /// <summary>At match start, connect by itself when there is exactly one USB/serial port (the usual single-Arduino table).</summary>
        private void AutoDetectDisplayOnStart()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if (_serialPort == null && _detect == null && MoneyRank.Infrastructure.V4.WindowsSerialCofferTransport.ListCandidatePorts().Count == 1)
                StartDisplayDetection();
#endif
        }

        private void OnDestroy() { _serial?.Dispose(); }

        // ------------------------------------------------------------------ dice, coin and result banner

        /// <summary>Source of virtual dice (tests inject fixed values; default is random).</summary>
        public Func<(int, int)> DiceSource = () => (UnityEngine.Random.Range(1, 7), UnityEngine.Random.Range(1, 7));
        public Func<bool> CoinSource = () => UnityEngine.Random.value < 0.5f;
        public Action<int, int, Action> AnimateDice;
        public Action<bool, Action> AnimateCoin;

        private bool _busy;
        private int _physA, _physB;

        public bool Busy => _busy;

        private void Update()
        {
            UpdateNotices();
            RefreshDisplayLinkIfChanged();
            RebuildPendingLobby();
            RefreshOnResize();
            HandleKeyboard();
        }

        /// <summary>Virtual roll: the dice are thrown on the board and the result is applied when they settle.</summary>
        public void RollVirtual()
        {
            if (_busy || _session == null || _session.S.Phase != V4Phase.AwaitRoll) return;
            if (_session.IsOnline)
            {
                if (_session.Controls(Current.Id)) SendAndWait(() => _session.Remote.SendIntent(MoneyRank.Domain.V4.Online.IntentKind.Roll));
                return;
            }
            var dice = DiceSource();
            var cur = Current;
            _busy = true;
            Toast("Lançando os dados…");
            Refresh();
            var a = dice.Item1; var b = dice.Item2;
            Action apply = () => { _busy = false; ExecRoll(cur.Id, a, b); };
            if (AnimateDice != null && !V4Settings.ReducedAnimations) AnimateDice(a, b, apply); else apply();
        }

        private void ExecRoll(string playerId, int a, int b)
        {
            var r = _session.Exec(e => e.RegisterRoll(V4Session.NewCommandId(), playerId, a, b));
            if (!r.Ok) { ToastError(r.Error); return; }
            Toast(string.Empty);                       // drops the "rolling the dice" notice once the result is in
            ShowRollBanner(_session.S, a, b);
        }

        private void ShowRollBanner(V4State s, int a, int b)
        {
            var extra = s.RollAgain;
            ShowBanner(a + " + " + b + " = " + (a + b) + (a == b ? "   DADOS IGUAIS!" : string.Empty) + (extra ? "\nJoga de novo depois desta casa (extra " + s.ExtraRollsUsed + "/" + _session.Engine.Rules.DoublesExtraRollsMax + ")" : (a == b ? "\nLimite de jogadas extras atingido: a vez passa." : string.Empty)));
        }

        private void RollPhysical()
        {
            if (_busy || _physA < 1 || _physB < 1) return;
            var cur = Current;
            var a = _physA; var b = _physB;
            _physA = 0; _physB = 0;
            ExecRoll(cur.Id, a, b);
        }

        /// <summary>Virtual coin: flips on the board, then registers FELIZ/TRISTE for the pending fiscal decision.</summary>
        private void FlipVirtualCoin(PendingDecision d)
        {
            if (_busy) return;
            if (_session.IsOnline)
            {
                SendAndWait(() => _session.Remote.SendIntent(MoneyRank.Domain.V4.Online.IntentKind.Coin, d.Id));
                return;
            }
            var happy = CoinSource();
            _busy = true;
            Refresh();   // hides the modal so the coin is visible
            Action apply = () =>
            {
                _busy = false;
                ShowBanner(happy ? "MOEDA: FELIZ" : "MOEDA: TRISTE", 2.2f);
                Run(() => _session.Exec(e => e.RegisterCoin(V4Session.NewCommandId(), d.Id, d.PlayerId, happy)));
            };
            if (AnimateCoin != null && !V4Settings.ReducedAnimations) AnimateCoin(happy, apply); else apply();
        }

        // ------------------------------------------------------------------ control bar

        private void BuildControl()
        {
            V4Ui.Clear(_controlRoot);
            var s = _session.S;
            var cur = Current;
            if (cur == null || s.Phase == V4Phase.GameEnd) return;
            V4Ui.Card(_controlRoot, "Bg", V4Ui.Panel, UiAnchor.Stretch, 0, 0, 0, 0);
            if (_session.IsOnline && BuildWaitingControl(s, cur)) return;
            var prof = _session.Content.Profession(cur.ProfessionId);
            if (s.Phase == V4Phase.AwaitRoll)
            {
                var extra = s.ExtraRollsUsed > 0 ? "  ·  jogada extra " + s.ExtraRollsUsed + "/" + _session.Engine.Rules.DoublesExtraRollsMax + " (dados iguais)" : string.Empty;
                V4Ui.Fit(V4Ui.Label(_controlRoot, (_session.IsOnline ? "Sua vez, " + cur.Name + ": lance os dois dados" : cur.Name + ", sua vez: lance os dois dados ou registre os físicos") + extra, 24, extra.Length > 0 ? V4Ui.Gold : V4Ui.TextMain, TextAnchor.MiddleLeft, UiAnchor.TL, 20, 8, 1060, 34, FontStyle.Bold));
                var roll = V4Ui.Btn(_controlRoot, _busy ? "Lançando…" : "LANÇAR DADOS", 30, V4Ui.Gold, V4Ui.Ink, UiAnchor.TL, 20, 48, _session.IsOnline ? 320 : 236, 100, RollVirtual);
                roll.interactable = !_busy;
                FocusTarget(roll);

                if (!_session.IsOnline) BuildPhysicalDice();

                var slot = 0;
                void Extra(string label, Color color, Action click, bool enabled = true)
                {
                    var b = V4Ui.Btn(_controlRoot, label, 18, color, V4Ui.TextMain, UiAnchor.TL, 788 + (slot % 2) * 156, 48 + (slot / 2) * 54, 148, 46, () => click());
                    b.interactable = enabled;
                    slot++;
                }
                if (prof.Id == V4Engine.AbilityMotorista && !cur.AbilityUsedThisYear)
                {
                    Extra("Pausa: −2 Cortisol", V4Ui.Teal, () => Run(() => _session.DriverFlex(cur.Id, AttributeId.Cortisol)), !_busy);
                    Extra("Pausa: −2 Toxina", V4Ui.Teal, () => Run(() => _session.DriverFlex(cur.Id, AttributeId.Toxina)), !_busy);
                }
                if (cur.ReserveBalance > 0) Extra("Resgatar reserva (" + V4Ui.Number(cur.ReserveBalance) + ")", V4Ui.PanelLight, () => Redeem(cur, cur.ReserveBalance));
                if (cur.CheckpointRights > 0) Extra("Instalar checkpoint (" + cur.CheckpointRights + ")", V4Ui.PanelLight, () => Run(() => _session.InstallCheckpoint(cur.Id)));

                var firstTurn = !s.History.Any(h => h.Kind == "move" && h.PlayerId == cur.Id);
                var hint = firstTurn
                    ? "Primeiro turno: toque em LANÇAR DADOS" + (_session.IsOnline ? string.Empty : " (ou marque Dado 1 e Dado 2 e Registrar)") + ". Depois escolha uma opção na casa e confirme. Dúvidas: botão Regras."
                    : prof.Ability + ": " + prof.AbilityText;
                V4Ui.Fit(V4Ui.Label(_controlRoot, hint, 22, firstTurn ? V4Ui.Gold : V4Ui.TextMuted, TextAnchor.UpperLeft, UiAnchor.TL, 20, 157, 1060, 54));   // clears the focus ring of the buttons above
            }
            else if (s.Phase == V4Phase.AwaitDecision)
            {
                V4Ui.Label(_controlRoot, "Decisão pendente de " + s.Players.First(p => p.Id == s.Pending.PlayerId).Name + ".", 28, V4Ui.TextMain, TextAnchor.MiddleLeft, UiAnchor.TL, 20, 20, 1000, 44, FontStyle.Bold);
                FocusTarget(V4Ui.Btn(_controlRoot, "Abrir decisão", 28, V4Ui.Gold, V4Ui.Ink, UiAnchor.TL, 20, 88, 320, 80, () => { _modalDismissed = false; Refresh(); }));
            }
            else
            {
                V4Ui.Label(_controlRoot, "Fechamento do ano em andamento…", 28, V4Ui.TextMain, TextAnchor.MiddleLeft, UiAnchor.TL, 20, 20, 1000, 44, FontStyle.Bold);
            }
        }

        private void BuildPhysicalDice()
        {
            for (var row = 0; row < 2; row++)
            {
                var y = 48 + row * 54;
                V4Ui.Label(_controlRoot, "Dado " + (row + 1), 20, V4Ui.TextMain, TextAnchor.MiddleLeft, UiAnchor.TL, 268, y, 74, 46, FontStyle.Bold);
                var first = row == 0;
                for (var d = 1; d <= 6; d++)
                {
                    var face = d;
                    var chosen = (first ? _physA : _physB) == d;
                    V4Ui.Btn(_controlRoot, d.ToString(), 22, chosen ? V4Ui.Gold : V4Ui.PanelLight, chosen ? V4Ui.Ink : V4Ui.TextMain, UiAnchor.TL, 344 + (d - 1) * 54, y, 46, 46,
                        () => { if (first) _physA = face; else _physB = face; BuildControl(); }).name = "Die" + (row + 1) + " " + d;
                }
            }
            var reg = V4Ui.Btn(_controlRoot, "Registrar", 20, V4Ui.Teal, V4Ui.TextMain, UiAnchor.TL, 668, 48, 112, 100, RollPhysical);
            reg.interactable = !_busy && _physA > 0 && _physB > 0;
        }

        private void Redeem(PlayerState p, int amount)
        {
            var value = Mathf.Min(amount, p.ReserveBalance);
            if (_session.IsOnline) { Run(() => _session.Redeem(p.Id, value)); return; }
            var r = _session.Redeem(p.Id, value);
            if (r.Ok) Toast("✓ Resgate de " + V4Ui.Money(value) + "."); else ToastError(r.Error);
        }

        /// <summary>Runs a player action: applied at once on the local table, sent to the room (and locked) when online.</summary>
        private void Run(Func<V4Result> action)
        {
            if (_session.IsOnline) { if (!_busy) SendAndWait(() => action()); return; }
            var r = action();
            if (r.Ok) Toast(string.Empty); else ToastError(r.Error);
        }
    }
}
