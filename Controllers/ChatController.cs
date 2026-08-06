using AeroChat.Hubs;
using AeroChat.Models;
using AeroChat.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;

namespace AeroChat.Controllers;

public class ChatController : Controller
{
    private readonly DataService _data;
    private readonly IWebHostEnvironment _env;
    private readonly IHubContext<ChatHub> _hub;
    private const long MaxFileSize = 20 * 1024 * 1024;

    public ChatController(DataService data, IWebHostEnvironment env, IHubContext<ChatHub> hub)
    {
        _data = data;
        _env = env;
        _hub = hub;
    }

    private string? CurrentUserId => HttpContext.Session.GetString("UserId");

    private IActionResult? Auth()
    {
        if (CurrentUserId == null) return RedirectToAction("Index", "Home");
        return null;
    }

    public IActionResult Index()
    {
        var a = Auth(); if (a != null) return a;
        var user = _data.GetUserById(CurrentUserId!);
        if (user == null) return RedirectToAction("Logout", "Home");

        ViewBag.CurrentUser = user;
        ViewBag.AllUsers = _data.GetUsers().Where(u => u.Id != user.Id).ToList();
        return View();
    }

    public IActionResult Conversation(string id)
    {
        var a = Auth(); if (a != null) return a;
        var current = _data.GetUserById(CurrentUserId!);
        var recipient = _data.GetUserById(id);
        if (current == null || recipient == null) return RedirectToAction("Index");

        var vm = new ChatViewModel
        {
            CurrentUser = current,
            Recipient = recipient,
            Messages = _data.GetConversation(current.Id, recipient.Id),
            AllUsers = _data.GetUsers().Where(u => u.Id != current.Id).ToList()
        };
        return View(vm);
    }

    public IActionResult GroupConversation(string id)
    {
        var a = Auth(); if (a != null) return a;
        var current = _data.GetUserById(CurrentUserId!);
        var group = _data.GetGroupById(id);
        if (current == null || group == null) return RedirectToAction("Index", "Groups");
        if (!group.MemberIds.Contains(current.Id)) return RedirectToAction("Index", "Groups");

        var vm = new GroupConversationViewModel
        {
            Group = group,
            CurrentUser = current,
            Members = _data.GetUserByIds(group.MemberIds),
            Messages = _data.GetGroupMessages(group.Id),
            AllUsers = _data.GetUsers().Where(u => u.Id != current.Id).ToList()
        };
        return View(vm);
    }

    [HttpPost]
    public async Task<IActionResult> SendFile(string receiverId, IFormFile file)
    {
        var a = Auth(); if (a != null) return a;
        var sender = _data.GetUserById(CurrentUserId!);
        if (sender == null || file == null || file.Length == 0)
            return RedirectToAction("Conversation", new { id = receiverId });

        if (file.Length > MaxFileSize)
        {
            TempData["Error"] = "El archivo supera el límite de 20 MB.";
            return RedirectToAction("Conversation", new { id = receiverId });
        }

        var ext = Path.GetExtension(file.FileName).ToLower();
        if (string.IsNullOrEmpty(ext)) ext = ".file";
        var type = GetMessageType(ext);
        var folder = type switch { MessageType.Image => "images", MessageType.Audio => "audios", _ => "documents" };
        var dir = Path.Combine(_env.WebRootPath, "uploads", folder);
        Directory.CreateDirectory(dir);
        var safeName = $"{Guid.NewGuid()}{ext}";
        await using (var stream = new FileStream(Path.Combine(dir, safeName), FileMode.Create))
            await file.CopyToAsync(stream);

        var msg = _data.AddMessage(new Message
        {
            SenderId = sender.Id, SenderName = sender.DisplayName,
            SenderColor = sender.AvatarColor, SenderAvatarPath = sender.AvatarPath,
            ReceiverId = receiverId,
            Content = file.FileName, Type = type,
            FileName = file.FileName, FilePath = $"/uploads/{folder}/{safeName}",
            FileSize = file.Length,
            CreatedAt = DateTime.UtcNow
        });

        var group = ChatHub.GroupStatic(sender.Id, receiverId);
        await _hub.Clients.Group(group).SendAsync("ReceiveMessage", msg);

        return RedirectToAction("Conversation", new { id = receiverId });
    }

    [HttpPost]
    public async Task<IActionResult> SendGroupFile(string groupId, IFormFile file)
    {
        var a = Auth(); if (a != null) return a;
        var sender = _data.GetUserById(CurrentUserId!);
        var group = _data.GetGroupById(groupId);
        if (sender == null || group == null || !group.MemberIds.Contains(sender.Id) || file == null || file.Length == 0)
            return RedirectToAction("GroupConversation", new { id = groupId });

        if (file.Length > MaxFileSize)
        {
            TempData["Error"] = "El archivo supera el límite de 20 MB.";
            return RedirectToAction("GroupConversation", new { id = groupId });
        }

        var ext = Path.GetExtension(file.FileName).ToLower();
        if (string.IsNullOrEmpty(ext)) ext = ".file";
        var type = GetMessageType(ext);
        var folder = type switch { MessageType.Image => "images", MessageType.Audio => "audios", _ => "documents" };
        var dir = Path.Combine(_env.WebRootPath, "uploads", folder);
        Directory.CreateDirectory(dir);
        var safeName = $"{Guid.NewGuid()}{ext}";
        await using (var stream = new FileStream(Path.Combine(dir, safeName), FileMode.Create))
            await file.CopyToAsync(stream);

        var msg = _data.AddMessage(new Message
        {
            SenderId = sender.Id, SenderName = sender.DisplayName,
            SenderColor = sender.AvatarColor, SenderAvatarPath = sender.AvatarPath,
            GroupId = group.Id,
            Content = file.FileName, Type = type,
            FileName = file.FileName, FilePath = $"/uploads/{folder}/{safeName}",
            FileSize = file.Length,
            CreatedAt = DateTime.UtcNow
        });

        await _hub.Clients.Group($"group_{group.Id}").SendAsync("ReceiveGroupMessage", msg);

        return RedirectToAction("GroupConversation", new { id = groupId });
    }

    private static MessageType GetMessageType(string ext) => ext switch
    {
        ".jpg" or ".jpeg" or ".png" or ".gif" or ".webp" => MessageType.Image,
        ".mp3" or ".ogg" or ".wav" or ".m4a" or ".aac" => MessageType.Audio,
        _ => MessageType.Document
    };
}
