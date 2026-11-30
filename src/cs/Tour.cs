using Godot;
using GArray = Godot.Collections.Array;
using GDict = Godot.Collections.Dictionary;

namespace SmashCity;

/// 지역과 스테이지를 오가는 규칙. 어느 지역이 열려 있고, 어디로 들어가며, 한 판이 끝나면 어디로 가는지를 정한다.
///
/// 스테이지는 순서대로 하나씩 깬다(docs/09_progression_meta.md). 깬 스테이지와 깬 지역은 언제든 다시 할 수 있다.
/// 화면을 모르는 순수한 계산이다. cities 는 stages.json 의 cities, cleared 는 클리어한 스테이지 ID들이다.
public static class Tour
{
    private static GArray Stages(GArray cities, int region) => cities[region].AsGodotDictionary()["stages"].AsGodotArray();

    private static string Id(Variant stage) => stage.AsGodotDictionary()["id"].AsString();

    private static bool Ready(Variant stage) => stage.AsGodotDictionary()["ready"].AsBool();

    /// 그 지역의 만들어진 스테이지를 모두 깼는지.
    public static bool IsComplete(GArray cities, Godot.Collections.Array<string> cleared, int region)
    {
        int total = 0;
        foreach (Variant s in Stages(cities, region))
        {
            if (!Ready(s)) continue;
            total++;
            if (!cleared.Contains(Id(s))) return false;
        }
        return total > 0;
    }

    /// 그 지역에 들어갈 수 있는지. 첫 지역은 늘 열려 있고, 나머지는 앞 지역을 다 깨야 열린다.
    public static bool IsOpen(GArray cities, Godot.Collections.Array<string> cleared, int region)
    {
        for (int r = 0; r < region; r++)
            if (!IsComplete(cities, cleared, r)) return false;
        return region >= 0 && region < cities.Count;
    }

    /// 그 지역에 들어가면 서는 스테이지. 아직 못 깬 첫 스테이지이고, 다 깼으면 첫 스테이지다. 만들어진 것이 없으면 "".
    public static string EntryStage(GArray cities, Godot.Collections.Array<string> cleared, int region)
    {
        string first = "";
        foreach (Variant s in Stages(cities, region))
        {
            if (!Ready(s)) continue;
            if (first == "") first = Id(s);
            if (!cleared.Contains(Id(s))) return Id(s);
        }
        return first;
    }

    /// 그 스테이지를 할 수 있는지. 깬 스테이지와, 열린 지역에서 아직 못 깬 첫 스테이지만 할 수 있다.
    public static bool CanPlay(GArray cities, Godot.Collections.Array<string> cleared, string stageId)
    {
        if (cleared.Contains(stageId)) return true;
        for (int r = 0; r < cities.Count; r++)
            if (IsOpen(cities, cleared, r) && !IsComplete(cities, cleared, r)) return EntryStage(cities, cleared, r) == stageId;
        return false;
    }

    /// 한 판이 끝난 뒤 스테이지 지도에 설 스테이지. "" 이면 진행에 따라 고른다(아직 못 깬 첫 스테이지).
    ///
    /// 처음 하는 스테이지였으면 진행을 따른다. 이미 깬 스테이지를 다시 한 것이면 그 지역에 머문다.
    /// 다시 해서 깼으면 같은 지역의 다음 스테이지로, 못 깼거나 마지막이었으면 그 스테이지에 선다.
    /// clearedBefore 는 이 판의 결과를 넣기 전의 목록이다.
    public static string StageAfter(GArray cities, Godot.Collections.Array<string> clearedBefore, string stageId, bool won)
    {
        if (!clearedBefore.Contains(stageId)) return "";
        if (!won) return stageId;
        for (int r = 0; r < cities.Count; r++)
        {
            GArray stages = Stages(cities, r);
            for (int i = 0; i < stages.Count; i++)
            {
                if (Id(stages[i]) != stageId) continue;
                for (int k = i + 1; k < stages.Count; k++)
                    if (Ready(stages[k])) return CanPlay(cities, clearedBefore, Id(stages[k])) ? Id(stages[k]) : stageId;
                return stageId;
            }
        }
        return stageId;
    }
}
