using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MoneyRank.Domain.V4;
using MoneyRank.Domain.V4.Online;
using MoneyRank.V4.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MoneyRank.Tests.PlayMode.V4
{
    /// <summary>Main menu routing and the online match screen, driven by an in-process room (no Unity services).</summary>
    public sealed class V4MenuAndOnlineSceneTests
    {
        private static Button[] Buttons(string text) => Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
            .Where(b => b.gameObject.activeInHierarchy)
            .Where(b => { var t = b.GetComponentInChildren<Text>(); return t != null && t.text == text; }).ToArray();

        private static bool Click(string text)
        {
            var button = Buttons(text).FirstOrDefault(b => b.interactable);
            if (button == null) return false;
            button.onClick.Invoke();
            return true;
        }

        private static bool Shows(string fragment) => Object.FindObjectsByType<Text>(FindObjectsSortMode.None)
            .Any(t => t.gameObject.activeInHierarchy && t.text.Contains(fragment));

        private static IEnumerator Frames(int n = 2) { for (var i = 0; i < n; i++) yield return null; }

        [UnityTest]
        public IEnumerator TheGameOpensOnTheMenuAndEveryEntryComesBack()
        {
            yield return SceneManager.LoadSceneAsync("MoneyRankV4");
            yield return Frames();
            Assert.That(Buttons("Jogar Local (Mestrando)").Length, Is.EqualTo(1));
            Assert.That(Buttons("Jogar Online").Length, Is.EqualTo(1));
            Assert.That(Buttons("Configurações").Length, Is.EqualTo(1));
            Assert.That(Buttons("INICIAR PARTIDA"), Is.Empty);

            Assert.That(Click("Jogar Local (Mestrando)"), Is.True);
            yield return Frames();
            Assert.That(Buttons("INICIAR PARTIDA").Length, Is.EqualTo(1));
            Assert.That(Click("Voltar"), Is.True);
            yield return Frames();

            Assert.That(Click("Configurações"), Is.True);
            yield return Frames();
            Assert.That(Shows("DISPLAY DO COFRE"), Is.True);
            Assert.That(Click("Voltar"), Is.True);
            yield return Frames();

            Assert.That(Click("Jogar Online"), Is.True);
            yield return Frames();
            Assert.That(Buttons("Criar sala").Length, Is.EqualTo(1));
            Assert.That(Buttons("Entrar na sala").Length, Is.EqualTo(1));
            Assert.That(Click("Voltar"), Is.True);
            yield return Frames();
            Assert.That(Buttons("Jogar Online").Length, Is.EqualTo(1));
        }

        private sealed class Room
        {
            public V4OnlineHost Host;
            public readonly Dictionary<ulong, V4OnlineClient> Clients = new Dictionary<ulong, V4OnlineClient>();
            public readonly Queue<int> Dice = new Queue<int>();

            public Room(bool start = true)
            {
                Host = new V4OnlineHost(V4Assets.Content, (c, p) => { if (Clients.TryGetValue(c, out var client)) client.Receive(p); },
                    f => Dice.Count > 0 ? Dice.Dequeue() : 1, () => true);
                for (ulong i = 0; i < 2; i++)
                {
                    var connection = i;
                    Clients[connection] = new V4OnlineClient(V4Assets.Content, "s" + i, p => Host.Receive(connection, p));
                    Clients[connection].Hello(i == 0 ? "Ana" : "Bia");
                }
                Clients[1].Select(null, null, null, true);
                if (start) Clients[0].Start();
            }
        }

        [UnityTest]
        public IEnumerator OnlineScreenHasNoBoardOrArduinoControlsAndOnlyTheOwnerActs()
        {
            yield return SceneManager.LoadSceneAsync("MoneyRankV4");
            yield return Frames();
            var boot = Object.FindAnyObjectByType<V4Bootstrap>();
            var room = new Room();
            boot.Hud.SessionStarted(new V4Session(room.Clients[1]));        // this screen is Bia, who plays second
            yield return Frames();
            Click("Fechar");
            yield return Frames();

            foreach (var forbidden in new[] { "Desfazer", "Salvar", "Jogadores", "Detectar display", "Sem display", "Registrar", "LANÇAR DADOS" })
                Assert.That(Buttons(forbidden), Is.Empty, forbidden);
            Assert.That(Shows("Display do cofre"), Is.False);
            Assert.That(Shows("Caixa total"), Is.False);
            Assert.That(Shows("físic"), Is.False);
            Assert.That(Shows("Vez de Ana"), Is.True);

            room.Dice.Enqueue(1); room.Dice.Enqueue(2);                      // Ana lands on H04, an essential expense
            room.Clients[0].SendIntent(IntentKind.Roll);
            yield return WaitFor(() => boot.Session.S.Pending != null);
            Assert.That(Shows("Aguardando Ana decidir"), Is.True);
            Assert.That(Buttons("CONFIRMAR"), Is.Empty, "another player's decision cannot be answered here");

            room.Clients[0].SendIntent(IntentKind.Choose, room.Clients[0].State.Pending.Id, room.Clients[0].State.Pending.OptionIds[0]);
            yield return Frames();
            room.Dice.Enqueue(1); room.Dice.Enqueue(2);
            Assert.That(Click("LANÇAR DADOS"), Is.True, "now it is this player's turn");
            yield return WaitFor(() => boot.Session.S.Pending != null && !boot.Hud.Busy);
            Assert.That(boot.Session.S.Pending.PlayerId, Is.EqualTo(room.Clients[1].PlayerId));
            Click("Fechar");
            yield return Frames();
            Assert.That(Click("Selecionar"), Is.True);
            yield return Frames();
            Assert.That(Click("CONFIRMAR"), Is.True);
            yield return Frames();
            Assert.That(boot.Session.S.Pending, Is.Null);
            Assert.That(boot.Hud.Busy, Is.False, "the controls are released once the room answers");
        }

        [UnityTest, Category("Visual")]
        public IEnumerator CaptureMenuSettingsAndOnlineScreens()
        {
            yield return SceneManager.LoadSceneAsync("MoneyRankV4");
            yield return Frames(30);
            var boot = Object.FindAnyObjectByType<V4Bootstrap>();
            yield return V4VisualCaptureTests.Shot("ui_01_menu", 1920, 1080);
            yield return V4VisualCaptureTests.Shot("ui_01_menu_1024", 1024, 768);
            Click("Configurações"); yield return Frames();
            yield return V4VisualCaptureTests.Shot("ui_02_settings", 1920, 1080);
            yield return V4VisualCaptureTests.Shot("ui_02_settings_1024", 1024, 768);
            Click("Voltar"); yield return Frames();
            Click("Jogar Online"); yield return Frames();
            yield return V4VisualCaptureTests.Shot("ui_03_online_entry", 1920, 1080);
            yield return V4VisualCaptureTests.Shot("ui_03_online_entry_1024", 1024, 768);

            var waiting = new Room(start: false);
            boot.Hud.BuildLobby(waiting.Clients[0], "AB12CD", string.Empty); yield return Frames();
            Assert.That(Shows("Bia"), Is.True);
            Assert.That(Buttons("INICIAR PARTIDA ONLINE").Single().interactable, Is.True);
            yield return V4VisualCaptureTests.Shot("ui_04_lobby", 1920, 1080);
            yield return V4VisualCaptureTests.Shot("ui_04_lobby_1024", 1024, 768);

            var room = new Room();
            boot.Hud.SessionStarted(new V4Session(room.Clients[0]));
            yield return Frames();
            Click("Fechar"); yield return Frames();
            yield return V4VisualCaptureTests.Shot("ui_05_online_my_turn", 1920, 1080);
            yield return V4VisualCaptureTests.Shot("ui_05_online_my_turn_1024", 1024, 768);
            room.Dice.Enqueue(1); room.Dice.Enqueue(2);
            Click("LANÇAR DADOS");
            yield return WaitFor(() => boot.Session.S.Pending != null && !boot.Hud.Busy);
            yield return V4VisualCaptureTests.Shot("ui_06_online_decision", 1920, 1080);
        }

        private static IEnumerator WaitFor(System.Func<bool> condition, float seconds = 12f)
        {
            var until = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < until) yield return null;
            Assert.That(condition(), Is.True, "timed out waiting for the animation/state");
            yield return null; yield return null;
        }
    }
}
