using System.Linq;
using MoneyRank.Domain.V4;
using UnityEngine;
using UnityEngine.UI;

namespace MoneyRank.V4.Presentation
{
    /// <summary>
    /// Player cards: money first, then the six bars (advance / retreat), then pawns and assets. The player in turn gets a
    /// taller card with the ability in full. State is never shown by colour alone.
    /// </summary>
    public sealed partial class V4Hud
    {
        private static readonly string[] AttrNames = { "Conhecimento", "Investimento", "Cidadania", "Toxina", "Cortisol", "Dívidas" };
        private const float CardWidth = 392f, CardFull = 374f, CardCompact = 194f, CardCompactMax = 316f, CardGone = 56f, CardGap = 6f, CardRoomy = 290f;

        private void BuildCards()
        {
            V4Ui.Clear(_cardsRoot);
            var s = _session.S;
            var cur = Current;
            var count = s.Players.Count;
            var available = ColumnHeight;
            var allFull = count * CardFull + (count - 1) * CardGap <= available;
            // When not every card fits in full: the player in turn on the local table, the own player online.
            bool Focus(PlayerState p) => _session.IsOnline ? p.Id == _session.LocalPlayerId : cur != null && p.Id == cur.Id;
            var hasFocus = s.Players.Any(Focus);
            // With five cards (someone left and someone joined) whoever left becomes a thin strip.
            bool Strip(PlayerState p) => !allFull && count > 4 && p.Left;
            var full = s.Players.Count(p => allFull || Focus(p));
            var strips = s.Players.Count(p => !(allFull || Focus(p)) && Strip(p));
            var compact = count - full - strips;
            var compactHeight = compact == 0 ? 0f : Mathf.Min(CardCompactMax, Mathf.Floor((available - (hasFocus || allFull ? full * CardFull : 0f) - strips * CardGone - (count - 1) * CardGap) / compact));
            var y = 0f;
            foreach (var p in s.Players)
            {
                var isTurn = cur != null && p.Id == cur.Id && s.Phase != V4Phase.GameEnd;
                var isFull = allFull || Focus(p);
                var height = isFull ? CardFull : Strip(p) ? CardGone : compactHeight;
                var card = V4Ui.Rect(_cardsRoot, "Card " + p.Name, UiAnchor.TL, 0, y, CardWidth, height);
                if (!isFull && Strip(p)) BuildGoneStrip(card, p);
                else BuildCard(card, p, isTurn, height, isFull);
                y += height + CardGap;
            }
        }

        private static void BuildGoneStrip(RectTransform card, PlayerState p)
        {
            V4Ui.Card(card, "Bg", V4Ui.Panel, UiAnchor.Stretch, 0, 0, 0, 0, 16);
            V4Ui.Card(card, "Stripe", V4Assets.PawnColor(p.Color), UiAnchor.TL, 0, 8, 8, 40, 4);
            V4Ui.Fit(V4Ui.Label(card, p.Name, 22, V4Ui.TextMuted, TextAnchor.MiddleLeft, UiAnchor.TL, 20, 8, 260, 40, FontStyle.Bold));
            V4Ui.Label(card, "SAIU", 22, V4Ui.Bad, TextAnchor.MiddleRight, UiAnchor.TR, 16, 8, 90, 40, FontStyle.Bold);
        }

        private void BuildCard(RectTransform card, PlayerState p, bool isTurn, float height, bool full)
        {
            var e = _session.Engine;
            var prof = _session.Content.Profession(p.ProfessionId);
            var color = V4Assets.PawnColor(p.Color);
            var mine = _session.IsOnline && p.Id == _session.LocalPlayerId;
            var gone = p.Eliminated;

            if (isTurn) V4Ui.Card(card, "Focus", V4Ui.Gold, UiAnchor.Stretch, -3, -3, -3, -3, 18);
            V4Ui.Card(card, "Bg", isTurn ? V4Ui.Raised : V4Ui.Panel, UiAnchor.Stretch, 0, 0, 0, 0, 16);
            V4Ui.Card(card, "Stripe", color, UiAnchor.TL, 0, 10, 8, height - 20, 4);

            var absent = _session.IsOnline && _session.Remote.Seats.Any(x => x.PlayerId == p.Id && !x.Connected);
            var pill = p.Left ? "SAIU" : p.Eliminated ? "ELIMINADO(A)" : p.HospitalTurnsRemaining > 0 ? "HOSPITAL · " + p.HospitalTurnsRemaining + (p.HospitalTurnsRemaining == 1 ? " turno" : " turnos") : absent ? "DESCONECTADO" : isTurn ? "▶ VEZ" : null;
            var bad = p.Eliminated || p.HospitalTurnsRemaining > 0 || absent;
            var pillWidth = pill == null ? 0f : bad ? 200f : 100f;
            var cell = p.ActivePawn >= 0 ? p.Pawns[p.ActivePawn] : null;
            var route = _session.Content.RouteOf(p.Color).Count - 1;
            var where = cell == null ? "Ludo completo" : cell.RouteIndex < 0 ? "peão na base" : "casa " + cell.RouteIndex + "/" + route;
            // Fiscal situation is private to the master on the local table and public online (V4 §2).
            var fiscal = _session.IsOnline && e.IsFiscalPublic ? p.Fiscal.Count(f => f.Status != FiscalStatus.Regularizado) : 0;
            var number = (_session.S.Players.IndexOf(p) + 1).ToString();
            var badgeColor = color;
            var badgeInk = V4Ui.OnColor(ref badgeColor);

            // Compact cards get a tighter pitch when five players share the column.
            var tight = !full && height < CardCompact;
            var top = full ? 6f : tight ? 4f : 12f;

            // header: colour badge (player number, so it does not depend on colour), name and a state pill
            var badge = V4Ui.Card(card, "Badge", badgeColor, UiAnchor.TL, 18, top + (full ? 8 : 0), 32, 32, 16);
            V4Ui.Label(badge.transform, number, 18, badgeInk, TextAnchor.MiddleCenter, UiAnchor.Stretch, 0, 0, 0, 0, FontStyle.Bold);
            var rightWidth = pill != null ? pillWidth + 8f : full ? 0f : 128f;
            V4Ui.Fit(V4Ui.Label(card, p.Name + (mine ? " (você)" : string.Empty), full ? 24 : 22, gone ? V4Ui.TextMuted : V4Ui.TextMain, TextAnchor.MiddleLeft, UiAnchor.TL, 58, top, 322 - rightWidth, 32, FontStyle.Bold));
            if (pill != null)
            {
                var chip = V4Ui.Card(card, "Pill", bad ? V4Ui.Bad : V4Ui.Gold, UiAnchor.TR, 10, top, pillWidth, 32, 16);
                V4Ui.Fit(V4Ui.Label(chip.transform, pill, 18, V4Ui.Ink, TextAnchor.MiddleCenter, UiAnchor.Stretch, 4, 0, 4, 0, FontStyle.Bold), 16);
            }

            var threshold = e.Rules.AttributeThreshold;
            string AttributeName(int a)
            {
                // Toxina and Cortisol also count the full bars since the last discharge: that count sends the player to hospital.
                return !full && AttributeIds.IsHealth((AttributeId)a)
                    ? AttrNames[a] + " (" + p.Attributes[a].HealthCyclesSinceDischarge + "/" + e.Rules.HealthCyclesToHospital + ")" : AttrNames[a];
            }
            var ability = p.AbilityUsedThisYear ? "usada" : "disponível";

            // Tall compact cards (4:3 screens): one attribute per row in larger text.
            if (!full && height >= CardRoomy)
            {
                if (pill == null) V4Ui.Label(card, where, 20, V4Ui.TextMain, TextAnchor.MiddleRight, UiAnchor.TR, 12, top, 124, 32, FontStyle.Bold);
                V4Ui.Label(card, "Carteira", 22, V4Ui.TextMuted, TextAnchor.MiddleLeft, UiAnchor.TL, 18, 48, 100, 36);
                var money = V4Ui.Label(card, V4Ui.Number(p.Wallet), 32, V4Ui.Gold, TextAnchor.MiddleLeft, UiAnchor.TL, 128, 46, 200, 40, FontStyle.Bold);
                money.gameObject.name = "WalletValue";
                var rowStep = Mathf.Floor((height - 90f - 40f) / AttrNames.Length);
                for (var a = 0; a < AttrNames.Length; a++)
                {
                    var y = 90f + a * rowStep;
                    V4Ui.Fit(V4Ui.Label(card, AttributeName(a), 24, gone ? V4Ui.TextMuted : V4Ui.TextMain, TextAnchor.MiddleLeft, UiAnchor.TL, 18, y, 290, 30));
                    V4Ui.Label(card, V4Ui.Dec(p.Attributes[a].Progress) + "/" + threshold, 24, a <= 2 ? V4Ui.Good : V4Ui.Bad, TextAnchor.MiddleRight, UiAnchor.TL, 312, y, 68, 30, FontStyle.Bold);
                }
                V4Ui.Fit(V4Ui.Label(card, "Reserva " + V4Ui.Number(p.ReserveBalance) + " · habilidade " + ability + (fiscal > 0 ? " · Fiscal " + fiscal : string.Empty), 22, V4Ui.TextMuted, TextAnchor.MiddleLeft, UiAnchor.BL, 18, 8, 364, 30));
                return;
            }

            if (!full)
            {
                if (pill == null) V4Ui.Label(card, where, 18, V4Ui.TextMain, TextAnchor.MiddleRight, UiAnchor.TR, 12, top, 124, 32, FontStyle.Bold);
                var wy = top + (tight ? 30f : 34f);
                V4Ui.Label(card, "Carteira", 18, V4Ui.TextMuted, TextAnchor.MiddleLeft, UiAnchor.TL, 18, wy, 80, 34);
                var wallet = V4Ui.Label(card, V4Ui.Number(p.Wallet), 28, V4Ui.Gold, TextAnchor.MiddleLeft, UiAnchor.TL, 104, wy, 130, 36, FontStyle.Bold);
                wallet.gameObject.name = "WalletValue";
                var step = tight ? 24f : 26f;
                var footer = 26f;
                // Spare height (4:3 screens) is spread between the attribute rows.
                step += Mathf.Clamp((height - CardCompact) / 6f, 0f, 20f);
                var ay = wy + (tight ? 36f : 40f);
                for (var a = 0; a < AttrNames.Length; a++)
                {
                    var x = a <= 2 ? 18f : 204f;
                    var y = ay + (a % 3) * step;
                    V4Ui.Fit(V4Ui.Label(card, AttributeName(a), 18, gone ? V4Ui.TextMuted : V4Ui.TextMain, TextAnchor.MiddleLeft, UiAnchor.TL, x, y, 138, 24));
                    V4Ui.Label(card, V4Ui.Dec(p.Attributes[a].Progress) + "/" + threshold, 18, a <= 2 ? V4Ui.Good : V4Ui.Bad, TextAnchor.MiddleRight, UiAnchor.TL, x + 140, y, 38, 24, FontStyle.Bold);
                }
                V4Ui.Fit(V4Ui.Label(card, "Reserva " + V4Ui.Number(p.ReserveBalance) + " · habilidade " + ability + (fiscal > 0 ? " · Fiscal " + fiscal : string.Empty), 18, V4Ui.TextMuted, TextAnchor.MiddleLeft, UiAnchor.BL, 18, tight ? 2 : 10, 364, footer));
                return;
            }

            V4Ui.Fit(V4Ui.Label(card, prof.Name + " · nível " + p.Level, 18, V4Ui.TextMuted, TextAnchor.MiddleLeft, UiAnchor.TL, 58, 40, 322, 24));

            StatTile(card, 18, "CARTEIRA", p.Wallet, "Wallet", V4Ui.Gold);
            StatTile(card, 141, "RESERVA", p.ReserveBalance, "Reserve", V4Ui.TextMain);
            StatTile(card, 264, "SALÁRIO", p.Salary, "Salary", V4Ui.TextMain);

            // six bars in two columns
            V4Ui.Label(card, "+ AVANÇA", 18, V4Ui.Good, TextAnchor.MiddleLeft, UiAnchor.TL, 18, 133, 178, 24, FontStyle.Bold);
            V4Ui.Label(card, "− RECUA", 18, V4Ui.Bad, TextAnchor.MiddleLeft, UiAnchor.TL, 204, 133, 178, 24, FontStyle.Bold);
            for (var a = 0; a < AttrNames.Length; a++)
            {
                var positive = a <= 2;
                var x = positive ? 18f : 204f;
                var y = 158f + (a % 3) * 30f;
                var bar = p.Attributes[a];
                V4Ui.Label(card, AttrNames[a], 18, gone ? V4Ui.TextMuted : V4Ui.TextMain, TextAnchor.MiddleLeft, UiAnchor.TL, x, y, 132, 22);
                var segment = (132f - 4f * (threshold - 1)) / threshold;
                for (var k = 0; k < threshold; k++)
                {
                    var slot = V4Ui.Box(card, "Slot", V4Ui.Track, UiAnchor.TL, x + k * (segment + 4f), y + 23, segment, 6);
                    var edge = slot.gameObject.AddComponent<Outline>(); edge.effectColor = V4Ui.Border; edge.effectDistance = new Vector2(1f, -1f);
                    var fill = Mathf.Clamp01((float)bar.Progress - k);
                    if (fill > 0f) V4Ui.Box(slot.transform, "Fill", positive ? V4Ui.Good : V4Ui.Bad, UiAnchor.TL, 0, 0, segment * fill, 6);
                }
                V4Ui.Label(card, V4Ui.Dec(bar.Progress) + "/" + threshold, 20, V4Ui.TextMain, TextAnchor.MiddleRight, UiAnchor.TL, x + 134, y + 3, 44, 26, FontStyle.Bold);
            }
            var limit = e.Rules.HealthCyclesToHospital;
            V4Ui.Fit(V4Ui.Label(card, "Hospital: Toxina " + p.Attributes[3].HealthCyclesSinceDischarge + "/" + limit + " · Cortisol " + p.Attributes[4].HealthCyclesSinceDischarge + "/" + limit,
                18, V4Ui.TextMuted, TextAnchor.MiddleRight, UiAnchor.TL, 18, 249, 364, 24));

            // pawns of the inner Ludo, the cell of the active one and the assets
            for (var k = 0; k < p.Pawns.Length; k++)
            {
                var pawn = p.Pawns[k];
                var active = k == p.ActivePawn && !pawn.Completed;
                if (active) V4Ui.Card(card, "Active", V4Ui.TextMain, UiAnchor.TL, 15 + k * 38, 275, 36, 36, 18);
                var onTrack = pawn.RouteIndex >= 0;
                var dot = V4Ui.Card(card, "Pawn" + k, pawn.Completed ? V4Ui.Gold : onTrack ? badgeColor : V4Ui.Track, UiAnchor.TL, 17 + k * 38, 277, 32, 32, 16);
                V4Ui.Label(dot.transform, pawn.Completed ? "✓" : (k + 1).ToString(), 18, pawn.Completed ? V4Ui.Ink : onTrack ? badgeInk : V4Ui.TextMuted, TextAnchor.MiddleCenter, UiAnchor.Stretch, 0, 0, 0, 0, FontStyle.Bold);
            }
            V4Ui.Fit(V4Ui.Label(card, where + (fiscal > 0 ? "  ·  Fiscal: " + fiscal : string.Empty), 18, V4Ui.TextMain, TextAnchor.MiddleRight, UiAnchor.TL, 176, 277, 206, 32, FontStyle.Bold));

            var car = e.VehicleActive(p) ? "carro (R" + p.VehicleExpiresAfterRound + ")" : "sem carro";
            V4Ui.Fit(V4Ui.Label(card, "Imóveis " + p.Properties + " · " + car + " · checkpoints " + p.CheckpointRights, 18, V4Ui.TextMuted, TextAnchor.MiddleLeft, UiAnchor.TL, 18, 314, 364, 24));
            V4Ui.Box(card, "Line", new Color(1f, 1f, 1f, 0.12f), UiAnchor.TL, 18, 340, 364, 1);
            var abilityColor = p.AbilityUsedThisYear ? V4Ui.TextMuted : V4Ui.Gold;
            V4Ui.Fit(V4Ui.Label(card, "★ " + prof.Ability, 20, abilityColor, TextAnchor.MiddleLeft, UiAnchor.TL, 18, 343, 252, 28, FontStyle.Bold));
            V4Ui.Fit(V4Ui.Label(card, "— " + ability, 18, abilityColor, TextAnchor.MiddleRight, UiAnchor.TL, 268, 343, 116, 28, FontStyle.Bold));
        }

        private static void StatTile(Transform card, float x, string label, int value, string name, Color valueColor)
        {
            var tile = V4Ui.Card(card, name, V4Ui.Track, UiAnchor.TL, x, 66, 116, 64, 8);
            V4Ui.Label(tile.transform, label, 18, V4Ui.TextMuted, TextAnchor.MiddleLeft, UiAnchor.TL, 8, 3, 106, 24, FontStyle.Bold);
            var number = V4Ui.Label(tile.transform, V4Ui.Number(value), 28, valueColor, TextAnchor.MiddleLeft, UiAnchor.TL, 8, 27, 104, 36, FontStyle.Bold);
            number.gameObject.name = name + "Value";
        }
    }
}
