using System;

namespace DataWebAPI.Models
{
    public class AuditLog
    {
        public int Id { get; set; }

        public int AdminId { get; set; }

        public string Action { get; set; } = "";

        public DateTime Timestamp { get; set; } = DateTime.UtcNow;

        public string Details { get; set; } = "";
    }
}