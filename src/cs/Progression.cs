using Godot;
using GDict = Godot.Collections.Dictionary;

namespace SmashCity;

/// 판 밖의 성장 규칙. 경험치와 레벨, 코인, 출발 아이템과 꾸밈의 목록을 assets/progression.json 에서 읽는다.
///
/// 레벨과 꾸밈은 판정 값을 바꾸지 않는다. 판정에 들어가는 것은 출발 아이템 하나뿐이다.
public partial class Progression : RefCounted
{
    public const string DefaultPath = "res://assets/progression.json";

    public GDict data = new();

    /// 파일을 읽는다. GDScript 는 인자를 받는 생성자를 부르지 못해서 new() 뒤에 이것을 부른다.
    public void open(string path)
    {
        Variant parsed = FileAccess.FileExists(path) ? Json.ParseString(FileAccess.GetFileAsString(path)) : default;
        if (parsed.VariantType == Variant.Type.Dictionary) data = parsed.AsGodotDictionary();
        else GD.PushError($"성장 파일을 읽을 수 없다: {path}");
    }

    /// 레벨 n 에서 n+1 로 가는 데 드는 경험치는 level_step × n 이다. 갈수록 조금씩 멀어진다.
    public int level_of(int xp)
    {
        int level = 1;
        int left = xp;
        while (left >= need(level))
        {
            left -= need(level);
            level++;
        }
        return level;
    }

    public int need(int level) => data["level_step"].AsInt32() * level;

    /// 지금 레벨 안에서 쌓은 경험치.
    public int into_level(int xp)
    {
        int left = xp;
        int level = 1;
        while (left >= need(level))
        {
            left -= need(level);
            level++;
        }
        return left;
    }

    /// 한 판이 주는 것. {xp, coins}
    public GDict reward(bool cleared, bool firstClear, int cells)
    {
        GDict x = data["xp"].AsGodotDictionary();
        GDict c = data["coins"].AsGodotDictionary();
        return new GDict
        {
            { "xp", x["play"].AsInt32() + x["per_cell"].AsInt32() * cells + (cleared ? x["clear"].AsInt32() : 0) },
            { "coins", c["play"].AsInt32() + (cleared ? c["clear"].AsInt32() : 0) + (firstClear ? c["first_clear"].AsInt32() : 0) },
        };
    }

    public GDict gear(string id)
    {
        foreach (Variant v in data["gear"].AsGodotArray())
        {
            GDict g = v.AsGodotDictionary();
            if (g["id"].AsString() == id) return g;
        }
        return new GDict();
    }

    /// kind: "bus" 또는 "trail". 없는 id 면 첫 번째(기본)를 돌려준다.
    public GDict cosmetic(string kind, string id)
    {
        var list = data[kind].AsGodotArray();
        foreach (Variant v in list)
        {
            GDict c = v.AsGodotDictionary();
            if (c["id"].AsString() == id) return c;
        }
        return list[0].AsGodotDictionary();
    }
}
