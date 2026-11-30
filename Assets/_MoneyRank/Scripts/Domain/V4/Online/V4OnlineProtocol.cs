using System.Collections.Generic;

namespace MoneyRank.Domain.V4.Online
{
    /// <summary>Message types exchanged between the technical host and the players (V4 §2: no mandatory master online).</summary>
    public static class NetType
    {
        // client -> host
        public const string Hello = "hello";
        public const string Select = "select";
        public const string Config = "config";
        public const string Start = "start";
        public const string Intent = "intent";
        public const string Leave = "leave";
        // host -> client
        public const string Lobby = "lobby";
        public const string State = "state";
        public const string Reject = "reject";
    }

    /// <summary>What a player asks the authority to do. Dice and coin results are never part of an intent.</summary>
    public static class IntentKind
    {
        public const string Roll = "roll";
        public const string Choose = "choose";
        public const string Swap = "swap";
        public const string Coin = "coin";
        public const string Hospital = "hospital";
        public const string Ability = "ability";
        public const string DriverFlex = "driver_flex";
        public const string Checkpoint = "checkpoint";
        public const string Redeem = "redeem";
        public const string ClearLiquidity = "clear_liquidity";
    }

    public sealed class NetSeat
    {
        public string PlayerId;
        public string Name;
        public string ProfessionId;
        public string Color;
        public bool Ready;
        public bool IsHost;
        public bool Connected;
    }

    public sealed class NetIntent
    {
        public string Kind;
        public string CommandId;
        /// <summary>State revision the player was looking at: a click made on an outdated screen is refused.</summary>
        public int Revision;
        public string DecisionId;
        public string OptionId;
        public string FromOptionId;
        public int Amount;
        public int Attribute;
    }

    /// <summary>Single envelope (serialized with <see cref="StateJson"/>); unused fields stay null.</summary>
    public sealed class NetMessage
    {
        public string Type;
        // hello / select
        public string Secret;               // random per-installation key that lets a player take their seat back
        public string ContentHash;
        public string Name;
        public string ProfessionId;
        public string Color;
        public bool Ready;
        // config
        public string DifficultyId;
        // intent
        public NetIntent Intent;
        // host -> client
        public string YourPlayerId;
        public bool Started;
        public int Revision;
        public List<NetSeat> Seats;
        public V4State State;
        public List<string> Events;
        public string Error;
    }

    public static class NetCodec
    {
        public static string Write(NetMessage message) => StateJson.Write(message);

        /// <summary>Null when the payload is not a well formed message (never throws on network input).</summary>
        public static NetMessage TryRead(string payload)
        {
            if (string.IsNullOrEmpty(payload)) return null;
            try
            {
                var m = StateJson.Read<NetMessage>(payload);
                return m == null || string.IsNullOrEmpty(m.Type) ? null : m;
            }
            catch (System.Exception)
            {
                return null;
            }
        }
    }
}
