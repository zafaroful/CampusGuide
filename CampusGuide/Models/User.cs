using System;

namespace CampusGuide.Models
{
    public class User
    {
        public string UserId { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Role { get; set; } = "student"; // admin, student, lecturer, visitor
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime LastLogin { get; set; } = DateTime.UtcNow;
        public bool IsActive { get; set; } = true;

        public User() { }

        public User(string email, string name, string role = "student")
        {
            Email = email;
            Name = name;
            Role = role;
            CreatedAt = DateTime.UtcNow;
            LastLogin = DateTime.UtcNow;
        }

        public bool IsAdmin => Role == "admin";
    }
}
