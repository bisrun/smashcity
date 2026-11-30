using System;
using Godot;
using GDict = Godot.Collections.Dictionary;

namespace SmashCity;

/// 기기에 딸린 설정. 계정을 따라 옮기지 않는다(docs/17_account_save.md).
public partial class SettingsData : RefCounted
{
    public const string DefaultPath = "user://settings.json";
    public const double DragGainMin = 0.8;
    public const double DragGainMax = 2.0;

    public string Path = DefaultPath;
    /// sound: 소리 크기 0~1, vibrate: 진동, shake: 화면 흔들림, drag_gain: 끄는 민감도(손가락이 움직인 거리의 몇 배)
    public GDict Values = Defaults();

    private static GDict Defaults() => new() { { "sound", 0.8 }, { "vibrate", true }, { "shake", true }, { "drag_gain", 1.25 } };

    /// 파일을 읽는다.
    public void Open(string pPath)
    {
        Path = pPath;
        Values = Defaults();
        if (!FileAccess.FileExists(Path)) return;
        Variant parsed = Json.ParseString(FileAccess.GetFileAsString(Path));
        if (parsed.VariantType != Variant.Type.Dictionary) return;
        GDict saved = parsed.AsGodotDictionary();
        GDict defaults = Defaults();
        // 모르는 항목과 형이 다른 값은 버린다
        foreach (Variant key in defaults.Keys)
            if (saved.ContainsKey(key) && saved[key].VariantType == defaults[key].VariantType) Values[key] = saved[key];
        Values["sound"] = Math.Clamp(Values["sound"].AsDouble(), 0.0, 1.0);
        Values["drag_gain"] = Math.Clamp(Values["drag_gain"].AsDouble(), DragGainMin, DragGainMax);
    }

    public void Put(string key, Variant value)
    {
        Values[key] = value;
        using FileAccess f = FileAccess.Open(Path, FileAccess.ModeFlags.Write);
        if (f == null)
        {
            GD.PushError($"설정을 저장하지 못했다: {Path}");
            return;
        }
        f.StoreString(Json.Stringify(Values, "  "));
    }
}
