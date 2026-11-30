using System;
using System.Collections.Generic;
using System.Linq;
using MoneyRank.Domain.V4;
using UnityEngine;
using UnityEngine.UI;

namespace MoneyRank.V4.Presentation
{
    public sealed partial class V4Hud
    {
        private sealed class CardData
        {
            public string Id, Title, Text, Reason;
            public bool Blocked;
            public List<(string text, Color color)> Lines = new List<(string, Color)>();
        }

        private static string CategoryLabel(string cat)
        {
            switch (cat)
            {
                case "essencial": return "Despesa essencial (obrigatória)";
                case "nao_essencial": return "Despesa não essencial";
                case "oportunidade": return "Oportunidade";
                case "divida": return "Dívidas";
                case "lazer": return "Lazer e bem-estar";
                case "investimento": return "Investimento e patrimônio";
                case "imposto": return "Tributo";
                case "progressao": return "Progressão de vida";
                default: return "Casa especial";
            }
        }

        // ------------------------------------------------------------------ modal

        private void BuildModal()
        {
            V4Ui.Clear(_modalRoot);
            _modalOpen = false;
            var s = _session.S;
            var d = s.Pending;
            if (d == null || _modalDismissed || _busy || s.Phase == V4Phase.GameEnd) return;
            if (!_session.Controls(d.PlayerId)) return;   // online: the others follow from the control bar
            _modalOpen = true;
            var player = s.Players.First(p => p.Id == d.PlayerId);
            var isIr = d.HouseId == "SYS_IR";
            // The athlete's ability decision is not tied to any house (HouseId is empty).
            var house = isIr || string.IsNullOrEmpty(d.HouseId) ? null : _session.Content.House(d.HouseId);

            V4Ui.Box(_modalRoot, "Dim", V4Ui.Dim, UiAnchor.Stretch, 0, 0, 0, 0).raycastTarget = true;
            var win = V4Ui.Rect(_modalRoot, "Window", UiAnchor.C, 0, -10, 1560, 900);
            V4Ui.Card(win, "Bg", V4Ui.Panel, UiAnchor.Stretch, 0, 0, 0, 0, 22);
            var band = house == null ? V4Ui.Teal : V4Assets.HouseColor(house.Id);
            var onBand = V4Ui.OnColor(ref band);
            V4Ui.Card(win, "Band", band, UiAnchor.TL, 0, 0, 1560, 104, 22);
            V4Ui.Box(win, "BandBase", band, UiAnchor.TL, 0, 70, 1560, 34);
            if (house != null)
            {
                var sprite = V4Assets.IconSprite(house.Id);
                if (sprite != null) { var img = V4Ui.Box(win, "Icon", Color.white, UiAnchor.TL, 16, 12, 80, 80); img.sprite = sprite; img.preserveAspect = true; }
            }
            var title = isIr ? "Imposto de renda anual" : (house == null ? "Habilidade profissional" : house.Id + " — " + house.Title);
            V4Ui.Fit(V4Ui.Label(win, title, 40, onBand, TextAnchor.MiddleLeft, UiAnchor.TL, 112, 8, 1130, 52, FontStyle.Bold), 28);
            var subtitle = isIr ? "Ano " + s.YearIndex + " · alíquota " + _session.Engine.Difficulty.IncomeTaxPct + "% do salário" : (house == null ? "Uso opcional, uma vez por ano" : CategoryLabel(house.Category));
            V4Ui.Fit(V4Ui.Label(win, subtitle + "  ·  decide: " + player.Name + " (" + _session.Content.Profession(player.ProfessionId).Name + ")",
                22, onBand, TextAnchor.MiddleLeft, UiAnchor.TL, 112, 58, 1130, 36, FontStyle.Bold));
            var back = V4Ui.Btn(win, _session.IsOnline ? "Minimizar" : "Voltar ao tabuleiro", 22, V4Ui.Raised, V4Ui.TextMain, UiAnchor.TR, 16, 26, 260, 52, () => { _modalDismissed = true; Refresh(); });
            FocusTarget(back);

            switch (d.Kind)
            {
                case DecisionKind.Choice: BuildChoiceBody(win, d, player); break;
                case DecisionKind.TaxCoin:
                case DecisionKind.FiscalCoin: BuildCoinBody(win, d, player); break;
                case DecisionKind.HospitalModality: BuildHospitalBody(win, d, player); break;
                case DecisionKind.AbilityChoice: BuildAbilityBody(win, d, player); break;
            }
        }

        private void BuildChoiceBody(RectTransform win, PendingDecision d, PlayerState player)
        {
            var cards = new List<CardData>();
            foreach (var id in d.OptionIds) cards.Add(MakeCard(d, player, id, false, null));
            for (var i = 0; i < d.BlockedOptionIds.Count; i++) cards.Add(MakeCard(d, player, d.BlockedOptionIds[i], true, d.BlockedReasons[i]));

            var n = cards.Count;
            var w = Mathf.Min(460f, (1512f - (n - 1) * 16f) / n);
            var total = n * w + (n - 1) * 16f;
            var x0 = (1560f - total) / 2f;
            var tax = !string.IsNullOrEmpty(d.Tag) && d.Tag.StartsWith("tax:", StringComparison.Ordinal);
            var notice = (string)null; var noticeColor = V4Ui.Gold;
            if (tax && d.Tag == "tax:IR")
                notice = "Salário recebido agora: " + V4Ui.Money(player.Salary) + "   →   IR de " + _session.Engine.Difficulty.IncomeTaxPct + "% = " + V4Ui.Money(d.Amount) + "   ·   carteira atual " + V4Ui.Money(player.Wallet);
            else if (tax) notice = "Tributo devido: " + V4Ui.Money(d.Amount);
            else if (d.Mandatory) notice = "Despesa essencial: escolha uma das opções acessíveis.";
            if (d.Delegated) notice = "Investimento livre: apenas UMA operação por visita (ou recusar).";
            if (_swapMode) { notice = "Visão de Negócios: escolha a opção substituta (seleção atual: " + OptionTitle(cards, _swapFrom) + ")."; noticeColor = V4Ui.Good; }
            if (notice != null) V4Ui.Fit(V4Ui.Label(win, notice, 24, noticeColor, TextAnchor.MiddleLeft, UiAnchor.TL, 24, 112, 1512, 44, FontStyle.Bold), 22);

            const float cardTop = 164f, cardHeight = 512f;
            for (var i = 0; i < n; i++)
            {
                var c = cards[i];
                var id = c.Id;
                var selected = _selectedOption == id && !_swapMode;
                var card = V4Ui.Rect(win, "Card " + id, UiAnchor.TL, x0 + i * (w + 16f), cardTop, w, cardHeight);
                if (selected) V4Ui.Card(card, "Sel", V4Ui.Gold, UiAnchor.TL, -5, -5, w + 10, cardHeight + 10, 18);
                V4Ui.Card(card, "Bg", c.Blocked ? V4Ui.Raised : V4Ui.Paper, UiAnchor.Stretch, 0, 0, 0, 0);
                V4Ui.Card(card, "Top", c.Blocked ? V4Ui.PanelLight : V4Ui.Teal, UiAnchor.TL, 0, 0, w, 44);
                V4Ui.Fit(V4Ui.Label(card, "Opção " + (i + 1) + (c.Blocked ? " · indisponível" : string.Empty), 20, Color.white, TextAnchor.MiddleLeft, UiAnchor.TL, 12, 0, w - 58, 44, FontStyle.Bold));
                var iconSprite = d.HouseId != null && d.HouseId != "SYS_IR" ? V4Assets.IconSprite(d.HouseId) : null;
                if (iconSprite != null) { var icon = V4Ui.Box(card, "Icon", c.Blocked ? new Color(1f, 1f, 1f, 0.45f) : Color.white, UiAnchor.TR, 6, 6, 32, 32); icon.sprite = iconSprite; icon.preserveAspect = true; }
                var ink = c.Blocked ? V4Ui.TextMuted : V4Ui.Ink;

                var bottom = c.Blocked ? 134f : 76f;          // room for the reason or the button
                var body = V4Ui.Scroll(card, "Body " + id, UiAnchor.TL, 12, 52, w - 24, cardHeight - 52 - bottom);
                var ly = 0f;
                var bw = w - 36;
                ly += V4Ui.Flow(body, c.Title, 32, ink, 2, ly, bw, FontStyle.Bold) + 6f;
                if (c.Text != c.Title) ly += V4Ui.Flow(body, c.Text, 26, ink, 2, ly, bw) + 12f;
                foreach (var line in c.Lines)
                    ly += V4Ui.Flow(body, line.text, 30, c.Blocked ? V4Ui.TextMuted : line.color, 2, ly, bw, FontStyle.Bold) + 2f;
                V4Ui.SetHeight(body, ly);

                if (c.Blocked)
                {
                    var plate = V4Ui.Card(card, "Reason", V4Ui.Panel, UiAnchor.BL, 8, 8, w - 16, 118, 10);
                    V4Ui.Fit(V4Ui.Label(plate.transform, c.Reason, 22, V4Ui.Bad, TextAnchor.MiddleLeft, UiAnchor.Stretch, 10, 4, 10, 4));
                }
                else
                {
                    var capture = id;
                    var btn = V4Ui.Btn(card, selected ? "Selecionada" : (_swapMode ? "Trocar por esta" : "Selecionar"), 22, selected ? V4Ui.Gold : V4Ui.Teal, selected ? V4Ui.Ink : Color.white,
                        UiAnchor.BL, 14, 12, w - 28, 52, () => OnCardClicked(capture));
                    btn.name = "Pick " + capture;
                    btn.interactable = !(_swapMode && capture == _swapFrom);
                    if (i == 0 && _selectedOption == null) FocusTarget(btn);
                }
            }

            // preview + actions
            var pv = V4Ui.Rect(win, "Preview", UiAnchor.TL, 24, 690, 1100, 198);
            V4Ui.Card(pv, "Bg", V4Ui.Raised, UiAnchor.Stretch, 0, 0, 0, 0);
            V4Ui.Label(pv, "PRÉVIA (nada é aplicado até confirmar)", 18, V4Ui.Gold, TextAnchor.MiddleLeft, UiAnchor.TL, 14, 6, 700, 28, FontStyle.Bold);
            var lines = _selectedOption == null ? new List<string> { "Selecione uma opção para ver o efeito calculado (carteira, banco, cofre, barras, ciclos e peão)." } : PreviewLines(d, _selectedOption);
            // First line (money) uses the full width; the others go in two columns, all of them shown.
            V4Ui.Fit(V4Ui.Label(pv, lines[0], 22, V4Ui.TextMain, TextAnchor.MiddleLeft, UiAnchor.TL, 14, 36, 1072, 32));
            var rows = Mathf.Max(1, (lines.Count) / 2);
            var step = Mathf.Min(30f, 124f / rows);
            for (var l = 1; l < lines.Count; l++)
            {
                var col = (l - 1) / rows; var row = (l - 1) % rows;
                V4Ui.Fit(V4Ui.Label(pv, lines[l], 22, V4Ui.TextMain, TextAnchor.MiddleLeft, UiAnchor.TL, 14 + col * 540, 68 + row * step, 530, step));
            }

            var confirm = V4Ui.Btn(win, "CONFIRMAR", 34, V4Ui.Gold, V4Ui.Ink, UiAnchor.TR, 24, 694, 380, 90, ConfirmChoice);
            confirm.interactable = _selectedOption != null && !_swapMode;
            if (confirm.interactable) FocusTarget(confirm);
            else V4Ui.Label(win, _swapMode ? "Escolha a opção substituta." : "Selecione uma opção antes.", 20, V4Ui.TextMuted, TextAnchor.MiddleCenter, UiAnchor.TR, 24, 854, 380, 30);
            var empreend = player.ProfessionId == V4Engine.AbilityEmpreendedora && !player.AbilityUsedThisYear && !tax && _selectedOption != null;
            if (empreend)
            {
                V4Ui.Btn(win, _swapMode ? "Cancelar troca" : "Visão de Negócios: trocar opção", 20, V4Ui.Teal, V4Ui.TextMain, UiAnchor.TR, 24, 796, 380, 52, () =>
                {
                    _swapMode = !_swapMode; _swapFrom = _selectedOption; Refresh();
                }).name = "SwapToggle";
            }
        }

        private static string OptionTitle(List<CardData> cards, string id) => cards.FirstOrDefault(c => c.Id == id)?.Title ?? id;

        private void OnCardClicked(string id)
        {
            var d = _session.S.Pending;
            if (_swapMode)
            {
                var from = _swapFrom;
                _swapMode = false;
                Run(() => _session.Swap(d, from, id));
                return;
            }
            _selectedOption = id;
            Refresh();
        }

        private void ConfirmChoice()
        {
            var d = _session.S.Pending;
            if (d == null || _selectedOption == null) return;
            var opt = _selectedOption;
            Run(() => _session.Choose(d, opt));
        }

        private CardData MakeCard(PendingDecision d, PlayerState player, string id, bool blocked, string reason)
        {
            var card = new CardData { Id = id, Blocked = blocked, Reason = reason };
            if (id.StartsWith("IR:", StringComparison.Ordinal))
            {
                card.Title = id == "IR:pay" ? "Pagar o imposto" : (id == "IR:evade" ? "Tentar sonegar" : "Sem recursos para pagar");
                card.Text = id == "IR:pay" ? "Transfere o tributo ao cofre público (+1 Cidadania base)." :
                    (id == "IR:evade" ? "Lance a moeda: FELIZ registra pendência fiscal; TRISTE cobra o dobro e +1 Cortisol." : "Registra pendência e +3 Dívidas base.");
                card.Lines.Add(("Tributo: " + V4Ui.Money(d.Amount), V4Ui.Teal));
                return card;
            }
            var o = _session.Content.Options.First(x => x.Id == id);
            card.Title = o.Title;
            card.Text = o.Text;
            var cost = _session.Engine.CostOf(player, o);
            var reward = _session.Engine.RewardOf(player, o);
            var tax = !string.IsNullOrEmpty(d.Tag) && d.Tag.StartsWith("tax:", StringComparison.Ordinal);
            if (tax && (o.Action == "pagar_imposto" || o.Action == "sonegar_imposto" || o.Action == "imposto_sem_recursos"))
                card.Lines.Add(("Tributo: " + V4Ui.Money(d.Amount), V4Ui.Teal));
            if (cost > 0) card.Lines.Add(("Custo: " + V4Ui.Money(cost), V4Ui.PaperBad));
            if (reward > 0) card.Lines.Add(("Recebe: " + V4Ui.Money(reward), V4Ui.PaperGood));
            if (o.Action == "parceria") card.Lines.Add(("Retorno no fechamento: " + V4Ui.Money(o.ParamInt("retorno_total_umr")), V4Ui.PaperGood));
            if (o.Action == "progressao") { var pc = _session.Content.ProgressionOf(player.ProfessionId); if (player.Level < pc.Count) { var c = pc[player.Level]; card.Lines.Add(("Salário → " + V4Ui.Money(c.SalaryAfter), V4Ui.PaperGood)); card.Title = c.Title; card.Text = c.Text; card.Lines.Add((string.Format("+{0} Conhecimento  +{1} Investimento  +{2} Cidadania (base)", c.Conhecimento, c.Investimento, c.Cidadania), V4Ui.PaperGood)); } }
            for (var i = 0; i < AttrNames.Length; i++)
            {
                var v = o.Deltas[i];
                if (v == 0) continue;
                var positiveAttr = i <= 2;
                var good = positiveAttr ? v > 0 : v < 0;
                card.Lines.Add(((v > 0 ? "+" : string.Empty) + v + " " + AttrNames[i] + " (base)", good ? V4Ui.PaperGood : V4Ui.PaperBad));
            }
            if (card.Lines.Count == 0) card.Lines.Add(("Sem custo nem efeito", V4Ui.Ink));
            return card;
        }

        private List<string> PreviewLines(PendingDecision d, string optionId)
        {
            var lines = new List<string>();
            var p = _session.S.Players.First(x => x.Id == d.PlayerId);
            var pv = _session.Engine.PreviewOption(d.Id, d.PlayerId, optionId);
            if (!pv.Ok) { lines.Add("Indisponível: " + pv.Error); return lines; }
            var money = new List<string>();
            if (pv.WalletDelta != 0) money.Add("Carteira " + Signed(pv.WalletDelta));
            if (pv.ReserveDelta != 0) money.Add("Reserva " + Signed(pv.ReserveDelta));
            if (pv.BankDelta != 0) money.Add("Banco " + Signed(pv.BankDelta));
            if (pv.FundDelta != 0) money.Add("Cofre " + Signed(pv.FundDelta));
            lines.Add(money.Count == 0 ? "Dinheiro: sem movimentação." : "Dinheiro: " + string.Join(" · ", money));
            for (var i = 0; i < AttrNames.Length; i++)
            {
                var before = p.Attributes[i].Progress; var after = pv.AttributeProgressAfter[i];
                if (before == after && pv.CyclesGained[i] == 0) continue;
                lines.Add(AttrNames[i] + ": barra " + V4Ui.Dec(before) + " → " + V4Ui.Dec(after) + (pv.CyclesGained[i] > 0 ? "  (+" + pv.CyclesGained[i] + " ciclo" + (pv.CyclesGained[i] > 1 ? "s" : string.Empty) + (i <= 2 ? ": avança" : ": recua") + ")" : string.Empty));
            }
            var cur = p.ActivePawn >= 0 ? p.Pawns[p.ActivePawn].RouteIndex : -1;
            if (cur != pv.PawnIndexAfter) lines.Add("Peão ativo: casa interna " + (cur < 0 ? "base" : cur.ToString()) + " → " + (pv.PawnIndexAfter < 0 ? "base" : pv.PawnIndexAfter.ToString()));
            if (pv.HospitalWillTrigger) lines.Add("ATENÇÃO: isto causa internação hospitalar.");
            return lines;
        }

        private static string Signed(int v) => (v > 0 ? "+" : "−") + Math.Abs(v).ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("pt-BR")) + " CRIA Coin";

        // ------------------------------------------------------------------ other decision kinds

        private void BuildCoinBody(RectTransform win, PendingDecision d, PlayerState player)
        {
            var isAudit = d.Kind == DecisionKind.FiscalCoin;
            V4Ui.Label(win, isAudit ? "FISCALIZAÇÃO" : "SONEGAÇÃO", 52, V4Ui.Gold, TextAnchor.MiddleCenter, UiAnchor.TL, 0, 130, 1560, 70, FontStyle.Bold);
            var text = isAudit
                ? "Há pendências fiscais anteriores. Lance a moeda de duas faces.\nFELIZ: as pendências são mantidas.\nTRISTE: paga o dobro dos principais ainda não autuados (ou o valor já autuado), +1 Cortisol base, e regulariza os registros pagos."
                : "Tributo de " + V4Ui.Money(d.Amount) + " (" + TaxName(d.Tag) + ").\nFELIZ: não paga agora e registra a pendência fiscal.\nTRISTE: paga o dobro (" + V4Ui.Money(d.Amount * 2) + ") e recebe +1 Cortisol base.";
            V4Ui.Label(win, text, 28, V4Ui.TextMain, TextAnchor.UpperCenter, UiAnchor.TL, 140, 220, 1280, 220);
            V4Ui.Label(win, _session.IsOnline ? "A sala sorteia a moeda e mostra o resultado para todos." : "Lance a moeda animada aqui:", 26, V4Ui.TextMuted, TextAnchor.MiddleCenter, UiAnchor.TL, 0, 450, 1560, 40);
            FocusTarget(V4Ui.Btn(win, "LANÇAR MOEDA", 40, V4Ui.Gold, V4Ui.Ink, UiAnchor.TL, 480, 498, 600, 90, () => FlipVirtualCoin(d)));
            if (_session.IsOnline) return;
            V4Ui.Card(win, "Physical", V4Ui.Raised, UiAnchor.TL, 180, 616, 1200, 260);
            V4Ui.Label(win, "Ou registre o resultado da moeda física", 28, V4Ui.Gold, TextAnchor.MiddleCenter, UiAnchor.TL, 180, 628, 1200, 40, FontStyle.Bold);
            V4Ui.Label(win, "Não é uma escolha: lance a moeda na mesa e toque na face que saiu.", 26, V4Ui.TextMain, TextAnchor.MiddleCenter, UiAnchor.TL, 180, 674, 1200, 40);
            V4Ui.Label(win, "Saiu FELIZ:", 24, V4Ui.TextMuted, TextAnchor.MiddleCenter, UiAnchor.TL, 360, 724, 360, 34);
            V4Ui.Label(win, "Saiu TRISTE:", 24, V4Ui.TextMuted, TextAnchor.MiddleCenter, UiAnchor.TL, 840, 724, 360, 34);
            V4Ui.Btn(win, "FELIZ", 48, V4Ui.Good, V4Ui.Ink, UiAnchor.TL, 360, 764, 360, 96, () => Run(() => _session.Exec(e => e.RegisterCoin(V4Session.NewCommandId(), d.Id, d.PlayerId, true))));
            V4Ui.Btn(win, "TRISTE", 48, V4Ui.Bad, V4Ui.Ink, UiAnchor.TL, 840, 764, 360, 96, () => Run(() => _session.Exec(e => e.RegisterCoin(V4Session.NewCommandId(), d.Id, d.PlayerId, false))));
        }

        private static string TaxName(string tag) => string.IsNullOrEmpty(tag) ? "tributo" : tag.StartsWith("tax:", StringComparison.Ordinal) ? tag.Substring(4) : tag;

        private void BuildHospitalBody(RectTransform win, PendingDecision d, PlayerState player)
        {
            var diff = _session.Engine.Difficulty;
            V4Ui.Label(win, "Internação: escolha a modalidade de tratamento", 34, V4Ui.TextMain, TextAnchor.MiddleCenter, UiAnchor.TL, 0, 130, 1560, 56, FontStyle.Bold);
            var opts = new System.Collections.Generic.List<(string, string, string)>
            {
                ("public", "Tratamento público", "O cofre público paga " + V4Ui.Money(d.Amount) + " ao banco.\nO jogador perde " + diff.PublicHospitalTurns + " turnos."),
                ("private", "Tratamento particular", "Paga " + V4Ui.Money(d.Amount2) + " (carteira; reserva pode ser resgatada).\nO jogador perde " + (player.ProfessionId == V4Engine.AbilityMedica && !player.AbilityUsedThisYear ? "1 turno (Atendimento Especializado: metade do custo, mínimo de 1 turno)" : diff.PrivateHospitalTurns + " turno") + ".")
            };
            // "Não pagar e ficar no hospital" (playtest): the engine offers it unless staying without paying eliminates.
            if (d.OptionIds.Contains("stay"))
                opts.Add(("stay", "Ficar sem pagar", "Não paga nada e fica internado(a) por " + d.Amount3 + " turnos" + (diff.EmergencyDebtBase > 0 ? ".\nGanha +" + diff.EmergencyDebtBase + " pontos de Dívidas." : ".\nSem custo e sem Dívidas.")));
            var n = opts.Count;
            var cw = n == 3 ? 460f : 540f;
            var gap = n == 3 ? 40f : 60f;
            var x0 = (1560f - (n * cw + (n - 1) * gap)) / 2f;
            for (var i = 0; i < n; i++)
            {
                var id = opts[i].Item1;
                var available = d.OptionIds.Contains(id);
                var card = V4Ui.Rect(win, "Hosp " + id, UiAnchor.TL, x0 + i * (cw + gap), 220, cw, 480);
                V4Ui.Card(card, "Bg", available ? V4Ui.Paper : V4Ui.Raised, UiAnchor.Stretch, 0, 0, 0, 0);
                V4Ui.Card(card, "Top", available ? V4Ui.Teal : V4Ui.PanelLight, UiAnchor.TL, 0, 0, cw, 56);
                V4Ui.Label(card, opts[i].Item2, 28, Color.white, TextAnchor.MiddleLeft, UiAnchor.TL, 16, 0, cw - 40, 56, FontStyle.Bold);
                V4Ui.Label(card, opts[i].Item3, 26, available ? V4Ui.Ink : V4Ui.TextMuted, TextAnchor.UpperLeft, UiAnchor.TL, 16, 76, cw - 32, 250);
                if (!available)
                {
                    var plate = V4Ui.Card(card, "Reason", V4Ui.Panel, UiAnchor.TL, 12, 312, cw - 24, 70, 10);
                    V4Ui.Label(plate.transform, "Indisponível agora (sem recursos suficientes).", 22, V4Ui.Bad, TextAnchor.MiddleLeft, UiAnchor.Stretch, 10, 2, 10, 2);
                }
                var btn = V4Ui.Btn(card, "Escolher", 30, V4Ui.Gold, V4Ui.Ink, UiAnchor.BL, 16, 16, cw - 32, 70, () => Run(() => _session.ChooseHospital(d, id)));
                btn.name = "Hospital " + id;
                btn.interactable = available;
                if (available) FocusTarget(btn);
            }
        }

        private void BuildAbilityBody(RectTransform win, PendingDecision d, PlayerState player)
        {
            V4Ui.Label(win, "Fôlego Extra (Atleta)", 40, V4Ui.Gold, TextAnchor.MiddleCenter, UiAnchor.TL, 0, 130, 1560, 60, FontStyle.Bold);
            V4Ui.Label(win, "Uma barra positiva foi concluída. Use a habilidade anual: avance duas casas OU reduza 1 ponto-base de um atributo negativo. Recusar não consome a habilidade.", 24, V4Ui.TextMain, TextAnchor.UpperCenter, UiAnchor.TL, 200, 200, 1160, 120);
            var y = 340f;
            foreach (var id in d.OptionIds)
            {
                var opt = id;
                string label;
                if (id == "advance2") label = "Avançar duas casas neste ciclo";
                else if (id == "decline") label = "Recusar (avanço normal; mantém a habilidade)";
                else label = "Reduzir 1 ponto-base de " + char.ToUpperInvariant(id.Substring("reduce:".Length)[0]) + id.Substring("reduce:".Length + 1);
                V4Ui.Btn(win, label, 28, id == "decline" ? V4Ui.PanelLight : V4Ui.Teal, V4Ui.TextMain, UiAnchor.TL, 420, y, 720, 72, () => Run(() => _session.ChooseAbility(d, opt))).name = "Ability " + opt;
                y += 88f;
            }
        }

        // ------------------------------------------------------------------ side panels

        private void BuildPanel()
        {
            V4Ui.Clear(_panelRoot);
            _panelOpen = false;
            if (_panel == SidePanel.None || _session.S.Pending != null && !_modalDismissed) return;
            _panelOpen = true;
            var s = _session.S;
            var rules = _panel == SidePanel.Rules;
            var wide = rules || _panel == SidePanel.Players || _panel == SidePanel.YearSummary;
            var winW = rules ? 1500f : wide ? 1340f : 1100f;
            var winH = rules ? 940f : 880f;
            // The veil starts under the top bar, which stays clickable.
            V4Ui.Box(_panelRoot, "Dim", V4Ui.Dim, UiAnchor.Stretch, 0, 0, 0, 72).raycastTarget = true;
            var win = V4Ui.Rect(_panelRoot, "Win", UiAnchor.C, 0, rules ? -34 : -26, winW, winH);
            V4Ui.Card(win, "Bg", V4Ui.Panel, UiAnchor.Stretch, 0, 0, 0, 0, 22);
            V4Ui.Card(win, "Band", V4Ui.Teal, UiAnchor.TL, 0, 0, winW, 72, 22);
            V4Ui.Box(win, "BandBase", V4Ui.Teal, UiAnchor.TL, 0, 48, winW, 24);
            V4Ui.Fit(V4Ui.Label(win, PanelTitle(), 36, Color.white, TextAnchor.MiddleLeft, UiAnchor.TL, 24, 0, rules ? winW - 640 : winW - 200, 72, FontStyle.Bold), 24);
            FocusTarget(V4Ui.Btn(win, "Fechar", 22, V4Ui.Raised, V4Ui.TextMain, UiAnchor.TR, 16, 12, 140, 48, () => { _panel = SidePanel.None; Refresh(); }));
            if (wide) { BuildExtraPanel(win, winW); return; }
            var list = V4Ui.Scroll(win, "List " + _panel, UiAnchor.TL, 24, 84, winW - 40, winH - 100);
            var width = winW - 64;
            var y = 0f;
            if (_panel == SidePanel.Fiscal)
            {
                y += V4Ui.Flow(list, _session.Engine.IsFiscalPublic ? "Online: situação fiscal visível a todos os jogadores." : "Local: visível apenas ao mestre — não exiba no painel coletivo.", 24, V4Ui.Gold, 0, y, width, FontStyle.Bold) + 16f;
                foreach (var p in s.Players)
                {
                    var open = p.Fiscal.Where(f => f.Status != FiscalStatus.Regularizado).ToList();
                    V4Ui.Box(list, "Color", V4Assets.PawnColor(p.Color), UiAnchor.TL, 0, y + 4, 8, 24);
                    y += V4Ui.Flow(list, p.Name + " (" + p.Color + ") — " + (open.Count == 0 ? "sem pendências" : open.Count + " pendência(s), total devido " + V4Ui.Money(open.Sum(f => f.Status == FiscalStatus.Autuado ? f.Outstanding : f.Principal * _session.Engine.Rules.TaxEvasionPenaltyMultiplier)) + " se fiscalizado"), 24, open.Count == 0 ? V4Ui.TextMain : V4Ui.Bad, 20, y, width - 20, FontStyle.Bold) + 6f;
                    foreach (var f in p.Fiscal)
                        y += V4Ui.Flow(list, f.Kind + " (ano " + f.SourceYear + ") · principal " + V4Ui.Money(f.Principal) + " · devido " + V4Ui.Money(f.Outstanding) + " · " + f.Status, 22, V4Ui.TextMain, 44, y, width - 44) + 4f;
                    foreach (var r in p.Receivables.Where(x => !x.Paid))
                        y += V4Ui.Flow(list, "Parceria a receber: " + V4Ui.Money(r.TotalReturn) + " no fechamento do ano " + r.DueYear, 22, V4Ui.Good, 44, y, width - 44) + 4f;
                    y += 14f;
                }
            }
            else
            {
                var entries = s.History.Where(x => !string.IsNullOrEmpty(x.Detail)).Reverse().Take(80).ToList();
                if (entries.Count == 0) y += V4Ui.Flow(list, "Nenhum evento registrado ainda. As ações da partida aparecem aqui.", 24, V4Ui.TextMuted, 0, y, width);
                foreach (var h in entries)
                    y += V4Ui.Flow(list, "R" + h.Round + "/A" + h.Year + "  " + h.Detail + (h.Undone ? "  (desfeito)" : string.Empty), 22, h.Undone ? V4Ui.TextMuted : V4Ui.TextMain, 0, y, width) + 8f;
            }
            V4Ui.SetHeight(list, y);
        }

        // ------------------------------------------------------------------ end screen

        private void BuildEnd()
        {
            V4Ui.Clear(_endRoot);
            var s = _session.S;
            _endOpen = s.Phase == V4Phase.GameEnd;
            if (!_endOpen) return;
            V4Ui.Box(_endRoot, "Dim", V4Ui.Dim, UiAnchor.Stretch, 0, 0, 0, 0).raycastTarget = true;
            var win = V4Ui.Rect(_endRoot, "Win", UiAnchor.C, 0, 0, 1100, 900);
            V4Ui.Card(win, "Bg", V4Ui.Panel, UiAnchor.Stretch, 0, 0, 0, 0, 22);
            V4Ui.Card(win, "Band", V4Ui.Gold, UiAnchor.TL, 0, 0, 1100, 110, 22);
            var winner = s.WinnerId == null ? null : s.Players.First(p => p.Id == s.WinnerId);
            V4Ui.Fit(V4Ui.Label(win, winner == null ? "Partida encerrada sem vencedor" : "Vitória de " + winner.Name + "!", 56, V4Ui.Ink, TextAnchor.MiddleCenter, UiAnchor.TL, 20, 0, 1060, 110, FontStyle.Bold), 32);
            V4Ui.Label(win, s.EndReason == "survival" ? "Vencedor(a) por sobrevivência (único participante não eliminado)." : (s.EndReason == "victory" ? "Concluiu os quatro peões do Ludo." : "Todos foram eliminados."), 26, V4Ui.TextMain, TextAnchor.MiddleCenter, UiAnchor.TL, 0, 118, 1100, 40);
            var list = V4Ui.Scroll(win, "Ranking", UiAnchor.TL, 32, 170, 1036, 560);
            var y = 0f;
            foreach (var p in s.Players.OrderByDescending(x => x.Pawns.Count(k => k.Completed)).ThenByDescending(x => x.Wallet + x.ReserveBalance))
            {
                var row = V4Ui.Rect(list, "End " + p.Id, UiAnchor.TL, 2, y + 2, 1016, 88);
                if (p == winner) V4Ui.Card(row, "Winner", V4Ui.Gold, UiAnchor.Stretch, -2, -2, -2, -2, 18);
                V4Ui.Card(row, "Bg", V4Ui.Raised, UiAnchor.Stretch, 0, 0, 0, 0);
                V4Ui.Box(row, "Stripe", V4Assets.PawnColor(p.Color), UiAnchor.TL, 0, 12, 8, 64);
                V4Ui.Fit(V4Ui.Label(row, (p == winner ? "★ " : string.Empty) + p.Name + " (" + _session.Content.Profession(p.ProfessionId).Name + ") — peões " + p.Pawns.Count(k => k.Completed) + "/" + p.Pawns.Length + (p.Left ? " · SAIU DA PARTIDA" : p.Eliminated ? " · ELIMINADO" : string.Empty), 24, p == winner ? V4Ui.Gold : V4Ui.TextMain, TextAnchor.MiddleLeft, UiAnchor.TL, 24, 8, 980, 36, FontStyle.Bold));
                V4Ui.Fit(V4Ui.Label(row, "Carteira " + V4Ui.Money(p.Wallet) + " · reserva " + V4Ui.Money(p.ReserveBalance) + " · imóveis " + p.Properties, 22, V4Ui.TextMain, TextAnchor.MiddleLeft, UiAnchor.TL, 24, 46, 980, 34));
                y += 98f;
            }
            V4Ui.SetHeight(list, y);
            V4Ui.Label(win, "Rodadas completas: " + s.CompletedRounds + " · Ano " + s.YearIndex + " · Sessão " + s.SessionId, 18, V4Ui.TextMuted, TextAnchor.MiddleLeft, UiAnchor.TL, 40, 744, 1020, 30);
            V4Ui.Btn(win, "Exportar dados", 28, V4Ui.Teal, V4Ui.TextMain, UiAnchor.BL, 40, 32, 400, 76, DoExport);
            FocusTarget(V4Ui.Btn(win, _session.IsOnline ? "Voltar ao menu" : "Nova partida", 28, V4Ui.Gold, V4Ui.Ink, UiAnchor.BR, 40, 32, 400, 76, () => BackToSetup?.Invoke()));
        }
    }
}
