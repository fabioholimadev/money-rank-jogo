using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MoneyRank.Domain.V4;
using MoneyRank.Domain.V4.Online;
using MoneyRank.Infrastructure.V4;
using UnityEngine;

namespace MoneyRank.V4.Presentation
{
    /// <summary>
    /// Glue between the pure engine and the scene: runs commands, autosaves atomically after every confirmed change,
    /// keeps the coffer display synchronized and tells the views to refresh.
    /// </summary>
    public sealed class V4Session
    {
        public V4Engine Engine { get; private set; }
        public V4SaveStore Store { get; }
        public CofferDisplaySync Coffer { get; }
        public string ExportDirectory { get; }
        public string LastSaveError { get; private set; }
        public string LastMessage { get; private set; }
        public event Action Changed;

        public V4State S => Engine.State;
        public V4ContentSet Content => Engine.Content;

        /// <summary>Set only in an online match: this device is one player and the authority owns the rules.</summary>
        public V4OnlineClient Remote { get; }
        public bool IsOnline => Remote != null;
        public string LocalPlayerId => Remote?.PlayerId;
        /// <summary>Local table: the master acts for everyone. Online: each device acts only for its own player.</summary>
        public bool Controls(string playerId) => !IsOnline || playerId == LocalPlayerId;

        /// <summary>Online only: shows a die roll or coin flip before the resulting state replaces the one on screen.</summary>
        public Action<V4State, RngRecord, Action> Presenter;
        private V4State _incoming;
        private bool _presenting;

        public static string RootDirectory => Path.Combine(Application.persistentDataPath, "MoneyRankV4");

        public V4Session(V4Engine engine, ICofferDisplayTransport transport = null)
        {
            Engine = engine;
            Store = new V4SaveStore(Path.Combine(RootDirectory, "Saves"));
            ExportDirectory = Path.Combine(RootDirectory, "Exports");
            Coffer = new CofferDisplaySync(transport ?? new NullCofferTransport());
            Coffer.Resync(S.FundCash);
        }

        public V4Session(V4OnlineClient remote)
        {
            Remote = remote ?? throw new ArgumentNullException(nameof(remote));
            Engine = new V4Engine(V4Assets.Content, remote.State);
            ExportDirectory = Path.Combine(RootDirectory, "Exports");
            Coffer = new CofferDisplaySync(new NullCofferTransport());
            remote.Changed += OnRemoteChanged;
        }

        public void Detach()
        {
            if (Remote != null) Remote.Changed -= OnRemoteChanged;
        }

        private void OnRemoteChanged()
        {
            if (Remote.State == null) return;
            _incoming = Remote.State;
            if (_presenting) return;
            var seen = Engine.State.Rng.Count;
            if (Presenter != null && _incoming.Rng.Count > seen)
            {
                _presenting = true;
                Presenter(_incoming, _incoming.Rng[_incoming.Rng.Count - 1], () => { _presenting = false; ApplyIncoming(); });
            }
            else ApplyIncoming();
        }

        private void ApplyIncoming()
        {
            Engine = new V4Engine(V4Assets.Content, _incoming);
            if (Remote.LastEvents.Count > 0) LastMessage = string.Join(" ", Remote.LastEvents);
            Changed?.Invoke();
        }

        // ------------------------------------------------------------------ player actions (local engine or online intent)

        private V4Result Act(Func<V4Engine, V4Result> local, Action online)
        {
            if (!IsOnline) return Exec(local);
            online();
            return V4Result.Success();
        }

        public V4Result Choose(PendingDecision d, string optionId) => Act(
            e => e.ChooseOption(NewCommandId(), d.Id, d.PlayerId, optionId),
            () => Remote.SendIntent(IntentKind.Choose, d.Id, optionId));

        public V4Result Swap(PendingDecision d, string fromOptionId, string toOptionId) => Act(
            e => e.SwapWithEntrepreneur(NewCommandId(), d.Id, d.PlayerId, fromOptionId, toOptionId),
            () => Remote.SendIntent(IntentKind.Swap, d.Id, toOptionId, fromOptionId));

        public V4Result ChooseHospital(PendingDecision d, string modality) => Act(
            e => e.ChooseHospital(NewCommandId(), d.Id, d.PlayerId, modality),
            () => Remote.SendIntent(IntentKind.Hospital, d.Id, modality));

        public V4Result ChooseAbility(PendingDecision d, string choice) => Act(
            e => e.ChooseAbility(NewCommandId(), d.Id, choice),
            () => Remote.SendIntent(IntentKind.Ability, d.Id, choice));

        public V4Result DriverFlex(string playerId, AttributeId attribute) => Act(
            e => e.UseDriverFlex(NewCommandId(), playerId, attribute),
            () => Remote.SendIntent(IntentKind.DriverFlex, attribute: (int)attribute));

        public V4Result InstallCheckpoint(string playerId) => Act(
            e => e.InstallCheckpoint(NewCommandId(), playerId),
            () => Remote.SendIntent(IntentKind.Checkpoint));

        public V4Result Redeem(string playerId, int amount) => Act(
            e => e.RedeemReserve(NewCommandId(), playerId, amount),
            () => Remote.SendIntent(IntentKind.Redeem, amount: amount));

        public V4Result ClearLiquidity(string note) => Act(
            e => e.ClearLiquidityBlock(NewCommandId(), note),
            () => Remote.SendIntent(IntentKind.ClearLiquidity));

        public static V4Session StartNew(IList<V4PlayerSetup> players, V4Config config, out string error, ICofferDisplayTransport transport = null)
        {
            var engine = new V4Engine(V4Assets.Content);
            var r = engine.Setup(players, config);
            error = r.Ok ? null : r.Error;
            if (!r.Ok) return null;
            var session = new V4Session(engine, transport);
            session.Persist();
            return session;
        }

        public static V4Session Resume(string sessionId, out string error, ICofferDisplayTransport transport = null)
        {
            var store = new V4SaveStore(Path.Combine(RootDirectory, "Saves"));
            var loaded = store.Load(sessionId);
            if (!loaded.Ok) { error = loaded.Error; return null; }
            if (loaded.State.ContentHash != V4Assets.Content.ContentHash)
            {
                error = "O conteúdo mudou desde este save (hash diferente). O save foi arquivado; inicie uma nova partida.";
                store.Archive(sessionId);
                return null;
            }
            error = loaded.RecoveredFromBackup ? "Save principal corrompido: restaurado do backup." : null;
            return new V4Session(new V4Engine(V4Assets.Content, loaded.State), transport);
        }

        /// <summary>Saved session ids, oldest first (the last one is the most recent).</summary>
        public static List<string> NewSaveList()
        {
            var store = new V4SaveStore(Path.Combine(RootDirectory, "Saves"));
            return store.ListSessionIds().OrderBy(id => File.GetLastWriteTimeUtc(store.PathFor(id))).ToList();
        }

        public static string NewCommandId() => "u" + Guid.NewGuid().ToString("N");

        /// <summary>Runs a command, autosaves on success and refreshes everything that depends on state.</summary>
        public V4Result Exec(Func<V4Engine, V4Result> command)
        {
            if (IsOnline) return V4Result.Fail("No modo online somente a sala aplica comandos.");
            var result = command(Engine);
            if (result.Ok && !result.Duplicate)
            {
                Persist();
                Coffer.Publish(S.FundCash);
            }
            LastMessage = result.Ok ? (result.Events.Count > 0 ? string.Join(" ", result.Events) : LastMessage) : result.Error;
            Changed?.Invoke();
            return result;
        }

        public V4Result Undo(string reason)
        {
            var result = Exec(e => e.Undo(NewCommandId(), reason));
            if (result.Ok) Coffer.Resync(S.FundCash);
            return result;
        }

        public void Persist()
        {
            if (IsOnline) return;                       // the authority owns the match; clients keep no save
            string error;
            Store.Save(S, out error);
            LastSaveError = error;
        }

        public IReadOnlyList<string> Export()
        {
            return V4Exporter.Export(S, ExportDirectory, "r" + S.History.Count);
        }

        public void Tick() => Coffer.Tick();
    }
}
