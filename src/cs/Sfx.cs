using System;
using System.Collections.Generic;
using Godot;
using GDict = Godot.Collections.Dictionary;

namespace SmashCity;

/// 효과음. 녹음한 파일을 쓰지 않고, 시작할 때 짧은 소리를 계산해서 만든다.
///
/// 장난감 같은 귀여운 소리를 낸다. 둥근 음색의 짧은 음을 미끄러지게 하거나 두세 개 이어 붙인 것이 전부다.
/// 건물을 연달아 부술수록 음이 한 계단씩 올라간다.
public partial class Sfx : Node
{
    private const int Rate = 22050;
    private const int Voices = 12;
    /// 같은 소리가 겹쳐 시끄러워지지 않게, 이 시간 안에는 같은 소리를 다시 내지 않는다 (초)
    private const double MinGap = 0.045;
    /// 콤보에 따라 올라가는 음계. 다섯 음 음계라 어떻게 이어져도 어울린다.
    private static readonly float[] Scale = { 1.0f, 1.122f, 1.26f, 1.498f, 1.682f, 2.0f, 2.245f, 2.52f, 2.997f, 3.364f };

    private Dictionary<string, AudioStreamWav> _streams = new();
    private readonly List<AudioStreamPlayer> _players = new();
    private int _next;
    private readonly Dictionary<string, double> _last = new();
    private double _time;

    public override void _Ready()
    {
        for (int i = 0; i < Voices; i++)
        {
            var p = new AudioStreamPlayer();
            AddChild(p);
            _players.Add(p);
        }
        _streams = Build();
    }

    public override void _Process(double delta) => _time += delta;

    public void Play(string sound) => Play(sound, 0, 0.0f);

    public void Play(string sound, int step) => Play(sound, step, 0.0f);

    /// sound 의 소리를 낸다. step 을 주면 음계에서 그만큼 올린 음으로 낸다.
    public void Play(string sound, int step, float volumeDb)
    {
        if (!_streams.TryGetValue(sound, out AudioStreamWav stream)) return;
        if (_last.TryGetValue(sound, out double last) && _time - last < MinGap) return;
        _last[sound] = _time;
        AudioStreamPlayer p = _players[_next];
        _next = (_next + 1) % _players.Count;
        p.Stream = stream;
        p.PitchScale = Scale[Math.Clamp(step, 0, Scale.Length - 1)];
        p.VolumeDb = volumeDb;
        p.Play();
    }

    /// 모든 효과음을 만들어 돌려준다. 이름 → AudioStreamWAV. 테스트가 읽는다.
    public static GDict BuildAll()
    {
        var d = new GDict();
        foreach (var (name, wav) in Build()) d[name] = wav;
        return d;
    }

    private static Dictionary<string, AudioStreamWav> Build() => new()
    {
        // 건물이 맞음: 물방울이 떨어지는 맑은 소리. 공이 튕기는 세 소리(건물, 패들, 벽)는 모두 물방울이다.
        ["hit"] = Wav(Drop(880, 0.24, 0.5)),
        // 건물이 부서짐: 뽁 하고 올라가는 소리
        ["pop"] = Wav(Mix(Tone(440, 880, 0.11, 0.6), Noise(0.05, 0.18))),
        // 패들에 맞음: 조금 낮고 굵은 물방울
        ["paddle"] = Wav(Drop(523, 0.28, 0.6)),
        // 벽에 맞음: 높고 가벼운 물방울
        ["wall"] = Wav(Drop(1320, 0.16, 0.34)),
        // 물에 빠짐: 퐁당
        ["splash"] = Wav(Mix(Tone(520, 150, 0.22, 0.5), Noise(0.16, 0.22))),
        // 물에서 나옴: 뿅
        ["emerge"] = Wav(Tone(260, 780, 0.16, 0.55)),
        // 좋은 아이템: 딩동
        ["item"] = Wav(Chain(Tone(784, 784, 0.08, 0.5), Tone(1175, 1175, 0.14, 0.5))),
        // 나쁜 아이템: 뚜웅
        ["bad"] = Wav(Chain(Tone(330, 300, 0.1, 0.5), Tone(220, 160, 0.2, 0.5))),
        // 공을 다 놓침: 내려가는 세 음
        ["miss"] = Wav(Chain(Tone(523, 523, 0.11, 0.5), Tone(392, 392, 0.11, 0.5), Tone(262, 220, 0.26, 0.5))),
        // 클리어: 올라가는 네 음
        ["clear"] = Wav(Chain(Tone(523, 523, 0.1, 0.5), Tone(659, 659, 0.1, 0.5), Tone(784, 784, 0.1, 0.5), Tone(1047, 1047, 0.34, 0.55))),
        // 게임 오버: 느리게 내려가는 소리
        ["over"] = Wav(Chain(Tone(392, 392, 0.18, 0.5), Tone(330, 330, 0.18, 0.5), Tone(262, 196, 0.5, 0.5))),
        // 피버, 빨라짐, 러시: 휘익 올라가는 소리
        ["fever"] = Wav(Chain(Tone(523, 1047, 0.16, 0.5), Tone(1047, 1568, 0.2, 0.5))),
        ["speed"] = Wav(Chain(Tone(660, 660, 0.06, 0.45), Tone(880, 880, 0.06, 0.45), Tone(1100, 1100, 0.1, 0.45))),
        // 번개: 찌직
        ["bolt"] = Wav(Mix(Noise(0.14, 0.5), Tone(1800, 200, 0.14, 0.4))),
        // 덤 공이 사라짐: 작게 스르륵
        ["fade"] = Wav(Tone(900, 500, 0.09, 0.25)),
        // 단추를 누름
        ["tap"] = Wav(Tone(600, 900, 0.06, 0.45)),
    };

    /// 높이가 from 에서 to 로 미끄러지는 둥근 음. 처음에 톡 치고 서서히 줄어든다.
    private static float[] Tone(double from, double to, double seconds, double volume)
    {
        int n = (int)(seconds * Rate);
        var samples = new float[n];
        double phase = 0.0;
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / n;
            double freq = from + (to - from) * t;
            phase += Math.Tau * freq / Rate;
            // 사인에 배음을 조금 섞어 장난감 실로폰 같은 소리를 낸다
            double wave = Math.Sin(phase) * 0.8 + Math.Sin(phase * 2.0) * 0.15 + Math.Sin(phase * 3.0) * 0.05;
            double attack = Math.Min(1.0, i / (0.004 * Rate));
            double decay = Math.Pow(1.0 - t, 1.6);
            samples[i] = (float)(wave * attack * decay * volume);
        }
        return samples;
    }

    /// 물방울 소리. 배음이 거의 없는 맑은 음이 처음에 살짝 솟았다가 길게 울리며 사라지고, 작은 메아리가 한 번 따라온다.
    /// freq 는 울리는 음의 높이다. 전의 실로폰 같은 소리가 기계음처럼 들린다고 해서 바꿨다(2026-12-01).
    private static float[] Drop(double freq, double seconds, double volume)
    {
        int n = (int)(seconds * Rate);
        var dry = new float[n];
        double phase = 0.0;
        for (int i = 0; i < n; i++)
        {
            double time = (double)i / Rate;
            // 물방울은 음이 아래에서 위로 빠르게 솟는다
            double f = freq * (1.0 - 0.38 * Math.Exp(-time / 0.011));
            phase += Math.Tau * f / Rate;
            double wave = Math.Sin(phase) + Math.Sin(phase * 2.0) * 0.06 * Math.Exp(-time / 0.02);
            double attack = Math.Min(1.0, i / (0.002 * Rate));
            double ring = Math.Exp(-time / (seconds * 0.22));
            double tail = Math.Min(1.0, (n - i) / (0.01 * Rate));
            dry[i] = (float)(wave * attack * ring * tail * volume);
        }
        // 메아리: 조금 뒤에 작게 한 번 더
        int delay = (int)(0.055 * Rate);
        var wet = new float[n + delay];
        for (int i = 0; i < n; i++)
        {
            wet[i] += dry[i];
            wet[i + delay] += dry[i] * 0.22f;
        }
        return wet;
    }

    /// 짧은 잡음. 물 튀는 소리나 부서지는 소리에 섞는다. 늘 같은 소리가 나도록 정해진 난수를 쓴다.
    private static float[] Noise(double seconds, double volume)
    {
        int n = (int)(seconds * Rate);
        var samples = new float[n];
        var rng = new RandomNumberGenerator { Seed = 7 };
        double smooth = 0.0;
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / n;
            smooth += (rng.RandfRange(-1.0f, 1.0f) - smooth) * 0.35;
            samples[i] = (float)(smooth * Math.Pow(1.0 - t, 2.0) * volume);
        }
        return samples;
    }

    /// 소리들을 겹친다.
    private static float[] Mix(params float[][] parts)
    {
        int n = 0;
        foreach (float[] p in parts) n = Math.Max(n, p.Length);
        var mixed = new float[n];
        foreach (float[] p in parts)
            for (int i = 0; i < p.Length; i++) mixed[i] += p[i];
        return mixed;
    }

    /// 소리들을 차례로 잇는다.
    private static float[] Chain(params float[][] parts)
    {
        var joined = new List<float>();
        foreach (float[] p in parts) joined.AddRange(p);
        return joined.ToArray();
    }

    private static AudioStreamWav Wav(float[] samples)
    {
        var bytes = new byte[samples.Length * 2];
        for (int i = 0; i < samples.Length; i++)
        {
            short v = (short)(Math.Clamp(samples[i], -1.0f, 1.0f) * 32000.0f);
            bytes[i * 2] = (byte)(v & 0xFF);
            bytes[i * 2 + 1] = (byte)((v >> 8) & 0xFF);
        }
        return new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = Rate, Stereo = false, Data = bytes };
    }
}
