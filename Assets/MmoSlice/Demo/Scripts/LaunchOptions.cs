using System;
using System.Globalization;

namespace MmoSlice.Demo
{
    public sealed class LaunchOptions
    {
        #region State

        private readonly string[] arguments;

        #endregion

        #region Properties

        public bool Server { get; private set; }
        public bool Bot { get; private set; }
        public bool Host { get; private set; }
        public bool AutoConnect { get; private set; }
        public bool Offline { get; private set; }
        public bool HasPort { get; private set; }
        public ushort Port { get; private set; } = 7777;
        public string Address { get; private set; } = string.Empty;
        public string BackendUrl { get; private set; } = string.Empty;
        public string ServerSecret { get; private set; } = string.Empty;
        public string Username { get; private set; } = string.Empty;
        public string Password { get; private set; } = string.Empty;
        public string Character { get; private set; } = string.Empty;
        public string ClassId { get; private set; } = string.Empty;
        public int BotIndex { get; private set; }
        public float BotSeconds { get; private set; }
        public float LatencyMs { get; private set; }
        public float JitterMs { get; private set; }
        public float LossPercent { get; private set; }

        #endregion

        #region Public API

        public LaunchOptions(string[] arguments)
        {
            this.arguments = arguments ?? new string[0];
            Server = Has("-server");
            Bot = Has("-bot");
            Host = Has("-host");
            AutoConnect = Has("-autoconnect");
            Offline = Has("-offline");
            Address = Text("-ip", string.Empty);
            BackendUrl = Text("-backend", string.Empty);
            ServerSecret = Text("-serverSecret", string.Empty);
            Username = Text("-username", string.Empty);
            Password = Text("-password", string.Empty);
            Character = Text("-character", string.Empty);
            ClassId = Text("-class", string.Empty);
            BotIndex = (int)Number("-botIndex", 0f);
            BotSeconds = Number("-botSeconds", 0f);
            LatencyMs = Number("-latency", 0f);
            JitterMs = Number("-jitter", 0f);
            LossPercent = Number("-loss", 0f);

            string port = Text("-port", string.Empty);

            if (ushort.TryParse(port, NumberStyles.Integer, CultureInfo.InvariantCulture, out ushort parsed))
            {
                Port = parsed;
                HasPort = true;
            }
        }

        public static LaunchOptions FromCommandLine()
        {
            return new LaunchOptions(Environment.GetCommandLineArgs());
        }

        public bool Has(string flag)
        {
            return Array.IndexOf(arguments, flag) >= 0;
        }

        public string Text(string flag, string fallback)
        {
            int index = Array.IndexOf(arguments, flag);
            return index >= 0 && index + 1 < arguments.Length ? arguments[index + 1] : fallback;
        }

        public float Number(string flag, float fallback)
        {
            string text = Text(flag, string.Empty);
            return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) ? value : fallback;
        }

        #endregion
    }
}
