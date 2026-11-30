using Godot;

namespace SmashCity.Ui;

/// 설정 화면에 숨긴 동작. 위쪽 띠를 왼쪽에서 오른쪽으로 끈 다음 오른쪽 위를 빠르게 열 번 두드리면 열린다.
///
/// 화면을 모르는 순수한 계산이다. 누른 자리와 뗀 자리, 시각을 받아 열렸는지만 알려 준다.
public partial class SecretGesture : RefCounted
{
    /// 화면 높이에서 위쪽 띠가 차지하는 몫
    public const float Top = 0.18f;
    /// 끌기는 이 몫보다 왼쪽에서 시작해 Right 보다 오른쪽에서 끝나야 한다
    public const float Left = 0.35f;
    public const float Right = 0.65f;
    /// 두드리는 자리는 이 몫보다 오른쪽이다
    public const float TapZone = 0.6f;
    public const int TapsNeeded = 10;
    /// 두드림 사이가 이보다 길면 처음부터 다시 센다 (초)
    public const double TapGap = 0.6;
    /// 끌고 나서 첫 두드림까지 기다려 주는 시간 (초)
    public const double ArmSeconds = 5.0;
    /// 이보다 많이 움직였으면 두드림이 아니다 (화면 폭의 몫)
    public const float TapMove = 0.06f;

    private Vector2 _down;
    private double _armedUntil = -1.0;
    private int _taps;

    public void Press(Vector2 at) => _down = at;

    /// 손을 뗐다. 숨긴 동작이 다 끝났으면 true.
    public bool Release(Vector2 at, Vector2 size, double now)
    {
        float band = size.Y * Top;
        bool dragged = _down.Y <= band && at.Y <= band * 1.6f && _down.X <= size.X * Left && at.X >= size.X * Right;
        if (dragged)
        {
            _armedUntil = now + ArmSeconds;
            _taps = 0;
            return false;
        }
        bool tapped = _down.DistanceTo(at) <= size.X * TapMove && at.Y <= band && at.X >= size.X * TapZone;
        if (!tapped || now > _armedUntil)
        {
            _armedUntil = -1.0;
            _taps = 0;
            return false;
        }
        _taps++;
        _armedUntil = now + TapGap;
        if (_taps < TapsNeeded) return false;
        _armedUntil = -1.0;
        _taps = 0;
        return true;
    }
}
