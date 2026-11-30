using System;
using Godot;
using GArray = Godot.Collections.Array;
using GDict = Godot.Collections.Dictionary;

namespace SmashCity;

/// 기기에 남기는 기록. 스테이지별 점수 순위, 클리어한 스테이지, 계정 종류, 캐릭터를 담는다.
///
/// 순위는 이 기기 안에서만 매긴다. 다른 사람과 겨루는 온라인 순위는 서버가 있어야 하며 아직 없다.
/// 이름이 소문자인 것은 아직 GDScript 로 남은 화면이 이 이름으로 부르기 때문이다. 화면을 옮긴 뒤 C# 식 이름으로 바꾼다.
public partial class SaveData : RefCounted
{
    public const string DefaultPath = "user://save.json";
    /// 스테이지마다 남겨 두는 기록의 수
    public const int Keep = 20;
    public const int NameMax = 10;

    public string path = DefaultPath;
    /// 스테이지 ID → 기록 목록. 점수가 높은 순서다. 각 기록: {score, cleared, seconds, at}
    public GDict scores = new();
    /// 클리어한 스테이지 ID들
    public Godot.Collections.Array<string> cleared = new();
    /// 누구의 기록인가. "" 이면 아직 로그인 화면을 지나지 않았다. 지금은 "guest" 뿐이다.
    /// TODO: 구글 계정(Google Play 게임 서비스) 연결. docs/17_account_save.md
    public string account = "";
    /// 캐릭터. name: 이름, face: 얼굴 번호, xp: 경험치, coins: 코인, bus/trail: 고른 꾸밈,
    /// gear: 출발 아이템 ID → 가진 수, stats: 누적 기록 {games, clears, cells, best_combo, seconds}
    public GDict profile = Defaults();

    private static GDict Defaults() => new()
    {
        { "name", "" }, { "face", 0 }, { "xp", 0 }, { "coins", 0 }, { "bus", "blue" }, { "trail", "none" },
        { "gear", new GDict() }, { "stats", new GDict() },
    };

    /// 파일을 읽는다. GDScript 는 인자를 받는 생성자를 부르지 못해서 new() 뒤에 이것을 부른다.
    public void open(string pPath)
    {
        path = pPath;
        load_file();
    }

    public void load_file()
    {
        scores = new GDict();
        cleared = new Godot.Collections.Array<string>();
        account = "";
        profile = Defaults();
        if (!FileAccess.FileExists(path)) return;
        Variant parsed = Json.ParseString(FileAccess.GetFileAsString(path));
        if (parsed.VariantType != Variant.Type.Dictionary) return;
        GDict d = parsed.AsGodotDictionary();
        if (d.ContainsKey("scores") && d["scores"].VariantType == Variant.Type.Dictionary) scores = d["scores"].AsGodotDictionary();
        if (d.ContainsKey("cleared") && d["cleared"].VariantType == Variant.Type.Array)
            foreach (Variant id in d["cleared"].AsGodotArray()) cleared.Add(id.AsString());
        if (d.ContainsKey("account")) account = d["account"].AsString();
        if (!d.ContainsKey("profile") || d["profile"].VariantType != Variant.Type.Dictionary) return;
        GDict saved = d["profile"].AsGodotDictionary();
        GDict defaults = Defaults();
        foreach (Variant key in defaults.Keys)
        {
            if (!saved.ContainsKey(key)) continue;
            Variant.Type want = defaults[key].VariantType;
            Variant.Type got = saved[key].VariantType;
            if (got == want) profile[key] = saved[key];
            else if (want == Variant.Type.Int && got == Variant.Type.Float) profile[key] = saved[key].AsInt32(); // JSON 은 정수를 실수로 돌려준다
        }
    }

    public void save_file()
    {
        using FileAccess f = FileAccess.Open(path, FileAccess.ModeFlags.Write);
        if (f == null)
        {
            GD.PushError($"기록을 저장하지 못했다: {path}");
            return;
        }
        f.StoreString(Json.Stringify(new GDict { { "scores", scores }, { "cleared", cleared }, { "account", account }, { "profile", profile } }, "  "));
    }

    public void set_account(string kind)
    {
        account = kind;
        save_file();
    }

    public string display_name()
    {
        string name = profile["name"].AsString();
        return name != "" ? name : "CAPTAIN";
    }

    public void set_name(string text)
    {
        string trimmed = text.Trim();
        profile["name"] = trimmed.Length > NameMax ? trimmed[..NameMax] : trimmed;
        save_file();
    }

    public void pick(string key, Variant value)
    {
        profile[key] = value;
        save_file();
    }

    public int gear_count(string id)
    {
        GDict gear = profile["gear"].AsGodotDictionary();
        return gear.ContainsKey(id) ? gear[id].AsInt32() : 0;
    }

    /// 코인으로 출발 아이템을 산다. 코인이 모자라면 false.
    public bool buy_gear(string id, int price)
    {
        if (profile["coins"].AsInt32() < price) return false;
        profile["coins"] = profile["coins"].AsInt32() - price;
        profile["gear"].AsGodotDictionary()[id] = gear_count(id) + 1;
        save_file();
        return true;
    }

    /// 출발 아이템을 하나 쓴다. 없으면 false.
    public bool use_gear(string id)
    {
        if (gear_count(id) <= 0) return false;
        profile["gear"].AsGodotDictionary()[id] = gear_count(id) - 1;
        save_file();
        return true;
    }

    /// 한 판에서 얻은 경험치와 코인, 누적 기록을 더한다.
    public void add_progress(int xp, int coins, bool wasCleared, int cells, int combo, int seconds)
    {
        profile["xp"] = profile["xp"].AsInt32() + xp;
        profile["coins"] = profile["coins"].AsInt32() + coins;
        GDict s = profile["stats"].AsGodotDictionary();
        s["games"] = Stat(s, "games") + 1;
        s["clears"] = Stat(s, "clears") + (wasCleared ? 1 : 0);
        s["cells"] = Stat(s, "cells") + cells;
        s["best_combo"] = Math.Max(Stat(s, "best_combo"), combo);
        s["seconds"] = Stat(s, "seconds") + seconds;
        save_file();
    }

    private static int Stat(GDict stats, string key) => stats.ContainsKey(key) ? stats[key].AsInt32() : 0;

    public int add_result(string stageId, int score, bool wasCleared, int seconds, string at) => add_result(stageId, score, wasCleared, seconds, at, "");

    /// 한 판의 결과를 남기고 그 판의 순위(1부터)를 돌려준다. 남겨 두는 수 밖으로 밀려났으면 0.
    /// gear 는 그 판에 쓴 출발 아이템이다. 쓴 판의 기록에는 표시가 남는다.
    public int add_result(string stageId, int score, bool wasCleared, int seconds, string at, string gear)
    {
        GArray list = scores.ContainsKey(stageId) ? scores[stageId].AsGodotArray() : new GArray();
        var entry = new GDict { { "score", score }, { "cleared", wasCleared }, { "seconds", seconds }, { "at", at } };
        if (gear != "") entry["gear"] = gear;
        int rank = insert(list, entry, Keep);
        scores[stageId] = list;
        if (wasCleared && !cleared.Contains(stageId)) cleared.Add(stageId);
        save_file();
        return rank;
    }

    /// 그 스테이지의 위에서부터 count 개의 기록.
    public GArray top(string stageId, int count)
    {
        GArray list = scores.ContainsKey(stageId) ? scores[stageId].AsGodotArray() : new GArray();
        // GDScript 의 slice 와 달리 C# 의 Slice 는 범위를 벗어나면 예외를 낸다. 있는 만큼만 담는다.
        var top = new GArray();
        for (int i = 0; i < Math.Min(count, list.Count); i++) top.Add(list[i]);
        return top;
    }

    public int best(string stageId)
    {
        if (!scores.ContainsKey(stageId)) return 0;
        GArray list = scores[stageId].AsGodotArray();
        return list.Count > 0 ? list[0].AsGodotDictionary()["score"].AsInt32() : 0;
    }

    /// 점수가 높은 순서를 지키며 기록을 끼워 넣는다. 같은 점수면 먼저 낸 기록이 위다.
    /// 끼워 넣은 자리의 순위(1부터)를 돌려준다. limit 밖으로 밀려났으면 0.
    public int insert(GArray list, GDict entry, int limit)
    {
        int at = list.Count;
        int score = entry["score"].AsInt32();
        for (int i = 0; i < list.Count; i++)
        {
            if (score > list[i].AsGodotDictionary()["score"].AsInt32())
            {
                at = i;
                break;
            }
        }
        list.Insert(at, entry);
        while (list.Count > limit) list.RemoveAt(list.Count - 1);
        return at < limit ? at + 1 : 0;
    }
}
