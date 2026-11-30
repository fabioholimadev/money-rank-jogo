using System.Collections.Generic;
using MoneyRank.Domain.V4;
using UnityEngine;
using UnityEngine.UI;

namespace MoneyRank.V4.Presentation
{
    /// <summary>Screens before a match: main menu (local, online, settings) and device settings.</summary>
    public sealed partial class V4Hud
    {
        private RectTransform _menuRoot;

        private void InitMenus()
        {
            _menuRoot = V4Ui.Rect(_canvas.transform, "Menu", UiAnchor.Stretch, 0, 0, 0, 0);
            // Modals, panels and the end screen stay above the menus.
            _menuRoot.SetSiblingIndex(_setupRoot.GetSiblingIndex() + 1);
        }

        private void HideMenus()
        {
            if (_menuRoot == null) return;
            _onlinePage = false;
            CancelInvoke(nameof(ShowSettings));
            V4Ui.Clear(_menuRoot);
            _menuRoot.gameObject.SetActive(false);
        }

        private void OpenMenuPage(float dim)
        {
            _onlinePage = false;
            CancelInvoke(nameof(ShowSettings));
            _session = null;
            BindRemote(null);
            _matchRoot.gameObject.SetActive(false);
            _setupRoot.gameObject.SetActive(false);
            V4Ui.Clear(_setupRoot); V4Ui.Clear(_modalRoot); V4Ui.Clear(_panelRoot); V4Ui.Clear(_endRoot);
            _menuRoot.gameObject.SetActive(true);
            ClearNotices();
            ResetFocusTargets();
            V4Ui.Clear(_menuRoot);
            V4Ui.Box(_menuRoot, "Bg", new Color(0.02f, 0.02f, 0.025f, dim), UiAnchor.Stretch, 0, 0, 0, 0);
        }

        // ================================================================== MAIN MENU

        public void ShowMenu(string message = null)
        {
            OpenMenuPage(1f);
            V4Ui.Label(_menuRoot, "MONEY RANK", 96, V4Ui.Gold, TextAnchor.MiddleCenter, UiAnchor.TC, 0, 90, 1200, 116, FontStyle.Bold);
            V4Ui.Label(_menuRoot, "Educação financeira, fiscal e cidadania", 28, V4Ui.TextMuted, TextAnchor.MiddleCenter, UiAnchor.TC, 0, 206, 1200, 40);

            MenuCard(-480f, "Jogar Local (Mestrando)", "Um mestre conduz a mesa", "Tabuleiro físico, dados e moeda reais ou virtuais, display do cofre opcional. 2 a 4 jogadores.", true, () => ShowSetup());
            MenuCard(0f, "Jogar Online", "Cada um na sua tela", "Crie uma sala ou entre com um código. Sem tabuleiro físico, sem Arduino e sem mestre: a sala aplica as regras.", false, ShowOnlineEntry);
            MenuCard(480f, "Configurações", "Este aparelho", "Tela, animações, apelido do online e display do cofre.", false, ShowSettings);

            var saves = V4Session.NewSaveList();
            if (saves.Count > 0)
                V4Ui.Btn(_menuRoot, "Continuar última partida", 28, V4Ui.Teal, Color.white, UiAnchor.BC, 0, 150, 520, 72, ContinueLast);
            if (!Application.isMobilePlatform)
                V4Ui.Btn(_menuRoot, "Sair do jogo", 24, V4Ui.PanelLight, V4Ui.TextMain, UiAnchor.BR, 24, 24, 220, 56, Application.Quit);
            if (!string.IsNullOrEmpty(message))
                V4Ui.Label(_menuRoot, "Erro: " + message, 22, V4Ui.Bad, TextAnchor.MiddleCenter, UiAnchor.BC, 0, 80, 1500, 56);
            V4Ui.Label(_menuRoot, "V4 · pré-teste", 20, V4Ui.TextMuted, TextAnchor.MiddleLeft, UiAnchor.BL, 24, 24, 300, 32);
        }

        private void MenuCard(float x, string title, string headline, string description, bool primary, System.Action click)
        {
            if (primary) V4Ui.Card(_menuRoot, "Halo", V4Ui.Gold, UiAnchor.C, x, -30, 446, 426, 24);
            var button = V4Ui.Btn(_menuRoot, title, 34, V4Ui.Raised, V4Ui.Gold, UiAnchor.C, x, -30, 440, 420, () => click());
            var tint = button.colors; tint.normalColor = Color.white; tint.highlightedColor = tint.selectedColor = new Color(0.86f, 0.86f, 0.86f); button.colors = tint;
            V4Ui.Round(button.GetComponent<Image>(), 22);
            // The title stays the first label of the button (it names the button); the rest is complementary.
            var label = button.GetComponentInChildren<Text>();
            V4Ui.Place(label.rectTransform, UiAnchor.TC, 0, 40, 400, 106);
            V4Ui.Box(button.transform, "Rule", V4Ui.Gold, UiAnchor.TC, 0, 160, 80, 4);
            V4Ui.Label(button.transform, headline, 30, V4Ui.TextMain, TextAnchor.MiddleCenter, UiAnchor.TC, 0, 180, 410, 44, FontStyle.Bold);
            V4Ui.Label(button.transform, description, 26, V4Ui.TextMain, TextAnchor.UpperCenter, UiAnchor.TC, 0, 236, 400, 176);
            if (primary) FocusTarget(button);
        }

        // ================================================================== SETTINGS

        public void ShowSettings()
        {
            OpenMenuPage(1f);
            FocusTarget(V4Ui.Btn(_menuRoot, "Voltar", 22, V4Ui.PanelLight, V4Ui.TextMain, UiAnchor.TL, 24, 24, 160, 52, () => ShowMenu()));
            V4Ui.Label(_menuRoot, "Configurações", 56, V4Ui.Gold, TextAnchor.MiddleCenter, UiAnchor.TC, 0, 40, 900, 76, FontStyle.Bold);
            var window = V4Ui.Rect(_menuRoot, "Window", UiAnchor.TC, 0, 140, 1200, 510);
            V4Ui.Card(window, "Bg", V4Ui.Panel, UiAnchor.Stretch, 0, 0, 0, 0, 22);
            var y = 20f;

            Heading(window, "TELA", ref y);
            SettingRow(window, "Modo de exibição", y, new[] { ("Tela cheia", Screen.fullScreen), ("Janela", !Screen.fullScreen) },
                i => { Screen.fullScreenMode = i == 0 ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed; Invoke(nameof(ShowSettings), 0.2f); });
            y += 68f;
            var sizes = new[] { (1280, 720), (1600, 900), (1920, 1080) };
            var options = new (string, bool)[sizes.Length];
            for (var i = 0; i < sizes.Length; i++) options[i] = (sizes[i].Item1 + " × " + sizes[i].Item2, Screen.width == sizes[i].Item1 && Screen.height == sizes[i].Item2);
            SettingRow(window, "Resolução", y, options, i => { Screen.SetResolution(sizes[i].Item1, sizes[i].Item2, Screen.fullScreenMode); Invoke(nameof(ShowSettings), 0.2f); });
            y += 68f;
            SettingRow(window, "Animações de dados e moeda", y, new[] { ("Completas", !V4Settings.ReducedAnimations), ("Reduzidas", V4Settings.ReducedAnimations) },
                i => { V4Settings.ReducedAnimations = i == 1; ShowSettings(); });
            y += 84f;

            Heading(window, "ONLINE", ref y);
            V4Ui.Label(window, "Apelido neste aparelho", 24, V4Ui.TextMain, TextAnchor.MiddleLeft, UiAnchor.TL, 40, y, 420, 56);
            V4Ui.Input(window, V4Settings.Nickname, 24, UiAnchor.TL, 480, y, 420, 56, v => V4Settings.Nickname = v, "Digite seu apelido").characterLimit = 18;
            y += 62f;
            V4Ui.Label(window, "Fica salvo aqui e preenche a entrada do jogo online.", 22, V4Ui.TextMuted, TextAnchor.MiddleLeft, UiAnchor.TL, 480, y, 690, 34);

            // Hardware is optional and only used by the local table: it sits in its own outlined box.
            var hardware = V4Ui.Rect(_menuRoot, "Hardware", UiAnchor.TC, 0, 674, 1200, 250);
            var box = V4Ui.Card(hardware, "Bg", V4Ui.Raised, UiAnchor.Stretch, 0, 0, 0, 0, 22);
            var edge = box.gameObject.AddComponent<Outline>(); edge.effectColor = V4Ui.Border; edge.effectDistance = new Vector2(2f, -2f);
            y = 18f;
            Heading(hardware, "HARDWARE OPCIONAL — DISPLAY DO COFRE (ARDUINO)", ref y);
            V4Ui.Label(hardware, "Só para o jogo local com o cofre físico. O jogo funciona normalmente sem ele.", 22, V4Ui.TextMain, TextAnchor.MiddleLeft, UiAnchor.TL, 40, y, 1120, 34);
            y += 46f;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            var saved = V4Settings.CofferPort;
            var names = new List<string> { V4Settings.CofferAuto, V4Settings.CofferNone };
            foreach (var port in MoneyRank.Infrastructure.V4.WindowsSerialCofferTransport.ListCandidatePorts())
                if (names.Count < 5) names.Add(port);
            var choices = new (string, bool)[names.Count];
            for (var i = 0; i < names.Count; i++)
                choices[i] = (names[i] == V4Settings.CofferAuto ? "Detectar" : names[i] == V4Settings.CofferNone ? "Sem display" : names[i], saved == names[i]);
            SettingRow(hardware, "Porta ao iniciar a partida", y, choices, i => { V4Settings.CofferPort = names[i]; ShowSettings(); });
            y += 66f;
            V4Ui.Label(hardware, "Durante a partida o painel do mestre mostra o estado do display e permite trocar a porta.", 22, V4Ui.TextMuted, TextAnchor.MiddleLeft, UiAnchor.TL, 40, y, 1120, 34);
#else
            V4Ui.Label(hardware, "Disponível apenas no computador Windows do mestre.", 22, V4Ui.TextMuted, TextAnchor.MiddleLeft, UiAnchor.TL, 40, y, 1100, 40);
#endif
        }

        private static void Heading(Transform window, string text, ref float y)
        {
            V4Ui.Label(window, text, 22, V4Ui.Gold, TextAnchor.MiddleLeft, UiAnchor.TL, 40, y, 1120, 32, FontStyle.Bold);
            y += 40f;
        }

        private static void SettingRow(Transform window, string label, float y, IReadOnlyList<(string, bool)> options, System.Action<int> choose)
        {
            V4Ui.Label(window, label, 24, V4Ui.TextMain, TextAnchor.MiddleLeft, UiAnchor.TL, 40, y, 420, 56);
            var width = Mathf.Min(220f, (680f - (options.Count - 1) * 10f) / options.Count);
            for (var i = 0; i < options.Count; i++)
            {
                var index = i;
                var selected = options[i].Item2;
                V4Ui.Btn(window, (selected ? "✓ " : string.Empty) + options[i].Item1, 22, selected ? V4Ui.Gold : V4Ui.PanelLight, selected ? V4Ui.Ink : V4Ui.TextMain,
                    UiAnchor.TL, 480 + i * (width + 10f), y, width, 56, () => choose(index)).name = "Setting " + label + " " + i;
            }
        }
    }
}
