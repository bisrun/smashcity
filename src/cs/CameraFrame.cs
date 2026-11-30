using System;

namespace SmashCity;

/// 카메라가 판을 어떻게 담을지의 계산. 화면을 모르는 순수한 계산이다.
///
/// 판은 위에서 비스듬히 내려다본다. 화면 위쪽은 HUD 가, 아래쪽은 엄지를 올려 두는 조작 띠가 차지하고,
/// 판과 강(또는 큰 도로)은 그 사이에 꼭 맞게 들어간다. 패들은 조작 띠 위에 있어서 끄는 손에 가리지 않는다.
/// 판정과는 무관하다. 조작 띠를 바꿔도 공과 벽돌의 거리나 빠르기는 그대로다.
public static class CameraFrame
{
    /// size: 화면 가로에 담기는 폭 (m), targetZ: 화면 가운데가 보는 바닥의 z.
    public readonly record struct Result(float Size, float TargetZ);

    /// width, height: 판의 크기, river: 판 아래 강의 폭, aspect: 화면의 세로/가로 비,
    /// hudShare, thumbShare: 화면 높이에서 HUD 와 조작 띠가 차지하는 몫, elevation: 내려다보는 각도(라디안).
    public static Result Compute(float width, float height, float river, float aspect, float hudShare, float thumbShare, float elevation)
    {
        float sin = MathF.Sin(elevation);
        // 판과 강을 화면에 세운 길이. 이것이 HUD 와 조작 띠를 뺀 자리에 들어가야 한다.
        float boardV = (height + river) * sin;
        float needV = boardV / (1.0f - hudShare - thumbShare);
        float size = Math.Max(width + 24.0f, needV / aspect);
        float visibleV = size * aspect;
        // 강의 아래 끝이 화면 아래에서 조작 띠만큼 올라온 자리에 오게 한다
        float bottomZ = height / 2.0f + river;
        float targetZ = bottomZ - (0.5f - thumbShare) * visibleV / sin;
        return new Result(size, targetZ);
    }
}
