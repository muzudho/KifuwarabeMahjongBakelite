using System.Text;
using System.Text.Json;
using Bakelite;

Console.InputEncoding = Console.OutputEncoding = new UTF8Encoding(false);
if (args is ["--self-test"]) { Checks.Run(); return; }
var json = new JsonSerializerOptions(JsonSerializerDefaults.Web);
var options = JsonSerializer.Serialize(new { schemaVersion = 1, id = "bakelite-options", fields = new object[]
{
    new { id = "RandomOnly", label = "ランダム選択（和了優先）", type = "boolean", defaultValue = "false" },
    new { id = "Seed", label = "乱数種", type = "integer", minimum = -1, maximum = int.MaxValue, defaultValue = "-1" }
}});
string[] commands = ["name","version","protocol_version","known_command","list_commands","get_options","setoption","clear_board","genmove","quit"];
bool randomOnly = false;
Random rng = new();
while (Console.ReadLine() is { } line)
{
    if (string.IsNullOrWhiteSpace(line)) continue;
    var tokens = line.Split(' ', 2);
    try
    {
        string result = tokens switch
        {
            ["name"] => "KifuwarabeMahjongBakelite",
            ["version"] => "0.3.1",
            ["protocol_version"] => "mahjong-gtp-v1",
            ["known_command", var key] => key == "mahjong-gtp-v1" || commands.Contains(key) ? "true" : "false",
            ["list_commands"] => string.Join('\n', commands),
            ["get_options"] => options,
            ["setoption", var setting] => Set(setting),
            ["clear_board"] or ["quit"] => "",
            ["genmove", var body] => JsonSerializer.Serialize(Strategy.Choose(
                JsonSerializer.Deserialize<View>(body, json) ?? throw new FormatException(), rng, randomOnly), json),
            _ => throw new ArgumentException()
        };
        Console.WriteLine($"= {result}\n");
        if (tokens[0] == "quit") break;
    }
    catch (Exception)
    {
        Console.WriteLine("? Invalid command or observation\n");
    }
}

string Set(string setting)
{
    switch (setting.Split(' '))
    {
        case ["RandomOnly", var s] when bool.TryParse(s, out bool on): randomOnly = on; break;
        case ["Seed", var n] when int.TryParse(n, out int seed) && seed >= -1:
            rng = seed == -1 ? new() : new(seed); break;
        default: throw new ArgumentException();
    }
    return "";
}
