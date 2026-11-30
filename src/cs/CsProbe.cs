using Godot;

namespace SmashCity;

/// C# 빌드가 PC와 폰에서 도는지 확인하는 임시 스크립트. 이식이 끝나면 지운다.
public partial class CsProbe : RefCounted
{
    public string Hello() => $"C# {System.Environment.Version} on {OS.GetName()}";

    /// 순수 계산의 속도를 GDScript 와 견준다.
    public long Spin(int n)
    {
        long sum = 0;
        for (int i = 0; i < n; i++)
            sum += (i * 7 + 3) % 11;
        return sum;
    }
}
