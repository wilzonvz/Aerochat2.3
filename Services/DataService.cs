using System.Globalization;
using System.Text.Json;
using AeroChat.Models;
using Microsoft.Data.Sqlite;

namespace AeroChat.Services;

public class DataService
{
    private readonly string _dataPath;
    private readonly string _dbFile;
    private readonly JsonSerializerOptions _opts = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };

    public DataService(IWebHostEnvironment env)
    {
        _dataPath = Path.Combine(env.ContentRootPath, "Data");
        _dbFile = Path.Combine(_dataPath, "aerochat.db");
        EnsureInitialized();
    }

    // ── CONEXIÓN / ESQUEMA ──────────────────────────────
    private SqliteConnection Open()
    {
        var conn = new SqliteConnection($"Data Source={_dbFile}");
        conn.Open();
        return conn;
    }

    private void EnsureInitialized()
    {
        if (!Directory.Exists(_dataPath)) Directory.CreateDirectory(_dataPath);

        using var conn = Open();
        using (var pragma = conn.CreateCommand())
        {
            pragma.CommandText = "PRAGMA journal_mode=WAL;";
            pragma.ExecuteNonQuery();
        }
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                CREATE TABLE IF NOT EXISTS Users (
                    Id            TEXT PRIMARY KEY,
                    Username      TEXT NOT NULL,
                    DisplayName   TEXT NOT NULL,
                    Password      TEXT NOT NULL,
                    AvatarColor   TEXT NOT NULL,
                    AvatarPath    TEXT NULL,
                    BannerPath    TEXT NULL,
                    Status        TEXT NULL,
                    YoutubeSongUrl TEXT NULL,
                    FriendIds     TEXT NOT NULL DEFAULT '[]',
                    FriendRequests TEXT NOT NULL DEFAULT '[]'
                );
                CREATE TABLE IF NOT EXISTS Groups (
                    Id          TEXT PRIMARY KEY,
                    Name        TEXT NOT NULL,
                    Description TEXT NOT NULL,
                    OwnerId     TEXT NOT NULL,
                    MemberIds   TEXT NOT NULL DEFAULT '[]',
                    AvatarColor TEXT NOT NULL,
                    AvatarPath  TEXT NULL,
                    CreatedAt   TEXT NOT NULL
                );
                CREATE TABLE IF NOT EXISTS Messages (
                    Id               TEXT PRIMARY KEY,
                    SenderId         TEXT NOT NULL,
                    SenderName       TEXT NOT NULL,
                    SenderColor      TEXT NOT NULL,
                    SenderAvatarPath TEXT NULL,
                    ReceiverId       TEXT NOT NULL,
                    GroupId          TEXT NULL,
                    Content          TEXT NOT NULL,
                    Type             TEXT NOT NULL,
                    FileName         TEXT NULL,
                    FilePath         TEXT NULL,
                    FileSize         INTEGER NULL,
                    CreatedAt        TEXT NOT NULL,
                    EditedAt         TEXT NULL,
                    IsDeleted        INTEGER NOT NULL
                );
                """;
            cmd.ExecuteNonQuery();
        }

        if (Count(conn, "Users") == 0)
        {
            try { ImportFromJson(conn); }
            catch (Exception ex)
            {
                try { File.AppendAllText(Path.Combine(_dataPath, "import-error.log"), ex.ToString()); } catch { }
            }

            if (Count(conn, "Users") == 0) SeedDemo(conn);
        }
    }

    private static long Count(SqliteConnection conn, string table)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"SELECT COUNT(*) FROM {table}";
        return (long)cmd.ExecuteScalar()!;
    }

    private static string ToDbDate(DateTime dt) => dt.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);
    private static DateTime FromDbDate(string s) => DateTime.Parse(s, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);

    // ── MAPEO ───────────────────────────────────────────
    private static User ReadUser(SqliteDataReader r) => new()
    {
        Id = r.GetString(0),
        Username = r.GetString(1),
        DisplayName = r.GetString(2),
        Password = r.GetString(3),
        AvatarColor = r.GetString(4),
        AvatarPath = r.IsDBNull(5) ? null : r.GetString(5),
        BannerPath = r.IsDBNull(6) ? null : r.GetString(6),
        Status = r.IsDBNull(7) ? null : r.GetString(7),
        YoutubeSongUrl = r.IsDBNull(8) ? null : r.GetString(8),
        FriendIds = JsonSerializer.Deserialize<List<string>>(r.IsDBNull(9) ? "[]" : r.GetString(9)) ?? new(),
        FriendRequests = JsonSerializer.Deserialize<List<string>>(r.IsDBNull(10) ? "[]" : r.GetString(10)) ?? new()
    };

    private static Group ReadGroup(SqliteDataReader r) => new()
    {
        Id = r.GetString(0),
        Name = r.GetString(1),
        Description = r.GetString(2),
        OwnerId = r.GetString(3),
        MemberIds = JsonSerializer.Deserialize<List<string>>(r.IsDBNull(4) ? "[]" : r.GetString(4)) ?? new(),
        AvatarColor = r.GetString(5),
        AvatarPath = r.IsDBNull(6) ? null : r.GetString(6),
        CreatedAt = FromDbDate(r.GetString(7))
    };

    private static Message ReadMessage(SqliteDataReader r) => new()
    {
        Id = r.GetString(0),
        SenderId = r.GetString(1),
        SenderName = r.GetString(2),
        SenderColor = r.GetString(3),
        SenderAvatarPath = r.IsDBNull(4) ? null : r.GetString(4),
        ReceiverId = r.GetString(5),
        GroupId = r.IsDBNull(6) ? null : r.GetString(6),
        Content = r.GetString(7),
        Type = Enum.Parse<MessageType>(r.GetString(8)),
        FileName = r.IsDBNull(9) ? null : r.GetString(9),
        FilePath = r.IsDBNull(10) ? null : r.GetString(10),
        FileSize = r.IsDBNull(11) ? null : r.GetInt64(11),
        CreatedAt = FromDbDate(r.GetString(12)),
        EditedAt = r.IsDBNull(13) ? null : FromDbDate(r.GetString(13)),
        IsDeleted = r.GetInt64(14) != 0
    };

    // ── INSERTs ─────────────────────────────────────────
    private static void InsertUser(SqliteConnection conn, User u)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO Users (Id, Username, DisplayName, Password, AvatarColor, AvatarPath, BannerPath, Status, YoutubeSongUrl, FriendIds, FriendRequests)
            VALUES (@Id, @Username, @DisplayName, @Password, @AvatarColor, @AvatarPath, @BannerPath, @Status, @YoutubeSongUrl, @FriendIds, @FriendRequests)
            """;
        cmd.Parameters.AddWithValue("@Id", u.Id);
        cmd.Parameters.AddWithValue("@Username", u.Username);
        cmd.Parameters.AddWithValue("@DisplayName", u.DisplayName);
        cmd.Parameters.AddWithValue("@Password", u.Password);
        cmd.Parameters.AddWithValue("@AvatarColor", u.AvatarColor);
        cmd.Parameters.AddWithValue("@AvatarPath", (object?)u.AvatarPath ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@BannerPath", (object?)u.BannerPath ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Status", (object?)u.Status ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@YoutubeSongUrl", (object?)u.YoutubeSongUrl ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@FriendIds", JsonSerializer.Serialize(u.FriendIds));
        cmd.Parameters.AddWithValue("@FriendRequests", JsonSerializer.Serialize(u.FriendRequests));
        cmd.ExecuteNonQuery();
    }

    private static void InsertGroup(SqliteConnection conn, Group g)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO Groups (Id, Name, Description, OwnerId, MemberIds, AvatarColor, AvatarPath, CreatedAt)
            VALUES (@Id, @Name, @Description, @OwnerId, @MemberIds, @AvatarColor, @AvatarPath, @CreatedAt)
            """;
        cmd.Parameters.AddWithValue("@Id", g.Id);
        cmd.Parameters.AddWithValue("@Name", g.Name);
        cmd.Parameters.AddWithValue("@Description", g.Description);
        cmd.Parameters.AddWithValue("@OwnerId", g.OwnerId);
        cmd.Parameters.AddWithValue("@MemberIds", JsonSerializer.Serialize(g.MemberIds));
        cmd.Parameters.AddWithValue("@AvatarColor", g.AvatarColor);
        cmd.Parameters.AddWithValue("@AvatarPath", (object?)g.AvatarPath ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@CreatedAt", ToDbDate(g.CreatedAt));
        cmd.ExecuteNonQuery();
    }

    private static void InsertMessage(SqliteConnection conn, Message m)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO Messages (Id, SenderId, SenderName, SenderColor, SenderAvatarPath, ReceiverId, GroupId, Content, Type, FileName, FilePath, FileSize, CreatedAt, EditedAt, IsDeleted)
            VALUES (@Id, @SenderId, @SenderName, @SenderColor, @SenderAvatarPath, @ReceiverId, @GroupId, @Content, @Type, @FileName, @FilePath, @FileSize, @CreatedAt, @EditedAt, @IsDeleted)
            """;
        cmd.Parameters.AddWithValue("@Id", m.Id);
        cmd.Parameters.AddWithValue("@SenderId", m.SenderId);
        cmd.Parameters.AddWithValue("@SenderName", m.SenderName);
        cmd.Parameters.AddWithValue("@SenderColor", m.SenderColor);
        cmd.Parameters.AddWithValue("@SenderAvatarPath", (object?)m.SenderAvatarPath ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@ReceiverId", m.ReceiverId);
        cmd.Parameters.AddWithValue("@GroupId", (object?)m.GroupId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Content", m.Content);
        cmd.Parameters.AddWithValue("@Type", m.Type.ToString());
        cmd.Parameters.AddWithValue("@FileName", (object?)m.FileName ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@FilePath", (object?)m.FilePath ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@FileSize", (object?)m.FileSize ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@CreatedAt", ToDbDate(m.CreatedAt));
        cmd.Parameters.AddWithValue("@EditedAt", m.EditedAt.HasValue ? ToDbDate(m.EditedAt.Value) : DBNull.Value);
        cmd.Parameters.AddWithValue("@IsDeleted", m.IsDeleted ? 1 : 0);
        cmd.ExecuteNonQuery();
    }

    // ── SIEMBRA / MIGRACIÓN ─────────────────────────────
    private void ImportFromJson(SqliteConnection conn)
    {
        var usersFile = Path.Combine(_dataPath, "users.json");
        if (!File.Exists(usersFile)) throw new FileNotFoundException("users.json no existe");

        foreach (var u in JsonSerializer.Deserialize<List<User>>(File.ReadAllText(usersFile), _opts) ?? new())
            InsertUser(conn, u);

        var groupsFile = Path.Combine(_dataPath, "groups.json");
        if (File.Exists(groupsFile))
            foreach (var g in JsonSerializer.Deserialize<List<Group>>(File.ReadAllText(groupsFile), _opts) ?? new())
                InsertGroup(conn, g);

        var messagesFile = Path.Combine(_dataPath, "messages.json");
        if (File.Exists(messagesFile))
            foreach (var m in JsonSerializer.Deserialize<List<Message>>(File.ReadAllText(messagesFile), _opts) ?? new())
                InsertMessage(conn, m);
    }

    private void SeedDemo(SqliteConnection conn)
    {
        var alejandro = new User { Id = "u1", Username = "demo1", DisplayName = "Alejandro", Password = "demo123", AvatarColor = "#6C63FF", Status = "Disponible", FriendIds = new List<string> { "u2" }, FriendRequests = new List<string> { "u3" } };
        var maria = new User { Id = "u2", Username = "demo2", DisplayName = "María", Password = "demo123", AvatarColor = "#00C2A8", Status = "En clase", FriendIds = new List<string> { "u1", "u3" } };
        var carlos = new User { Id = "u3", Username = "demo3", DisplayName = "Carlos", Password = "demo123", AvatarColor = "#FF6584", FriendIds = new List<string> { "u2" } };

        InsertUser(conn, alejandro);
        InsertUser(conn, maria);
        InsertUser(conn, carlos);

        InsertGroup(conn, new Group
        {
            Id = "g1",
            Name = "Sistemas Operativos",
            Description = "Grupo para el proyecto de mensajería",
            OwnerId = "u1",
            MemberIds = new List<string> { "u1", "u2" },
            AvatarColor = "#0A84FF",
            CreatedAt = DateTime.UtcNow
        });

        InsertMessage(conn, new Message { Id = "m1", SenderId = "u1", SenderName = "Alejandro", SenderColor = "#6C63FF", ReceiverId = "u2", Content = "¡Hola María!", CreatedAt = DateTime.UtcNow.AddHours(-3) });
        InsertMessage(conn, new Message { Id = "m2", SenderId = "u2", SenderName = "María", SenderColor = "#00C2A8", ReceiverId = "u1", Content = "¡Hola! ¿Cómo vas con el proyecto?", CreatedAt = DateTime.UtcNow.AddHours(-2) });
        InsertMessage(conn, new Message { Id = "m3", SenderId = "u1", SenderName = "Alejandro", SenderColor = "#6C63FF", GroupId = "g1", Content = "Bienvenidos al grupo de Sistemas Operativos", CreatedAt = DateTime.UtcNow.AddHours(-1) });
    }

    // ── USERS ───────────────────────────────────────────
    public List<User> GetUsers()
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id, Username, DisplayName, Password, AvatarColor, AvatarPath, BannerPath, Status, YoutubeSongUrl, FriendIds, FriendRequests FROM Users ORDER BY DisplayName";
        var list = new List<User>();
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(ReadUser(r));
        return list;
    }

    private static User? GetUserById(SqliteConnection conn, string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id, Username, DisplayName, Password, AvatarColor, AvatarPath, BannerPath, Status, YoutubeSongUrl, FriendIds, FriendRequests FROM Users WHERE Id = @Id";
        cmd.Parameters.AddWithValue("@Id", id);
        using var r = cmd.ExecuteReader();
        return r.Read() ? ReadUser(r) : null;
    }

    public User? GetUserById(string id)
    {
        using var conn = Open();
        return GetUserById(conn, id);
    }

    public User? GetUserByUsername(string username)
    {
        if (string.IsNullOrEmpty(username)) return null;
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id, Username, DisplayName, Password, AvatarColor, AvatarPath, BannerPath, Status, YoutubeSongUrl, FriendIds, FriendRequests FROM Users WHERE Username = @Username COLLATE NOCASE";
        cmd.Parameters.AddWithValue("@Username", username);
        using var r = cmd.ExecuteReader();
        return r.Read() ? ReadUser(r) : null;
    }

    public List<User> GetUserByIds(IEnumerable<string> ids)
    {
        var set = ids.ToHashSet();
        return GetUsers().Where(u => set.Contains(u.Id)).ToList();
    }

    public User? ValidateLogin(string username, string password)
    {
        if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password)) return null;
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id, Username, DisplayName, Password, AvatarColor, AvatarPath, BannerPath, Status, YoutubeSongUrl, FriendIds, FriendRequests FROM Users WHERE Username = @Username COLLATE NOCASE AND Password = @Password";
        cmd.Parameters.AddWithValue("@Username", username);
        cmd.Parameters.AddWithValue("@Password", password);
        using var r = cmd.ExecuteReader();
        return r.Read() ? ReadUser(r) : null;
    }

    private static bool UpdateUser(SqliteConnection conn, User updated)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE Users SET Username=@Username, DisplayName=@DisplayName, Password=@Password, AvatarColor=@AvatarColor,
                AvatarPath=@AvatarPath, BannerPath=@BannerPath, Status=@Status, YoutubeSongUrl=@YoutubeSongUrl,
                FriendIds=@FriendIds, FriendRequests=@FriendRequests
            WHERE Id=@Id
            """;
        cmd.Parameters.AddWithValue("@Id", updated.Id);
        cmd.Parameters.AddWithValue("@Username", updated.Username);
        cmd.Parameters.AddWithValue("@DisplayName", updated.DisplayName);
        cmd.Parameters.AddWithValue("@Password", updated.Password);
        cmd.Parameters.AddWithValue("@AvatarColor", updated.AvatarColor);
        cmd.Parameters.AddWithValue("@AvatarPath", (object?)updated.AvatarPath ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@BannerPath", (object?)updated.BannerPath ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Status", (object?)updated.Status ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@YoutubeSongUrl", (object?)updated.YoutubeSongUrl ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@FriendIds", JsonSerializer.Serialize(updated.FriendIds));
        cmd.Parameters.AddWithValue("@FriendRequests", JsonSerializer.Serialize(updated.FriendRequests));
        return cmd.ExecuteNonQuery() > 0;
    }

    public bool UpdateUser(User updated)
    {
        using var conn = Open();
        return UpdateUser(conn, updated);
    }

    public User? RegisterUser(string username, string displayName, string password)
    {
        using var conn = Open();
        using var tx = conn.BeginTransaction();
        if (GetUserByUsername(username) != null) return null;

        var user = new User
        {
            Id = Guid.NewGuid().ToString(),
            Username = username.ToLower(),
            DisplayName = displayName,
            Password = password,
            AvatarColor = $"#{Random.Shared.Next(0x1000000):X6}"
        };
        InsertUser(conn, user);
        tx.Commit();
        return user;
    }

    // ── FRIENDS ─────────────────────────────────────────
    public bool SendFriendRequest(string requesterId, string targetId)
    {
        using var conn = Open();
        using var tx = conn.BeginTransaction();
        var requester = GetUserById(conn, requesterId);
        var target = GetUserById(conn, targetId);
        if (requester == null || target == null) return false;
        if (requester.Id == target.Id) return false;
        if (requester.FriendIds.Contains(targetId) || target.FriendIds.Contains(requesterId)) return false;
        if (target.FriendRequests.Contains(requesterId)) return false;

        target.FriendRequests.Add(requesterId);
        UpdateUser(conn, target);
        tx.Commit();
        return true;
    }

    public bool AcceptFriendRequest(string myId, string requesterId)
    {
        using var conn = Open();
        using var tx = conn.BeginTransaction();
        var me = GetUserById(conn, myId);
        var them = GetUserById(conn, requesterId);
        if (me == null || them == null || !me.FriendRequests.Contains(requesterId)) return false;

        me.FriendRequests.Remove(requesterId);
        if (!me.FriendIds.Contains(requesterId)) me.FriendIds.Add(requesterId);
        if (!them.FriendIds.Contains(myId)) them.FriendIds.Add(myId);
        UpdateUser(conn, me);
        UpdateUser(conn, them);
        tx.Commit();
        return true;
    }

    public bool RejectFriendRequest(string myId, string requesterId)
    {
        using var conn = Open();
        using var tx = conn.BeginTransaction();
        var me = GetUserById(conn, myId);
        if (me == null) return false;

        me.FriendRequests.Remove(requesterId);
        UpdateUser(conn, me);
        tx.Commit();
        return true;
    }

    public bool CancelFriendRequest(string myId, string targetId)
    {
        using var conn = Open();
        using var tx = conn.BeginTransaction();
        var target = GetUserById(conn, targetId);
        if (target == null) return false;

        target.FriendRequests.Remove(myId);
        UpdateUser(conn, target);
        tx.Commit();
        return true;
    }

    public bool RemoveFriend(string myId, string otherId)
    {
        using var conn = Open();
        using var tx = conn.BeginTransaction();
        var me = GetUserById(conn, myId);
        var them = GetUserById(conn, otherId);
        if (me == null || them == null) return false;

        me.FriendIds.Remove(otherId);
        them.FriendIds.Remove(myId);
        UpdateUser(conn, me);
        UpdateUser(conn, them);
        tx.Commit();
        return true;
    }

    // ── GROUPS ──────────────────────────────────────────
    public List<Group> GetGroups()
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id, Name, Description, OwnerId, MemberIds, AvatarColor, AvatarPath, CreatedAt FROM Groups ORDER BY Name";
        var list = new List<Group>();
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(ReadGroup(r));
        return list;
    }

    private static Group? GetGroupById(SqliteConnection conn, string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id, Name, Description, OwnerId, MemberIds, AvatarColor, AvatarPath, CreatedAt FROM Groups WHERE Id = @Id";
        cmd.Parameters.AddWithValue("@Id", id);
        using var r = cmd.ExecuteReader();
        return r.Read() ? ReadGroup(r) : null;
    }

    public Group? GetGroupById(string id)
    {
        using var conn = Open();
        return GetGroupById(conn, id);
    }

    public Group? CreateGroup(string name, string description, string ownerId, IEnumerable<string> memberIds)
    {
        var members = memberIds.Distinct().ToList();
        if (!members.Contains(ownerId)) members.Insert(0, ownerId);

        var group = new Group
        {
            Id = Guid.NewGuid().ToString(),
            Name = name.Trim(),
            Description = description?.Trim() ?? "",
            OwnerId = ownerId,
            MemberIds = members,
            CreatedAt = DateTime.UtcNow
        };

        using var conn = Open();
        InsertGroup(conn, group);
        return group;
    }

    private static bool UpdateGroup(SqliteConnection conn, Group updated)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE Groups SET Name=@Name, Description=@Description, OwnerId=@OwnerId, MemberIds=@MemberIds, AvatarColor=@AvatarColor, AvatarPath=@AvatarPath, CreatedAt=@CreatedAt
            WHERE Id=@Id
            """;
        cmd.Parameters.AddWithValue("@Id", updated.Id);
        cmd.Parameters.AddWithValue("@Name", updated.Name);
        cmd.Parameters.AddWithValue("@Description", updated.Description);
        cmd.Parameters.AddWithValue("@OwnerId", updated.OwnerId);
        cmd.Parameters.AddWithValue("@MemberIds", JsonSerializer.Serialize(updated.MemberIds));
        cmd.Parameters.AddWithValue("@AvatarColor", updated.AvatarColor);
        cmd.Parameters.AddWithValue("@AvatarPath", (object?)updated.AvatarPath ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@CreatedAt", ToDbDate(updated.CreatedAt));
        return cmd.ExecuteNonQuery() > 0;
    }

    public bool UpdateGroup(Group updated)
    {
        using var conn = Open();
        return UpdateGroup(conn, updated);
    }

    public bool DeleteGroup(string groupId)
    {
        using var conn = Open();
        using var tx = conn.BeginTransaction();
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "DELETE FROM Groups WHERE Id = @Id";
            cmd.Parameters.AddWithValue("@Id", groupId);
            cmd.ExecuteNonQuery();
        }
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "DELETE FROM Messages WHERE GroupId = @Id";
            cmd.Parameters.AddWithValue("@Id", groupId);
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
        return true;
    }

    // ── MESSAGES ────────────────────────────────────────
    public List<Message> GetMessages()
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id, SenderId, SenderName, SenderColor, SenderAvatarPath, ReceiverId, GroupId, Content, Type, FileName, FilePath, FileSize, CreatedAt, EditedAt, IsDeleted FROM Messages ORDER BY CreatedAt";
        var list = new List<Message>();
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(ReadMessage(r));
        return list;
    }

    public List<Message> GetConversation(string userId1, string userId2)
    {
        if (string.IsNullOrEmpty(userId1) || string.IsNullOrEmpty(userId2)) return new();
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT Id, SenderId, SenderName, SenderColor, SenderAvatarPath, ReceiverId, GroupId, Content, Type, FileName, FilePath, FileSize, CreatedAt, EditedAt, IsDeleted
            FROM Messages
            WHERE IsDeleted = 0 AND ((SenderId=@A AND ReceiverId=@B) OR (SenderId=@B AND ReceiverId=@A))
            ORDER BY CreatedAt
            """;
        cmd.Parameters.AddWithValue("@A", userId1);
        cmd.Parameters.AddWithValue("@B", userId2);
        var list = new List<Message>();
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(ReadMessage(r));
        return list;
    }

    public List<Message> GetGroupMessages(string groupId)
    {
        if (string.IsNullOrEmpty(groupId)) return new();
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT Id, SenderId, SenderName, SenderColor, SenderAvatarPath, ReceiverId, GroupId, Content, Type, FileName, FilePath, FileSize, CreatedAt, EditedAt, IsDeleted
            FROM Messages
            WHERE IsDeleted = 0 AND GroupId = @GroupId
            ORDER BY CreatedAt
            """;
        cmd.Parameters.AddWithValue("@GroupId", groupId);
        var list = new List<Message>();
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(ReadMessage(r));
        return list;
    }

    public Message AddMessage(Message message)
    {
        if (message.Id == Guid.Empty.ToString()) message.Id = Guid.NewGuid().ToString();
        using var conn = Open();
        InsertMessage(conn, message);
        return message;
    }

    public bool EditMessage(string messageId, string userId, string newContent)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE Messages SET Content=@Content, EditedAt=@EditedAt WHERE Id=@Id AND SenderId=@UserId AND Type='Text'";
        cmd.Parameters.AddWithValue("@Content", newContent);
        cmd.Parameters.AddWithValue("@EditedAt", ToDbDate(DateTime.UtcNow));
        cmd.Parameters.AddWithValue("@Id", messageId);
        cmd.Parameters.AddWithValue("@UserId", userId);
        return cmd.ExecuteNonQuery() > 0;
    }

    public bool DeleteMessage(string messageId, string userId)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE Messages SET IsDeleted=1, Content='Mensaje eliminado' WHERE Id=@Id AND SenderId=@UserId";
        cmd.Parameters.AddWithValue("@Id", messageId);
        cmd.Parameters.AddWithValue("@UserId", userId);
        return cmd.ExecuteNonQuery() > 0;
    }

    // ── HELPERS ─────────────────────────────────────────
    public static string? ExtractYoutubeId(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return null;

        if (uri.Host.Contains("youtu.be"))
            return uri.AbsolutePath.Trim('/');

        if (uri.Host.Contains("youtube.com") || uri.Host.Contains("m.youtube.com"))
        {
            var query = System.Web.HttpUtility.ParseQueryString(uri.Query);
            return query["v"] ?? uri.AbsolutePath.Split('/').LastOrDefault(s => !string.IsNullOrEmpty(s));
        }

        return null;
    }
}
