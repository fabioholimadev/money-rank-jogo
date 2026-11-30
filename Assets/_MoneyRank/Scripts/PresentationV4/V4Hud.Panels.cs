using System.Linq;
using MoneyRank.Domain.V4;
using UnityEngine;

namespace MoneyRank.V4.Presentation
{
    /// <summary>
    /// Panels added after the 27/11/2026 playtest: rules/attributes/abilities reading, players joining and leaving,
    /// and the annual close summary. The HUD only reads engine state and sends commands; it never calculates rules.
    /// </summary>
    public sealed partial class V4Hud
    {
        private int _seenHistory;
        private int _summaryYearShown;
        private int _summaryYear;
        private string _confirmRemoveId;
        private string _joinName = "Novo jogador";
        private string _joinProfession;
        private string _joinColor;

        private void TogglePanel(SidePanel panel)
        {
            _panel = _panel == panel ? SidePanel.None : panel;
            _glossary = false;
            _confirmRemoveId = null;
            Refresh();
        }

        private string PanelTitle()
        {
            switch (_panel)
            {
                case SidePanel.Fiscal: return "Painel fiscal (pendências)";
                case SidePanel.Rules: return _glossary ? "Glossário do jogo" : "Regras, atributos e habilidades";
                case SidePanel.Players: return "Jogadores: entrada e saída";
                case SidePanel.YearSummary: return "Fechamento do ano " + _summaryYear + ": o que cada um recebeu e pagou";
                default: return "Histórico de eventos";
            }
        }

        /// <summary>Shows notices for automatic abilities and opens the year summary when an annual close finishes.</summary>
        private void AnnounceNewEvents()
        {
            var s = _session.S;
            for (var i = _seenHistory; i < s.History.Count; i++)
            {
                var h = s.History[i];
                if (h.Undone || h.PlayerId == null) continue;
                var p = s.Players.FirstOrDefault(x => x.Id == h.PlayerId);
                if (p == null) continue;
                if (h.Kind == "ability" && h.Detail != null && h.Detail.Contains("automaticamente"))
                    ShowBanner("HABILIDADE: " + _session.Content.Profession(p.ProfessionId).Ability.ToUpperInvariant() + "\n" + p.Name + " avança o dobro de casas nesta barra", 4f);
                else if (h.Kind == "join" || h.Kind == "leave") Toast(h.Detail);
            }
            _seenHistory = s.History.Count;

            var closed = s.YearSummaries.Where(l => l.Year < s.YearIndex && l.Year > _summaryYearShown).Select(l => l.Year).DefaultIfEmpty(0).Max();
            if (closed > 0 && s.Phase != V4Phase.YearClose && s.Pending == null)
            {
                _summaryYearShown = closed;
                _summaryYear = closed;
                _panel = SidePanel.YearSummary;
            }
        }

        private void BuildExtraPanel(RectTransform win, float winW)
        {
            switch (_panel)
            {
                case SidePanel.Rules: BuildRulesPanel(win); break;
                case SidePanel.Players: BuildPlayersPanel(win); break;
                case SidePanel.YearSummary: BuildYearSummaryPanel(win); break;
            }
        }

        // ------------------------------------------------------------------ rules, attributes and abilities

        private bool _glossary;

        private void BuildRulesPanel(RectTransform win)
        {
            var e = _session.Engine;
            var r = e.Rules;
            var diff = e.Difficulty;
            var steps = r.PositiveCycleSteps;
            var route = _session.Content.RouteOf(V4Engine.Colors[0]).Count;

            void Tab(string label, bool glossary, float x)
            {
                var on = _glossary == glossary;
                V4Ui.Btn(win, label, 22, on ? V4Ui.Gold : V4Ui.Raised, on ? V4Ui.Ink : V4Ui.TextMain, UiAnchor.TR, x, 12, 200, 48, () => { _glossary = glossary; Refresh(); });
            }
            Tab("Glossário", true, 180);
            Tab("Como jogar", false, 392);

            if (_glossary) { BuildGlossary(win); return; }

            var blocks = new[]
            {
                ("COMO JOGAR E VENCER",
                    "1. Na sua vez, lance os 2 dados e ande a soma no tabuleiro de fora.\n" +
                    "2. Resolva a casa em que parou: escolha uma opção e confirme.\n" +
                    "3. As escolhas mudam dinheiro e barras. Barra positiva cheia avança o peão no Ludo (centro); barra negativa cheia faz recuar.\n" +
                    "Vence quem concluir primeiro os " + r.PawnCount + " peões do Ludo. Dinheiro não decide a vitória."),
                ("PONTOS E ATRIBUTOS",
                    "Positivos — Conhecimento, Investimento e Cidadania: a cada " + r.AttributeThreshold + " pontos a barra enche e o peão ativo avança " + steps + " casas no Ludo (com carro: " + steps * r.VehicleAdvanceMultiplier + ").\n" +
                    "Negativos — Toxina, Cortisol e Dívidas: barra cheia = o peão recua " + r.NegativeCycleSteps + " casa. " + r.HealthCyclesToHospital + " barras de Toxina OU de Cortisol desde a última alta = internação. Dívidas nunca interna."),
                ("COMO OS PONTOS SÃO CALCULADOS",
                    "Pontos ganhos = valor da carta × multiplicador da profissão × multiplicador da dificuldade (sempre números inteiros). Reduções (valores negativos) não são multiplicadas. O que sobra numa barra continua para a próxima."),
                ("TURNO",
                    "Lance os 2 dados e ande a soma no tabuleiro; só a casa de chegada vale. Dados iguais: resolve a casa e joga de novo (até " + r.DoublesExtraRollsMax + " jogadas extras)."),
                ("ANO E IMPOSTO DE RENDA",
                    r.RoundsPerYear + " rodadas = 1 ano. No fechamento: todos recebem o salário, depois cada um decide o IR (" + diff.IncomeTaxPct + "% do salário): pagar ao cofre ou sonegar (moeda). Também entram o retorno das parcerias e o rendimento da reserva." + (_session.IsOnline ? string.Empty : " Novos jogadores só entram no início de um ano.")),
                ("HOSPITAL",
                    "Público: o cofre paga " + V4Ui.Money(diff.PublicHospitalCost) + " e o jogador perde " + diff.PublicHospitalTurns + " turnos. Particular: " + V4Ui.Money(diff.PrivateHospitalCost) + " e perde " + diff.PrivateHospitalTurns + " turno. " +
                    (diff.EliminateWithoutResources ? "Nesta dificuldade, sem recursos para tratar = eliminação." : "Ficar sem pagar: perde " + diff.EmergencyTurns + " turnos" + (diff.EmergencyDebtBase > 0 ? " e ganha +" + diff.EmergencyDebtBase + " Dívidas." : ", sem custo."))),
                ("VITÓRIA",
                    "Vence quem concluir os " + r.PawnCount + " peões do Ludo, um de cada vez (" + (route - 1) + " casas por peão).")
            };
            var left = V4Ui.Scroll(win, "RulesText", UiAnchor.TL, 24, 84, 880, 840);
            var y = 0f;
            foreach (var b in blocks)
            {
                y += V4Ui.Flow(left, b.Item1, 24, V4Ui.Gold, 0, y, 856, FontStyle.Bold) + 2f;
                y += V4Ui.Flow(left, b.Item2, 22, V4Ui.TextMain, 0, y, 856) + 16f;
            }
            V4Ui.SetHeight(left, y);

            var right = V4Ui.Scroll(win, "RulesPlayers", UiAnchor.TL, 932, 84, 552, 840);
            var py = 0f;
            py += V4Ui.Flow(right, "JOGADORES: MULTIPLICADORES (PROFISSÃO × " + DifficultyName(diff.Difficulty).ToUpperInvariant() + ") E HABILIDADE", 22, V4Ui.Gold, 0, py, 530, FontStyle.Bold) + 8f;
            foreach (var p in _session.S.Players.Where(x => !x.Left))
            {
                var prof = _session.Content.Profession(p.ProfessionId);
                var card = V4Ui.Rect(right, "Rules " + p.Id, UiAnchor.TL, 0, py, 536, 100);
                var bg = V4Ui.Card(card, "Bg", V4Ui.Raised, UiAnchor.Stretch, 0, 0, 0, 0);
                var cy = 8f;
                cy += V4Ui.Flow(card, p.Name + " (" + p.Color + ") — " + prof.Name + " · salário " + V4Ui.Money(p.Salary) + "/ano", 22, V4Ui.TextMain, 20, cy, 500, FontStyle.Bold) + 4f;
                for (var a = 0; a < AttrNames.Length; a++)
                {
                    var mult = prof.Multipliers[a] * diff.MultiplierFor((AttributeId)a);
                    var col = a / 3; var row = a % 3;
                    V4Ui.Label(card, AttrNames[a] + " ×" + V4Ui.Dec(mult), 22, a <= 2 ? V4Ui.Good : V4Ui.Bad, TextAnchor.MiddleLeft, UiAnchor.TL, 20 + col * 258, cy + row * 30, 250, 30, FontStyle.Bold);
                }
                cy += 96f;
                cy += V4Ui.Flow(card, prof.Ability + (p.AbilityUsedThisYear ? " (usada neste ano)" : " (disponível neste ano)"), 22, V4Ui.Gold, 20, cy, 500, FontStyle.Bold);
                cy += V4Ui.Flow(card, prof.AbilityText, 22, V4Ui.TextMain, 20, cy, 500) + 8f;
                card.sizeDelta = new Vector2(536f, cy);
                V4Ui.Box(card, "Stripe", V4Assets.PawnColor(p.Color), UiAnchor.TL, 0, 10, 8, cy - 20);
                bg.raycastTarget = false;
                py += cy + 10f;
            }
            V4Ui.SetHeight(right, py);
        }

        /// <summary>
        /// Short definitions of the game's terms. Source: Docs/V4 (Money_Rank_V4.md) and the shipped content; values come
        /// from the content/rules so they follow the balancing data.
        /// </summary>
        private void BuildGlossary(RectTransform win)
        {
            var e = _session.Engine;
            var r = e.Rules;
            var content = _session.Content;
            var iss = content.Options.FirstOrDefault(o => o.HouseId == "H25" && o.Action == "pagar_imposto");
            var terms = new System.Collections.Generic.List<(string, string)>
            {
                ("CRIA Coin", "A moeda fictícia do jogo."),
                ("Casas (H01, H04, H10…)", "Código de cada casa do tabuleiro de fora. O número é o mesmo impresso na casa: H04 é a casa 04."),
                ("Multiplicador (×)", "Número que multiplica os pontos ganhos numa barra, conforme a profissão e a dificuldade. Reduções (valores negativos) não são multiplicadas."),
                ("Carteira", "O dinheiro que o jogador tem em mãos. O banco recebe os pagamentos e paga salários."),
                ("Reserva (de emergência)", "Dinheiro guardado no banco, até o valor do salário atual. Rende " + V4Ui.Dec(r.ReserveAnnualRate * 100m) + "% a cada fechamento do ano e pode ser resgatado no próprio turno."),
                ("Conhecimento", "Atributo positivo: barra cheia (" + r.AttributeThreshold + " pontos) avança o peão no Ludo."),
                ("Investimento", "Atributo positivo, ligado a imóvel, carro e reserva: barra cheia avança o peão no Ludo."),
                ("Cidadania", "Atributo positivo. Pagar um imposto voluntariamente dá +" + r.VoluntaryTaxCitizenshipBase + " de Cidadania (base)."),
                ("Toxina e Cortisol", "Atributos negativos de saúde: barra cheia faz o peão recuar. " + r.HealthCyclesToHospital + " barras completas de um mesmo deles, desde a última alta, levam ao hospital."),
                ("Dívidas", "Atributo negativo: é apenas um marcador (não há empréstimo, juros nem parcelas). Barra cheia faz o peão recuar; nunca interna."),
                ("Ciclo", "Cada barra completa. No cartão, \"Hospital: Toxina 1/" + r.HealthCyclesToHospital + "\" conta as barras completas desde a última alta."),
                ("Peão e capivara", "A capivara representa o jogador no tabuleiro de fora. Os " + r.PawnCount + " peões da mesma cor avançam no Ludo central, um de cada vez."),
                ("Checkpoint", "Ponto de proteção ganho ao comprar imóvel: um peão capturado volta ao checkpoint já alcançado, e não à base."),
                ("Parcerias", "Paga-se um custo agora e o retorno total é recebido no próximo fechamento do ano."),
                ("ISS", "Casa de imposto do jogo" + (iss != null ? ", com tributo-base de " + V4Ui.Money(iss.ParamInt("base_umr")) : string.Empty) + ", cobrado de quem cair nela. É uma simplificação pedagógica, não a alíquota real."),
                ("Pendência fiscal", "Registro de imposto não pago. Ao cair numa casa de imposto com pendência, há fiscalização com moeda."),
                ("Bateria (B1 e B2)", "Conjunto de valores do pré-teste, escolhido antes da partida junto com a dificuldade. B1 é a linha de base; B2 é a segunda configuração.")
            };
            foreach (var profession in content.Professions)
                terms.Add((profession.Ability, "Habilidade da profissão " + profession.Name + ". " + profession.AbilityText));
            var list = V4Ui.Scroll(win, "Glossary", UiAnchor.TL, 24, 84, 1460, 840);
            // Two columns, filled in order.
            var half = (terms.Count + 1) / 2;
            var height = 0f;
            var y = 0f;
            for (var i = 0; i < terms.Count; i++)
            {
                if (i == half) y = 0f;
                var x = i < half ? 0f : 726f;
                y += V4Ui.Flow(list, terms[i].Item1, 24, V4Ui.Gold, x, y, 690, FontStyle.Bold);
                y += V4Ui.Flow(list, terms[i].Item2, 22, V4Ui.TextMain, x, y, 690) + 12f;
                height = Mathf.Max(height, y);
            }
            V4Ui.SetHeight(list, height);
        }

        // ------------------------------------------------------------------ players joining / leaving

        private void BuildPlayersPanel(RectTransform win)
        {
            var e = _session.Engine;
            var s = _session.S;
            V4Ui.Label(win, "NA PARTIDA", 22, V4Ui.Gold, TextAnchor.MiddleLeft, UiAnchor.TL, 24, 84, 600, 30, FontStyle.Bold);
            var list = V4Ui.Scroll(win, "PlayerList", UiAnchor.TL, 24, 122, 630, 730);
            var y = 0f;
            foreach (var p in s.Players)
            {
                var prof = _session.Content.Profession(p.ProfessionId);
                var row = V4Ui.Rect(list, "Row " + p.Id, UiAnchor.TL, 0, y, 614, 84);
                V4Ui.Card(row, "Bg", V4Ui.Raised, UiAnchor.Stretch, 0, 0, 0, 0);
                V4Ui.Box(row, "Stripe", V4Assets.PawnColor(p.Color), UiAnchor.TL, 0, 10, 8, 64);
                var state = p.Left ? "saiu da partida" : (p.Eliminated ? "eliminado(a)" : "carteira " + V4Ui.Money(p.Wallet));
                V4Ui.Fit(V4Ui.Label(row, p.Name + " — " + prof.Name, 24, p.Eliminated ? V4Ui.TextMuted : V4Ui.TextMain, TextAnchor.MiddleLeft, UiAnchor.TL, 20, 6, 386, 36, FontStyle.Bold));
                V4Ui.Fit(V4Ui.Label(row, p.Color + " · " + state, 22, V4Ui.TextMuted, TextAnchor.MiddleLeft, UiAnchor.TL, 20, 44, 386, 32));
                if (!p.Eliminated)
                {
                    var id = p.Id;
                    var block = e.LeaveBlockReason(id);
                    var confirming = _confirmRemoveId == id;
                    var btn = V4Ui.Btn(row, confirming ? "Confirmar saída" : "Retirar", 22, confirming ? V4Ui.Bad : V4Ui.PanelLight, confirming ? V4Ui.Ink : V4Ui.TextMain, UiAnchor.TR, 10, 16, 190, 52, () =>
                    {
                        if (_confirmRemoveId != id) { _confirmRemoveId = id; Refresh(); return; }
                        _confirmRemoveId = null;
                        Run(() => _session.Exec(x => x.RemovePlayer(V4Session.NewCommandId(), id, "decisão do mestre")));
                    });
                    btn.name = "Remove " + id;
                    btn.interactable = block == null;
                    if (block != null && confirming) _confirmRemoveId = null;
                }
                y += 92f;
            }
            y += 4f + V4Ui.Flow(list, "Quem sai devolve a carteira ao banco; reserva, parcerias, imóveis, carro e checkpoints são encerrados e os peões saem do tabuleiro. Fica registrado no histórico. A partida precisa de pelo menos " + e.Rules.PlayersMin + " jogadores ativos.",
                22, V4Ui.TextMuted, 0, y + 4, 600);
            V4Ui.SetHeight(list, y);

            // join form
            var fx = 690f;
            V4Ui.Label(win, "ADICIONAR JOGADOR", 22, V4Ui.Gold, TextAnchor.MiddleLeft, UiAnchor.TL, fx, 84, 620, 30, FontStyle.Bold);
            var joinBlock = e.JoinBlockReason();
            V4Ui.Fit(V4Ui.Label(win, joinBlock ?? "Entra agora, no início do ano " + s.YearIndex + ": começa com " + V4Ui.Money(e.Rules.StartingWallet) + " (pagos pelo banco), na casa H01, peões na base, salário inicial, e joga por último na ordem.",
                22, joinBlock == null ? V4Ui.Good : V4Ui.Bad, TextAnchor.UpperLeft, UiAnchor.TL, fx, 122, 626, 120));
            V4Ui.Label(win, "Nome", 22, V4Ui.TextMain, TextAnchor.MiddleLeft, UiAnchor.TL, fx, 256, 120, 50);
            V4Ui.Input(win, _joinName, 24, UiAnchor.TL, fx + 90, 256, 440, 50, v => _joinName = string.IsNullOrWhiteSpace(v) ? "Novo jogador" : v.Trim());

            var profs = e.FreeProfessions();
            if (_joinProfession == null || !profs.Contains(_joinProfession)) _joinProfession = profs.FirstOrDefault();
            V4Ui.Label(win, "Profissão (livres)", 22, V4Ui.TextMain, TextAnchor.MiddleLeft, UiAnchor.TL, fx, 324, 400, 34);
            var k = 0;
            foreach (var pid in profs)
            {
                var capture = pid;
                var sel = _joinProfession == pid;
                V4Ui.Btn(win, _session.Content.Profession(pid).Name, 20, sel ? V4Ui.Gold : V4Ui.PanelLight, sel ? V4Ui.Ink : V4Ui.TextMain, UiAnchor.TL, fx + (k % 3) * 209, 366 + (k / 3) * 60, 201, 50, () => { _joinProfession = capture; Refresh(); }).name = "Join " + capture;
                k++;
            }
            var colors = e.FreeColors();
            if (_joinColor == null || !colors.Contains(_joinColor)) _joinColor = colors.FirstOrDefault();
            V4Ui.Label(win, "Cor dos peões (livres)", 22, V4Ui.TextMain, TextAnchor.MiddleLeft, UiAnchor.TL, fx, 492, 400, 34);
            var c = 0;
            foreach (var col in colors)
            {
                var capture = col;
                var surface = V4Assets.PawnColor(col);
                var ink = V4Ui.OnColor(ref surface);
                V4Ui.Btn(win, (_joinColor == col ? "✓ " : string.Empty) + col, 22, surface, ink, UiAnchor.TL, fx + c * 156, 534, 146, 52, () => { _joinColor = capture; Refresh(); }).name = "JoinColor " + capture;
                c++;
            }
            var add = V4Ui.Btn(win, "ADICIONAR À PARTIDA", 24, V4Ui.Gold, V4Ui.Ink, UiAnchor.TL, fx, 614, 420, 72, () =>
            {
                var setup = new V4PlayerSetup { Name = _joinName, ProfessionId = _joinProfession, Color = _joinColor };
                Run(() => _session.Exec(x => x.AddPlayer(V4Session.NewCommandId(), setup)));
            });
            add.interactable = joinBlock == null && _joinProfession != null && _joinColor != null;
        }

        // ------------------------------------------------------------------ annual close summary

        private void BuildYearSummaryPanel(RectTransform win)
        {
            var s = _session.S;
            var pct = _session.Engine.Difficulty.IncomeTaxPct;
            V4Ui.Fit(V4Ui.Label(win, "Salário recebido, imposto de renda (" + pct + "% do salário), parcerias e reserva. O destaque à direita é o que mudou no fechamento, não o saldo.", 22, V4Ui.TextMuted, TextAnchor.MiddleLeft, UiAnchor.TL, 24, 80, 1290, 34));
            var list = V4Ui.Scroll(win, "YearList", UiAnchor.TL, 24, 122, 1306, 654);
            var y = 0f;
            foreach (var line in s.YearSummaries.Where(l => l.Year == _summaryYear))
            {
                var p = s.Players.FirstOrDefault(x => x.Id == line.PlayerId);
                if (p == null) continue;
                var row = V4Ui.Rect(list, "Year " + p.Id, UiAnchor.TL, 0, y, 1290, 156);
                V4Ui.Card(row, "Bg", V4Ui.Raised, UiAnchor.Stretch, 0, 0, 0, 0);
                V4Ui.Box(row, "Stripe", V4Assets.PawnColor(p.Color), UiAnchor.TL, 0, 10, 8, 136);
                V4Ui.Fit(V4Ui.Label(row, p.Name + " (" + p.Color + ") — " + _session.Content.Profession(p.ProfessionId).Name, 26, V4Ui.TextMain, TextAnchor.MiddleLeft, UiAnchor.TL, 22, 6, 720, 36, FontStyle.Bold));
                var net = line.Salary - line.IncomeTaxPaid + line.PartnershipReturns;
                V4Ui.Label(row, (net >= 0 ? "Entrou na carteira: +" : "Saiu da carteira: −") + V4Ui.Money(Mathf.Abs(net)), 26, net >= 0 ? V4Ui.Good : V4Ui.Bad, TextAnchor.MiddleRight, UiAnchor.TR, 20, 6, 500, 36, FontStyle.Bold);
                V4Ui.Label(row, "Salário recebido: +" + V4Ui.Money(line.Salary), 22, V4Ui.Good, TextAnchor.MiddleLeft, UiAnchor.TL, 22, 46, 620, 32);
                V4Ui.Fit(V4Ui.Label(row, "Imposto de renda: " + IncomeTaxText(line), 22, line.IncomeTaxPaid > 0 ? V4Ui.Bad : V4Ui.TextMain, TextAnchor.MiddleLeft, UiAnchor.TL, 22, 80, 1250, 32));
                V4Ui.Fit(V4Ui.Label(row, "Parcerias: " + (line.PartnershipReturns > 0 ? "+" + V4Ui.Money(line.PartnershipReturns) : "nenhum retorno") + "     ·     Reserva: " + (line.ReserveInterest > 0 ? "+" + V4Ui.Money(line.ReserveInterest) + " de rendimento (fica na reserva)" : "sem rendimento"),
                    22, V4Ui.TextMain, TextAnchor.MiddleLeft, UiAnchor.TL, 22, 114, 1250, 32));
                y += 164f;
            }
            V4Ui.SetHeight(list, y);
            FocusTarget(V4Ui.Btn(win, "Continuar a partida", 26, V4Ui.Gold, V4Ui.Ink, UiAnchor.BC, 0, 20, 420, 68, () => { _panel = SidePanel.None; Refresh(); }));
        }

        private static string IncomeTaxText(YearSummaryLine line)
        {
            switch (line.IncomeTaxOutcome)
            {
                case "pago": return "pagou " + V4Ui.Money(line.IncomeTaxPaid) + " ao cofre";
                case "sonegado": return "sonegou " + V4Ui.Money(line.IncomeTaxDue) + " (moeda FELIZ: pendência registrada)";
                case "multa": return "tentou sonegar e pagou multa de " + V4Ui.Money(line.IncomeTaxPaid) + " (moeda TRISTE)";
                case "autuado": return "autuado(a): tentou sonegar sem recursos para a multa";
                case "sem_recursos": return "sem recursos para " + V4Ui.Money(line.IncomeTaxDue) + " (pendência registrada)";
                default: return "devido " + V4Ui.Money(line.IncomeTaxDue);
            }
        }
    }
}
