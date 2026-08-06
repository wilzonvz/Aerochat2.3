using AeroChat.Models;
using AeroChat.Services;
using Microsoft.AspNetCore.Mvc;

namespace AeroChat.Controllers;

public class GroupsController : Controller
{
    private readonly DataService _data;
    private readonly IWebHostEnvironment _env;
    private const long MaxFileSize = 5 * 1024 * 1024;

    public GroupsController(DataService data, IWebHostEnvironment env)
    {
        _data = data;
        _env = env;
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

        var all = _data.GetGroups();
        var vm = new GroupsViewModel
        {
            CurrentUser = user,
            MyGroups = all.Where(g => g.MemberIds.Contains(user.Id)).OrderBy(g => g.Name).ToList(),
            OtherGroups = all.Where(g => !g.MemberIds.Contains(user.Id)).OrderBy(g => g.Name).ToList(),
            AllUsers = _data.GetUsers().Where(u => u.Id != user.Id).ToList()
        };
        return View(vm);
    }

    public IActionResult Create()
    {
        var a = Auth(); if (a != null) return a;
        var user = _data.GetUserById(CurrentUserId!);
        if (user == null) return RedirectToAction("Index", "Home");

        var vm = new CreateGroupViewModel { AllUsers = _data.GetUsers().Where(u => u.Id != user.Id).ToList() };
        ViewBag.AllUsers = vm.AllUsers;
        ViewBag.CurrentUser = user;
        return View(vm);
    }

    [HttpPost]
    public IActionResult Create(CreateGroupViewModel vm)
    {
        var a = Auth(); if (a != null) return a;
        var user = _data.GetUserById(CurrentUserId!);
        if (user == null) return RedirectToAction("Index", "Home");

        vm.AllUsers = _data.GetUsers().Where(u => u.Id != user.Id).ToList();
        ViewBag.AllUsers = vm.AllUsers;

        if (string.IsNullOrWhiteSpace(vm.Name))
        {
            vm.Error = "El nombre del grupo no puede estar vacío.";
            return View(vm);
        }

        var group = _data.CreateGroup(vm.Name, vm.Description ?? "", user.Id, vm.SelectedMemberIds ?? new List<string>());
        return RedirectToAction("GroupConversation", "Chat", new { id = group!.Id });
    }

    public IActionResult Detail(string id)
    {
        var a = Auth(); if (a != null) return a;
        var user = _data.GetUserById(CurrentUserId!);
        var group = _data.GetGroupById(id);
        if (user == null || group == null) return RedirectToAction("Index");

        var isMember = group.MemberIds.Contains(user.Id);
        var vm = new GroupDetailViewModel
        {
            Group = group,
            CurrentUser = user,
            Members = _data.GetUserByIds(group.MemberIds),
            NonMembers = _data.GetUsers().Where(u => !group.MemberIds.Contains(u.Id)).ToList(),
            AllUsers = _data.GetUsers().Where(u => u.Id != user.Id).ToList(),
            IsOwner = group.OwnerId == user.Id,
            IsMember = isMember
        };
        return View(vm);
    }

    [HttpPost]
    public IActionResult Join(string id)
    {
        var a = Auth(); if (a != null) return a;
        var user = _data.GetUserById(CurrentUserId!);
        var group = _data.GetGroupById(id);
        if (user == null || group == null) return RedirectToAction("Index");
        if (!group.MemberIds.Contains(user.Id))
        {
            group.MemberIds.Add(user.Id);
            _data.UpdateGroup(group);
        }
        return RedirectToAction("Detail", new { id });
    }

    [HttpPost]
    public IActionResult AddMember(string id, string[] memberIds)
    {
        var a = Auth(); if (a != null) return a;
        var user = _data.GetUserById(CurrentUserId!);
        var group = _data.GetGroupById(id);
        if (user == null || group == null || group.OwnerId != user.Id) return RedirectToAction("Detail", new { id });

        foreach (var m in memberIds ?? Array.Empty<string>())
            if (!group.MemberIds.Contains(m)) group.MemberIds.Add(m);
        _data.UpdateGroup(group);

        return RedirectToAction("Detail", new { id });
    }

    [HttpPost]
    public IActionResult RemoveMember(string id, string memberId)
    {
        var a = Auth(); if (a != null) return a;
        var user = _data.GetUserById(CurrentUserId!);
        var group = _data.GetGroupById(id);
        if (user == null || group == null || group.OwnerId != user.Id || group.OwnerId == memberId) return RedirectToAction("Detail", new { id });

        group.MemberIds.Remove(memberId);
        _data.UpdateGroup(group);

        return RedirectToAction("Detail", new { id });
    }

    [HttpPost]
    public IActionResult Leave(string id)
    {
        var a = Auth(); if (a != null) return a;
        var user = _data.GetUserById(CurrentUserId!);
        var group = _data.GetGroupById(id);
        if (user == null || group == null) return RedirectToAction("Index");

        if (group.OwnerId == user.Id)
        {
            _data.DeleteGroup(group.Id);
            return RedirectToAction("Index");
        }

        group.MemberIds.Remove(user.Id);
        _data.UpdateGroup(group);
        return RedirectToAction("Index");
    }

    [HttpPost]
    public IActionResult Delete(string id)
    {
        var a = Auth(); if (a != null) return a;
        var user = _data.GetUserById(CurrentUserId!);
        var group = _data.GetGroupById(id);
        if (user == null || group == null || group.OwnerId != user.Id) return RedirectToAction("Index");

        _data.DeleteGroup(group.Id);
        return RedirectToAction("Index");
    }

    [HttpPost]
    public async Task<IActionResult> UploadAvatar(string id, IFormFile avatarFile)
    {
        var a = Auth(); if (a != null) return a;
        var user = _data.GetUserById(CurrentUserId!);
        var group = _data.GetGroupById(id);
        if (user == null || group == null || group.OwnerId != user.Id) return RedirectToAction("Detail", new { id });

        if (avatarFile != null && avatarFile.Length > 0 && avatarFile.Length <= MaxFileSize)
        {
            var ext = Path.GetExtension(avatarFile.FileName).ToLower();
            var dir = Path.Combine(_env.WebRootPath, "uploads", "groupavatars");
            Directory.CreateDirectory(dir);
            var name = $"{Guid.NewGuid()}{ext}";
            await using var stream = new FileStream(Path.Combine(dir, name), FileMode.Create);
            await avatarFile.CopyToAsync(stream);
            group.AvatarPath = $"/uploads/groupavatars/{name}";
            _data.UpdateGroup(group);
        }

        return RedirectToAction("Detail", new { id });
    }
}
