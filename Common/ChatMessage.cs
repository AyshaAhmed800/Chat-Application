using System;
namespace ChatApplication.Common;
    public sealed class ChatMessage
    {
        public string Text { get; set; } = "";
        public DateTime TimeStamp { get; set; }

        public string Remote { get; set; } = "";

        public bool IsOwn { get; set; }

        // ✅ UI uses these
        public bool IsSent => IsOwn;
        public bool IsReceived => !IsOwn;
    }

