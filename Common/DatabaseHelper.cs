using Microsoft.Data.Sqlite;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System;
using ChatApplication.Common;

namespace ChatApplication.Common
{
    public class DatabaseHelper
    {
        private readonly string connectionString = Path.Combine(AppContext.BaseDirectory, "Data.db");

        public DatabaseHelper()
        {
            CreateChatMessagesTable();
        }
        public void CreateChatMessagesTable()
        {
            using (var connection = new SqliteConnection($"Data Source={connectionString}"))
            {
                connection.Open();
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = @"CREATE TABLE IF NOT EXISTS ChatMessages (
                                            Id TEXT PRIMARY KEY,
                                            Sender TEXT,
                                            Receiver TEXT,
                                            Content TEXT,
                                            TimeStamp TEXT,
                                            sTTN TEXT,
                                            dTTN TEXT,
                                            IsOwn INTEGER,
                                            MessageId TEXT,
                                            Status INTEGER)";
                    command.ExecuteNonQuery();
                }
            }
        }
        public void SaveChatMessage(ChatMessage message)
        {
            using (var connection = new SqliteConnection($"Data Source={connectionString}"))
            {
                connection.Open();
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = @"INSERT OR REPLACE INTO ChatMessages 
                                            (Id, Sender, Receiver, Content, TimeStamp, sTTN, dTTN, IsOwn, MessageId, Status) 
                                            VALUES (@Id, @Sender, @Receiver, @Content, @TimeStamp, @sTTN, @dTTN, @IsOwn, @MessageId, @Status)";
                    command.Parameters.AddWithValue("@Id", message.Id ?? Guid.NewGuid().ToString());
                    command.Parameters.AddWithValue("@Sender", message.Sender ?? "");
                    command.Parameters.AddWithValue("@Receiver", message.Receiver ?? "");
                    command.Parameters.AddWithValue("@Content", message.Text ?? "");
                    command.Parameters.AddWithValue("@TimeStamp", message.TimeStamp.ToString("o"));
                    command.Parameters.AddWithValue("@sTTN", message.sTTN ?? "");
                    command.Parameters.AddWithValue("@dTTN", message.dTTN ?? "");
                    command.Parameters.AddWithValue("@IsOwn", message.IsOwn ? 1 : 0);
                    command.Parameters.AddWithValue("@MessageId", message.MessageId ?? "");
                    command.Parameters.AddWithValue("@Status", (int)message.Status);
                    command.ExecuteNonQuery();
                }
            }
        }

        public List<ChatMessage> LoadChatMessages()
        {
            var messages = new List<ChatMessage>();
            using (var connection = new SqliteConnection($"Data Source={connectionString}"))
            {
                connection.Open();
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = "SELECT * FROM ChatMessages ORDER BY TimeStamp DESC";
                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            var msg = new ChatMessage
                            {
                                Id = reader["Id"].ToString() ?? "",
                                Sender = reader["Sender"].ToString() ?? "",
                                Receiver = reader["Receiver"].ToString() ?? "",
                                Text = reader["Content"].ToString() ?? "",
                                TimeStamp = DateTime.Parse(reader["TimeStamp"].ToString() ?? DateTime.Now.ToString("o")),
                                sTTN = reader["sTTN"].ToString() ?? "",
                                dTTN = reader["dTTN"].ToString() ?? "",
                                IsOwn = (long)reader["IsOwn"] == 1,
                                MessageId = reader["MessageId"].ToString() ?? "",
                                Status = (ChatMessage.MessageStatus)(long)reader["Status"]
                            };
                            messages.Add(msg);
                        }
                    }
                }
            }
            return messages;
        }
    }
}
