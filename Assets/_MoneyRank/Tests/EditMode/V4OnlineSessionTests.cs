using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using MoneyRank.Domain.V4;
using MoneyRank.Domain.V4.Online;
using NUnit.Framework;

namespace MoneyRank.Tests.EditMode
{
    /// <summary>Authoritative online session over an in-process loopback (no Unity services involved).</summary>
    public sealed class V4OnlineSessionTests
    {
        private sealed class Room
        {
            public V4OnlineHost Host;
            public readonly Dictionary<ulong, V4OnlineClient> Clients = new Dictionary<ulong, V4OnlineClient>();
            public readonly Dictionary<ulong, List<string>> Errors = new Dictionary<ulong, List<string>>();
            public readonly Queue<int> Dice = new Queue<int>();
            public bool NextCoin = true;
            public int LargestPayload;

            public Room()
            {
                Host = new V4OnlineHost(V4TestContent.Content,
                    (connection, payload) =>
                    {
                        LargestPayload = Math.Max(LargestPayload, Encoding.UTF8.GetByteCount(payload));
                        if (Clients.TryGetValue(connection, out var c)) c.Receive(payload);
                    },
                    faces => Dice.Count > 0 ? Dice.Dequeue() : 1,
                    () => NextCoin);
            }

            public V4OnlineClient Join(ulong connection, string name, string secret = null)
            {
                var client = new V4OnlineClient(V4TestContent.Content, secret ?? "secret-" + connection, payload => Host.Receive(connection, payload));
                Clients[connection] = client;
                var errors = new List<string>();
                Errors[connection] = errors;
                client.Rejected += errors.Add;
                client.Hello(name);
                return client;
            }

            public static Room Started(out V4OnlineClient a, out V4OnlineClient b)
            {
                var room = new Room();
                a = room.Join(0, "Ana");
                b = room.Join(1, "Bia");
                b.Select(null, null, null, true);
                a.Start();
                return room;
            }
        }

        [Test]
        public void LobbyAssignsUniqueSeatsAndOnlyTheHostStarts()
        {
            var room = new Room();
            var a = room.Join(0, "Ana");
            a.Start();
            Assert.That(room.Host.Started, Is.False, "one player is not enough");
            var b = room.Join(1, "Bia");
            Assert.That(a.Seats.Select(s => s.ProfessionId).Distinct().Count(), Is.EqualTo(2));
            Assert.That(a.Seats.Select(s => s.Color).Distinct().Count(), Is.EqualTo(2));
            Assert.That(a.IsHost, Is.True);
            Assert.That(b.IsHost, Is.False);

            b.Select(null, a.Me.ProfessionId, null, true);
            Assert.That(room.Errors[1].Last(), Does.Contain("Profissão"));
            a.Start();
            Assert.That(room.Host.Started, Is.False, "guest not ready");
            b.Select("Beatriz", "P05", "amarelo", true);
            b.Start();
            Assert.That(room.Host.Started, Is.False, "guest cannot start");
            a.Start();
            Assert.That(room.Host.Started, Is.True);
            Assert.That(b.State.Config.Mode, Is.EqualTo("online"));
            Assert.That(b.State.Config.FiscalPrivateToMaster, Is.False);
            Assert.That(b.State.Players.Single(p => p.Id == b.PlayerId).Name, Is.EqualTo("Beatriz"));
        }

        [Test]
        public void RoomRefusesAFifthPlayerAndADifferentContentVersion()
        {
            var room = new Room();
            for (ulong i = 0; i < 4; i++) room.Join(i, "J" + i);
            room.Join(4, "Extra");
            Assert.That(room.Errors[4].Last(), Does.Contain("cheia"));
            Assert.That(room.Host.Seats.Count, Is.EqualTo(4));

            string reply = null;
            var host = new V4OnlineHost(V4TestContent.Content, (c, p) => reply = p, f => 1, () => true);
            host.Receive(9, NetCodec.Write(new NetMessage { Type = NetType.Hello, Secret = "s", ContentHash = "other" }));
            Assert.That(NetCodec.TryRead(reply).Error, Does.Contain("Versão"));
            host.Receive(9, "{ not json");
            Assert.That(NetCodec.TryRead(reply).Type, Is.EqualTo(NetType.Reject));
            Assert.That(host.Seats, Is.Empty);
        }

        [Test]
        public void OnlyTheTurnPlayerRollsAndTheAuthorityChoosesTheDice()
        {
            var room = Room.Started(out var a, out var b);
            room.Dice.Enqueue(2); room.Dice.Enqueue(3);
            b.SendIntent(IntentKind.Roll);
            Assert.That(room.Errors[1].Last(), Does.Contain("vez"));
            Assert.That(room.Dice.Count, Is.EqualTo(2), "a refused roll consumes nothing");

            a.SendIntent(IntentKind.Roll);
            Assert.That(b.State.LastDie1, Is.EqualTo(2));
            Assert.That(b.State.LastDie2, Is.EqualTo(3));
            Assert.That(b.State.Players.Single(p => p.Id == a.PlayerId).Position, Is.EqualTo(5));
            Assert.That(b.Revision, Is.EqualTo(a.Revision));
        }

        [Test]
        public void RepeatedOrOutdatedClicksDoNotRollTwice()
        {
            var room = new Room();
            string last = null;
            var a = new V4OnlineClient(V4TestContent.Content, "sa", p => { last = p; room.Host.Receive(0, p); });
            room.Clients[0] = a;
            var errors = new List<string>();
            a.Rejected += errors.Add;
            a.Hello("Ana");
            var b = room.Join(1, "Bia");
            b.Select(null, null, null, true);
            a.Start();

            room.Dice.Enqueue(1); room.Dice.Enqueue(1);      // doubles on a neutral landing keep the same player rolling
            room.Dice.Enqueue(1); room.Dice.Enqueue(2);
            var stale = a.Revision;
            a.SendIntent(IntentKind.Roll);
            var moves = room.Host.Engine.State.History.Count(h => h.Kind == "move");
            room.Host.Receive(0, last);                      // the very same packet again
            Assert.That(room.Host.Engine.State.History.Count(h => h.Kind == "move"), Is.EqualTo(moves));

            room.Host.Receive(0, NetCodec.Write(new NetMessage { Type = NetType.Intent, Intent = new NetIntent { Kind = IntentKind.Roll, CommandId = "other", Revision = stale } }));
            Assert.That(room.Host.Engine.State.History.Count(h => h.Kind == "move"), Is.EqualTo(moves));
            Assert.That(errors.Last(), Does.Contain("mudou"));
        }

        [Test]
        public void ADecisionBelongsToItsPlayerOnly()
        {
            var room = Room.Started(out var a, out var b);
            PlayUntil(room, s => s.Pending != null);
            var pending = room.Host.Engine.State.Pending;
            var owner = a.PlayerId == pending.PlayerId ? a : b;
            var other = owner == a ? b : a;
            var before = room.Host.Revision;
            Answer(other);
            Assert.That(room.Host.Revision, Is.EqualTo(before));
            Assert.That(room.Host.Engine.State.Pending.Id, Is.EqualTo(pending.Id));
            Answer(owner);
            Assert.That(room.Host.Revision, Is.GreaterThan(before));
        }

        [Test]
        public void DisconnectedPlayerKeepsTheSeatAndTakesItBackWithTheSameSecret()
        {
            var room = Room.Started(out var a, out var b);
            var seatId = b.PlayerId;
            room.Host.Disconnect(1);
            Assert.That(a.Seats.Single(s => s.PlayerId == seatId).Connected, Is.False);
            Assert.That(a.State.Players.Count, Is.EqualTo(2), "nothing is decided for the absent player");

            room.Join(2, "Intruso", "wrong");
            Assert.That(room.Errors[2].Last(), Does.Contain("começou"));

            var back = room.Join(3, "Bia", "secret-1");
            Assert.That(back.PlayerId, Is.EqualTo(seatId));
            Assert.That(back.State, Is.Not.Null);
            Assert.That(a.Seats.Single(s => s.PlayerId == seatId).Connected, Is.True);
        }

        [Test]
        public void UndoAndManualResultsHaveNoOnlineCommand()
        {
            var room = Room.Started(out var a, out _);
            a.SendIntent("undo");
            Assert.That(room.Errors[0].Last(), Does.Contain("desconhecido"));
            Assert.That(room.Host.Engine.Undo("x", "teste").Ok, Is.False);
        }

        [Test]
        public void LargeMessagesSurviveChunkingAndGarbageIsIgnored()
        {
            var random = new Random(11);
            var text = new string(Enumerable.Range(0, 60000).Select(_ => (char)random.Next(32, 500)).ToArray()) + "ção";
            var chunks = NetFraming.Pack(text);
            Assert.That(chunks.Count, Is.GreaterThan(1));
            Assert.That(chunks.All(c => c.Length <= NetFraming.ChunkSize + 1), Is.True);
            var assembler = new NetFraming.Assembler();
            Assert.That(assembler.Push(new byte[] { 1, 2, 3, 4 }), Is.Null);
            string rebuilt = null;
            foreach (var chunk in chunks) rebuilt = assembler.Push(chunk);
            Assert.That(rebuilt, Is.EqualTo(text));
        }

        [Test]
        public void ALongMatchStaysInSyncAndThePayloadStaysWithinTheTransportLimit()
        {
            var room = Room.Started(out var a, out var b);
            var random = new Random(7);
            PlayUntil(room, s => s.History.Count >= 400 || s.Phase == V4Phase.GameEnd, random);
            Assert.That(StateJson.Write(a.State), Is.EqualTo(StateJson.Write(room.Host.Engine.State)));
            Assert.That(StateJson.Write(b.State), Is.EqualTo(StateJson.Write(room.Host.Engine.State)));
            Assert.That(room.LargestPayload, Is.LessThan(2 * 1024 * 1024));
            TestContext.WriteLine("Largest snapshot: " + room.LargestPayload + " bytes, history " + a.State.History.Count);
        }

        private static void PlayUntil(Room room, Func<V4State, bool> done, Random random = null)
        {
            random = random ?? new Random(3);
            for (var step = 0; step < 4000; step++)
            {
                var s = room.Host.Engine.State;
                if (done(s)) return;
                var ownerId = s.Pending != null ? s.Pending.PlayerId : s.TurnOrder[s.CurrentIndex];
                var client = room.Clients.Values.Single(c => c.PlayerId == ownerId);
                room.NextCoin = random.Next(2) == 0;
                if (s.LiquidityBlocked) { room.Clients[0].SendIntent(IntentKind.ClearLiquidity); continue; }
                if (s.Pending != null) { Answer(client); continue; }
                room.Dice.Clear();
                room.Dice.Enqueue(random.Next(1, 7)); room.Dice.Enqueue(random.Next(1, 7));
                client.SendIntent(IntentKind.Roll);
            }
            Assert.Fail("The scripted match did not reach the expected situation.");
        }

        private static void Answer(V4OnlineClient client)
        {
            var d = client.State.Pending;
            switch (d.Kind)
            {
                case DecisionKind.TaxCoin:
                case DecisionKind.FiscalCoin:
                    client.SendIntent(IntentKind.Coin, d.Id);
                    break;
                case DecisionKind.HospitalModality:
                    client.SendIntent(IntentKind.Hospital, d.Id, d.OptionIds[0]);
                    break;
                case DecisionKind.AbilityChoice:
                    client.SendIntent(IntentKind.Ability, d.Id, d.OptionIds[0]);
                    break;
                default:
                    client.SendIntent(IntentKind.Choose, d.Id, d.OptionIds[0]);
                    break;
            }
        }
    }
}
