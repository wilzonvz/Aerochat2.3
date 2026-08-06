namespace AeroChat.Models;

public class User
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Username { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string Password { get; set; } = "";
    public string AvatarColor { get; set; } = "#6C63FF";
    public string? AvatarPath { get; set; }
    public string? BannerPath { get; set; }
    public string? Status { get; set; }
    public string? YoutubeSongUrl { get; set; }
    public List<string> FriendIds { get; set; } = new();
    public List<string> FriendRequests { get; set; } = new();
}

public class Group
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string OwnerId { get; set; } = "";
    public List<string> MemberIds { get; set; } = new();
    public string AvatarColor { get; set; } = $"#{Random.Shared.Next(0x1000000):X6}";
    public string? AvatarPath { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class Message
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string SenderId { get; set; } = "";
    public string SenderName { get; set; } = "";
    public string SenderColor { get; set; } = "#6C63FF";
    public string? SenderAvatarPath { get; set; }
    public string ReceiverId { get; set; } = "";
    public string? GroupId { get; set; }
    public string Content { get; set; } = "";
    public MessageType Type { get; set; } = MessageType.Text;
    public string? FileName { get; set; }
    public string? FilePath { get; set; }
    public long? FileSize { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? EditedAt { get; set; }
    public bool IsDeleted { get; set; } = false;
}

public enum MessageType { Text, Image, Audio, Document }

public class LoginViewModel
{
    public string Username { get; set; } = "";
    public string Password { get; set; } = "";
    public string? Error { get; set; }
}

public class ChatViewModel
{
    public User CurrentUser { get; set; } = new();
    public User Recipient { get; set; } = new();
    public List<Message> Messages { get; set; } = new();
    public List<User> AllUsers { get; set; } = new();
}

public class RegisterViewModel
{
    public string Username { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string Password { get; set; } = "";
    public string ConfirmPassword { get; set; } = "";
    public string? Error { get; set; }
}

public class EditProfileViewModel
{
    public string DisplayName { get; set; } = "";
    public string? Status { get; set; }
    public string? YoutubeSongUrl { get; set; }
    public string? Error { get; set; }
    public string? Success { get; set; }
}

public class ProfileViewModel
{
    public User ProfileUser { get; set; } = new();
    public User CurrentUser { get; set; } = new();
    public List<User> AllUsers { get; set; } = new();
    public string? YoutubeEmbedId { get; set; }
}

public class GroupConversationViewModel
{
    public Group Group { get; set; } = new();
    public User CurrentUser { get; set; } = new();
    public List<User> Members { get; set; } = new();
    public List<Message> Messages { get; set; } = new();
    public List<User> AllUsers { get; set; } = new();
}

public class GroupsViewModel
{
    public User CurrentUser { get; set; } = new();
    public List<Group> MyGroups { get; set; } = new();
    public List<Group> OtherGroups { get; set; } = new();
    public List<User> AllUsers { get; set; } = new();
}

public class CreateGroupViewModel
{
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public List<string> SelectedMemberIds { get; set; } = new();
    public List<User> AllUsers { get; set; } = new();
    public string? Error { get; set; }
}

public class GroupDetailViewModel
{
    public Group Group { get; set; } = new();
    public User CurrentUser { get; set; } = new();
    public List<User> Members { get; set; } = new();
    public List<User> NonMembers { get; set; } = new();
    public List<User> AllUsers { get; set; } = new();
    public bool IsOwner { get; set; }
    public bool IsMember { get; set; }
    public string? Error { get; set; }
    public string? Success { get; set; }
}

public class FriendsViewModel
{
    public User CurrentUser { get; set; } = new();
    public List<User> Friends { get; set; } = new();
    public List<User> IncomingRequests { get; set; } = new();
    public List<User> OutgoingRequests { get; set; } = new();
    public List<User> AllUsers { get; set; } = new();
}
