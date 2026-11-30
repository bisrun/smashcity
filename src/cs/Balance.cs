using Godot;
using GDict = Godot.Collections.Dictionary;

namespace SmashCity;

/// 밸런스 값 파일(assets/balance.json)을 읽는다.
///
/// 속도, 폭, 점수 같은 숫자는 코드에 쓰지 않고 이 파일에 둔다.
/// GDScript 쪽은 아직 src/data/balance.gd 를 쓴다. 화면을 옮긴 뒤 그 파일을 지운다.
public static class Balance
{
    public const string DefaultPath = "res://assets/balance.json";

    /// 기본 값 위에 스테이지의 값을 덮어쓴 것을 돌려준다. 스테이지의 값은 design.json 의 "balance" 에 있다.
    /// 난이도는 이 값들로 정한다(docs/07_stage_leveling.md).
    public static GDict Merged(GDict baseCfg, GDict design)
    {
        GDict merged = baseCfg.Duplicate(true);
        if (!design.ContainsKey("balance")) return merged;
        GDict over = design["balance"].AsGodotDictionary();
        foreach (Variant key in over.Keys) merged[key] = over[key];
        return merged;
    }

    public static GDict Load(string path = DefaultPath)
    {
        if (!FileAccess.FileExists(path))
        {
            GD.PushError($"밸런스 파일이 없다: {path}");
            return new GDict();
        }
        Variant parsed = Json.ParseString(FileAccess.GetFileAsString(path));
        if (parsed.VariantType != Variant.Type.Dictionary)
        {
            GD.PushError($"밸런스 파일을 읽을 수 없다: {path}");
            return new GDict();
        }
        return parsed.AsGodotDictionary();
    }
}
