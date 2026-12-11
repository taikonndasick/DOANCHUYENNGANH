using System.Security.Claims;
using System.Text.Json;

namespace QuanLyKTX.Services;

public sealed record AssistantTurn(string Question, string Answer, string Source, string Mode, string? GuideKey = null);
public sealed class AssistantPage
{
    public string Owner { get; set; } = "";
    public string LastTopic { get; set; } = "";
    public List<AssistantTurn> Turns { get; set; } = [];
    public string Status { get; set; } = "";
}

public static class AssistantConversation
{
    private const string Key = "DormAssistant.Context.v1";
    public static AssistantPage Read(ISession session, ClaimsPrincipal user, string status)
    {
        var owner = user.FindFirstValue(ClaimTypes.NameIdentifier) + ":" +
            string.Join(",", user.FindAll(ClaimTypes.Role).Select(x => x.Value).Order());
        AssistantPage? page = null;
        try { var data = session.GetString(Key); if (data != null) page = JsonSerializer.Deserialize<AssistantPage>(data); }
        catch (JsonException) { session.Remove(Key); }
        if (page?.Owner != owner) page = new AssistantPage { Owner = owner };
        page.Status = status;
        return page;
    }
    public static void Save(ISession session, AssistantPage page)
    {
        page.Turns = page.Turns.TakeLast(6).ToList();
        session.SetString(Key, JsonSerializer.Serialize(page));
    }
    public static void Clear(ISession session) => session.Remove(Key);
}
