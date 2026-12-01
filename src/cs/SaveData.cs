using System;
using Godot;
using GArray = Godot.Collections.Array;
using GDict = Godot.Collections.Dictionary;

namespace SmashCity;

/// 기기에 남기는 기록. 스테이지별 점수 순위, 클리어한 스테이지, 계정 종류, 캐릭터를 담는다.
///
/// 순위는 이 기기 안에서만 매긴다. 다른 사람과 겨루는 온라인 순위는 서버가 있어야 하며 아직 없다.
public partial class SaveData : RefCounted
{
    public const string DefaultPath = "user://save.json";
    /// 스테이지마다 남겨 두는 기록의 수
    public const int Keep = 20;
    public const int NameMax = 10;

    public string Path = DefaultPath;
    /// 스테이지 ID → 기록 목록. 점수가 높은 순서다. 각 기록: {score, Cleared, seconds, at}
    public GDict Scores = new();
    /// 클리어한 스테이지 ID들
    public Godot.Collections.Array<string> Cleared = new();
    /// 누구의 기록인가. "" 이면 아직 로그인 화면을 지나지 않았다. 지금은 "guest" 뿐이다.
    /// TODO: 구글 계정(Google Play 게임 서비스) 연결. docs/17_account_save.md
    public string Account = "";
    /// 구글 계정의 고유 번호. 게스트나 로그아웃 상태면 "". 이메일이 아니다.
    public string AccountId = "";
    /// 캐릭터. name: 이름, face: 얼굴 번호, xp: 경험치, coins: 코인, bus/trail: 고른 꾸밈,
    /// gear: 출발 아이템 ID → 가진 수, stats: 누적 기록 {games, clears, cells, best_combo, seconds}
    public GDict Profile = Defaults();

    private static GDict Defaults() => new()
    {
        { "name", "" }, { "face", 0 }, { "xp", 0 }, { "coins", 0 }, { "bus", "blue" }, { "trail", "none" },
        { "gear", new GDict() }, { "stats", new GDict() },
    };

    /// 파일을 읽는다.
    public void Open(string pPath)
    {
        Path = pPath;
        LoadFile();
    }

    public void LoadFile()
    {
        Scores = new GDict();
        Cleared = new Godot.Collections.Array<string>();
        Account = "";
        AccountId = "";
        Profile = Defaults();
        if (!FileAccess.FileExists(Path)) return;
        Variant parsed = Json.ParseString(FileAccess.GetFileAsString(Path));
        if (parsed.VariantType != Variant.Type.Dictionary) return;
        GDict d = parsed.AsGodotDictionary();
        if (d.ContainsKey("scores") && d["scores"].VariantType == Variant.Type.Dictionary) Scores = d["scores"].AsGodotDictionary();
        if (d.ContainsKey("cleared") && d["cleared"].VariantType == Variant.Type.Array)
            foreach (Variant id in d["cleared"].AsGodotArray()) Cleared.Add(id.AsString());
        if (d.ContainsKey("account")) Account = d["account"].AsString();
        if (d.ContainsKey("account_id")) AccountId = d["account_id"].AsString();
        if (!d.ContainsKey("profile") || d["profile"].VariantType != Variant.Type.Dictionary) return;
        GDict saved = d["profile"].AsGodotDictionary();
        GDict defaults = Defaults();
        foreach (Variant key in defaults.Keys)
        {
            if (!saved.ContainsKey(key)) continue;
            Variant.Type want = defaults[key].VariantType;
            Variant.Type got = saved[key].VariantType;
            if (got == want) Profile[key] = saved[key];
            else if (want == Variant.Type.Int && got == Variant.Type.Float) Profile[key] = saved[key].AsInt32(); // JSON 은 정수를 실수로 돌려준다
        }
    }

    public void SaveFile()
    {
        using FileAccess f = FileAccess.Open(Path, FileAccess.ModeFlags.Write);
        if (f == null)
        {
            GD.PushError($"기록을 저장하지 못했다: {Path}");
            return;
        }
        f.StoreString(Json.Stringify(new GDict { { "scores", Scores }, { "cleared", Cleared }, { "account", Account }, { "account_id", AccountId }, { "profile", Profile } }, "  "));
    }

    public void SetAccount(string kind) => SetAccount(kind, "");

    /// kind: "guest", "google", 로그아웃이면 "". id: 구글 계정의 고유 번호(게스트는 "").
    public void SetAccount(string kind, string id)
    {
        Account = kind;
        AccountId = id;
        SaveFile();
    }

    public string DisplayName()
    {
        string name = Profile["name"].AsString();
        return name != "" ? name : "CAPTAIN";
    }

    public void SetName(string text)
    {
        string trimmed = text.Trim();
        Profile["name"] = trimmed.Length > NameMax ? trimmed[..NameMax] : trimmed;
        SaveFile();
    }

    public void Pick(string key, Variant value)
    {
        Profile[key] = value;
        SaveFile();
    }

    public int GearCount(string id)
    {
        GDict gear = Profile["gear"].AsGodotDictionary();
        return gear.ContainsKey(id) ? gear[id].AsInt32() : 0;
    }

    /// 코인으로 출발 아이템을 산다. 코인이 모자라면 false.
    public bool BuyGear(string id, int price)
    {
        if (Profile["coins"].AsInt32() < price) return false;
        Profile["coins"] = Profile["coins"].AsInt32() - price;
        Profile["gear"].AsGodotDictionary()[id] = GearCount(id) + 1;
        SaveFile();
        return true;
    }

    /// 출발 아이템을 하나 쓴다. 없으면 false.
    public bool UseGear(string id)
    {
        if (GearCount(id) <= 0) return false;
        Profile["gear"].AsGodotDictionary()[id] = GearCount(id) - 1;
        SaveFile();
        return true;
    }

    /// 한 판에서 얻은 경험치와 코인, 누적 기록을 더한다.
    public void AddProgress(int xp, int coins, bool wasCleared, int cells, int combo, int seconds)
    {
        Profile["xp"] = Profile["xp"].AsInt32() + xp;
        Profile["coins"] = Profile["coins"].AsInt32() + coins;
        GDict s = Profile["stats"].AsGodotDictionary();
        s["games"] = Stat(s, "games") + 1;
        s["clears"] = Stat(s, "clears") + (wasCleared ? 1 : 0);
        s["cells"] = Stat(s, "cells") + cells;
        s["best_combo"] = Math.Max(Stat(s, "best_combo"), combo);
        s["seconds"] = Stat(s, "seconds") + seconds;
        SaveFile();
    }

    private static int Stat(GDict stats, string key) => stats.ContainsKey(key) ? stats[key].AsInt32() : 0;

    public int AddResult(string stageId, int score, bool wasCleared, int seconds, string at) => AddResult(stageId, score, wasCleared, seconds, at, "");

    /// 한 판의 결과를 남기고 그 판의 순위(1부터)를 돌려준다. 남겨 두는 수 밖으로 밀려났으면 0.
    /// gear 는 그 판에 쓴 출발 아이템이다. 쓴 판의 기록에는 표시가 남는다.
    public int AddResult(string stageId, int score, bool wasCleared, int seconds, string at, string gear)
    {
        GArray list = Scores.ContainsKey(stageId) ? Scores[stageId].AsGodotArray() : new GArray();
        var entry = new GDict { { "score", score }, { "cleared", wasCleared }, { "seconds", seconds }, { "at", at } };
        if (gear != "") entry["gear"] = gear;
        int rank = Insert(list, entry, Keep);
        Scores[stageId] = list;
        if (wasCleared && !Cleared.Contains(stageId)) Cleared.Add(stageId);
        SaveFile();
        return rank;
    }

    /// 그 스테이지의 위에서부터 count 개의 기록.
    public GArray Top(string stageId, int count)
    {
        GArray list = Scores.ContainsKey(stageId) ? Scores[stageId].AsGodotArray() : new GArray();
        // Godot 배열의 Slice 는 범위를 벗어나면 예외를 낸다. 있는 만큼만 담는다.
        var first = new GArray();
        for (int i = 0; i < Math.Min(count, list.Count); i++) first.Add(list[i]);
        return first;
    }

    public int Best(string stageId)
    {
        if (!Scores.ContainsKey(stageId)) return 0;
        GArray list = Scores[stageId].AsGodotArray();
        return list.Count > 0 ? list[0].AsGodotDictionary()["score"].AsInt32() : 0;
    }

    /// 점수가 높은 순서를 지키며 기록을 끼워 넣는다. 같은 점수면 먼저 낸 기록이 위다.
    /// 끼워 넣은 자리의 순위(1부터)를 돌려준다. limit 밖으로 밀려났으면 0.
    public int Insert(GArray list, GDict entry, int limit)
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
