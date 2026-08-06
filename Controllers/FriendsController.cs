using AeroChat.Models;
using AeroChat.Services;
using Microsoft.AspNetCore.Mvc;

namespace AeroChat.Controllers;

public class FriendsController : Controller
{
    private readonly DataService _data;

    public FriendsController(DataService data) => _data = data;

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

        var all = _data.GetUsers();
        var friends = _data.GetUserByIds(user.FriendIds);
        var incoming = _data.GetUserByIds(user.FriendRequests);
        var outgoing = all.Where(u => u.FriendRequests.Contains(user.Id)).ToList();
        var candidates = all
            .Where(u => u.Id != user.Id)
            .Where(u => !user.FriendIds.Contains(u.Id))
            .Where(u => !user.FriendRequests.Contains(u.Id))
            .Where(u => !u.FriendRequests.Contains(user.Id))
            .OrderBy(u => u.DisplayName)
            .ToList();

        var vm = new FriendsViewModel
        {
            CurrentUser = user,
            Friends = friends.OrderBy(u => u.DisplayName).ToList(),
            IncomingRequests = incoming.OrderBy(u => u.DisplayName).ToList(),
            OutgoingRequests = outgoing.OrderBy(u => u.DisplayName).ToList(),
            AllUsers = candidates
        };

        ViewBag.SidebarUsers = all.Where(u => u.Id != user.Id).OrderBy(u => u.DisplayName).ToList();
        return View(vm);
    }

    [HttpPost]
    public IActionResult Send(string id)
    {
        var a = Auth(); if (a != null) return a;
        var user = _data.GetUserById(CurrentUserId!);
        if (user == null) return RedirectToAction("Index");
        _data.SendFriendRequest(user.Id, id);
        return RedirectToAction("Index");
    }

    [HttpPost]
    public IActionResult Accept(string id)
    {
        var a = Auth(); if (a != null) return a;
        var user = _data.GetUserById(CurrentUserId!);
        if (user == null) return RedirectToAction("Index");
        _data.AcceptFriendRequest(user.Id, id);
        return RedirectToAction("Index");
    }

    [HttpPost]
    public IActionResult Reject(string id)
    {
        var a = Auth(); if (a != null) return a;
        var user = _data.GetUserById(CurrentUserId!);
        if (user == null) return RedirectToAction("Index");
        _data.RejectFriendRequest(user.Id, id);
        return RedirectToAction("Index");
    }

    [HttpPost]
    public IActionResult Cancel(string id)
    {
        var a = Auth(); if (a != null) return a;
        var user = _data.GetUserById(CurrentUserId!);
        if (user == null) return RedirectToAction("Index");
        _data.CancelFriendRequest(user.Id, id);
        return RedirectToAction("Index");
    }

    [HttpPost]
    public IActionResult Remove(string id)
    {
        var a = Auth(); if (a != null) return a;
        var user = _data.GetUserById(CurrentUserId!);
        if (user == null) return RedirectToAction("Index");
        _data.RemoveFriend(user.Id, id);
        return RedirectToAction("Index");
    }
}
