using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace MmoSlice
{
    public enum ChatChannel : byte
    {
        Say,
        Whisper,
        Party,
        System
    }

    public sealed class ChatRateLimiter
    {
        #region State

        private struct Bucket
        {
            public float Tokens;
            public double UpdatedAt;
        }

        private readonly Dictionary<ulong, Bucket> buckets = new Dictionary<ulong, Bucket>();
        private readonly int capacity;
        private readonly float refillSeconds;

        #endregion

        #region Public API

        public ChatRateLimiter(int capacity, float refillSeconds)
        {
            this.capacity = Mathf.Max(1, capacity);
            this.refillSeconds = Mathf.Max(0.01f, refillSeconds);
        }

        public bool TryConsume(ulong sender, double now)
        {
            if (!buckets.TryGetValue(sender, out Bucket bucket))
            {
                bucket = new Bucket { Tokens = capacity, UpdatedAt = now };
            }

            float earned = (float)((now - bucket.UpdatedAt) / refillSeconds);
            bucket.Tokens = Mathf.Min(capacity, bucket.Tokens + Mathf.Max(0f, earned));
            bucket.UpdatedAt = now;

            if (bucket.Tokens < 1f)
            {
                buckets[sender] = bucket;
                return false;
            }

            bucket.Tokens -= 1f;
            buckets[sender] = bucket;
            return true;
        }

        public void Remove(ulong sender)
        {
            buckets.Remove(sender);
        }

        #endregion
    }

    public static class ChatRules
    {
        #region Public API

        public static bool TrySanitize(string raw, int maxLength, out string clean)
        {
            clean = string.Empty;

            if (string.IsNullOrEmpty(raw))
            {
                return false;
            }

            StringBuilder builder = new StringBuilder(Mathf.Min(raw.Length, maxLength));
            bool lastWasSpace = true;

            for (int i = 0; i < raw.Length && builder.Length < maxLength; i++)
            {
                char character = raw[i];

                if (char.IsControl(character) || character == '<' || character == '>')
                {
                    character = ' ';
                }

                if (char.IsWhiteSpace(character))
                {
                    if (lastWasSpace)
                    {
                        continue;
                    }

                    lastWasSpace = true;
                    builder.Append(' ');
                    continue;
                }

                lastWasSpace = false;
                builder.Append(character);
            }

            clean = builder.ToString().TrimEnd();
            return clean.Length > 0;
        }

        #endregion
    }

    public enum ChatCommandKind : byte
    {
        Invalid,
        Message,
        Invite,
        Accept,
        Decline,
        Leave,
        Kick,
        Promote
    }

    public struct ChatCommand
    {
        public ChatCommandKind Kind;
        public ChatChannel Channel;
        public string Target;
        public string Text;
        public string Error;
    }

    public static class ChatCommandParser
    {
        #region Public API

        public static ChatCommand Parse(string input, ChatChannel defaultChannel)
        {
            ChatCommand command = new ChatCommand { Kind = ChatCommandKind.Invalid, Channel = defaultChannel, Target = string.Empty, Text = string.Empty };
            string trimmed = input == null ? string.Empty : input.Trim();

            if (trimmed.Length == 0)
            {
                command.Error = "Nothing to send.";
                return command;
            }

            if (trimmed[0] != '/')
            {
                command.Kind = ChatCommandKind.Message;
                command.Text = trimmed;
                return command;
            }

            SplitFirst(trimmed.Substring(1), out string verb, out string rest);

            switch (verb.ToLowerInvariant())
            {
                case "s":
                case "say":
                    return Message(command, ChatChannel.Say, string.Empty, rest);
                case "p":
                case "party":
                    return Message(command, ChatChannel.Party, string.Empty, rest);
                case "w":
                case "whisper":
                case "tell":
                    SplitFirst(rest, out string name, out string text);

                    if (name.Length == 0)
                    {
                        command.Error = "Usage: /w <name> <message>";
                        return command;
                    }

                    return Message(command, ChatChannel.Whisper, name, text);
                case "invite":
                case "inv":
                    return Targeted(command, ChatCommandKind.Invite, rest, "Usage: /invite <name>");
                case "kick":
                    return Targeted(command, ChatCommandKind.Kick, rest, "Usage: /kick <name>");
                case "promote":
                    return Targeted(command, ChatCommandKind.Promote, rest, "Usage: /promote <name>");
                case "accept":
                    command.Kind = ChatCommandKind.Accept;
                    return command;
                case "decline":
                    command.Kind = ChatCommandKind.Decline;
                    return command;
                case "leave":
                    command.Kind = ChatCommandKind.Leave;
                    return command;
                default:
                    command.Error = "Unknown command: /" + verb;
                    return command;
            }
        }

        #endregion

        #region Private Methods

        private static ChatCommand Message(ChatCommand command, ChatChannel channel, string target, string text)
        {
            command.Channel = channel;
            command.Target = target;

            if (text.Length == 0)
            {
                command.Error = "Nothing to send.";
                return command;
            }

            command.Kind = ChatCommandKind.Message;
            command.Text = text;
            return command;
        }

        private static ChatCommand Targeted(ChatCommand command, ChatCommandKind kind, string rest, string usage)
        {
            SplitFirst(rest, out string name, out _);

            if (name.Length == 0)
            {
                command.Error = usage;
                return command;
            }

            command.Kind = kind;
            command.Target = name;
            return command;
        }

        private static void SplitFirst(string text, out string first, out string rest)
        {
            text = text.Trim();
            int space = text.IndexOf(' ');

            if (space < 0)
            {
                first = text;
                rest = string.Empty;
                return;
            }

            first = text.Substring(0, space);
            rest = text.Substring(space + 1).Trim();
        }

        #endregion
    }
}
