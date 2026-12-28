namespace MusicPlayer.Playback;

/// <summary>소리를 내는 곳. 공유 모드(<see cref="SharedOutput"/>)와 독점 모드(<see cref="ExclusiveOutput"/>)가 있다.</summary>
internal interface IOutput : IDisposable
{
    /// <summary>스스로 멈춤. 곡이 끝났으면 null, 끊겼으면 그 오류 (만든 스레드에서 발생).</summary>
    event Action<IOutput, Exception?>? Stopped;

    /// <summary>재생하라고 한 뒤로 멈추라고 하거나 스스로 멈추지 않았는지.</summary>
    bool Playing { get; }

    /// <summary>장치가 열려 있어 크기를 바꾸면 들리는지.</summary>
    bool Sounding { get; }

    /// <summary>멈추라고 한 뒤에도 크기를 줄이는 것이 들리는 시간(초).</summary>
    double Drain { get; }

    /// <summary>이 출력이 지금까지 들려준 프레임 수. 곡의 샘플레이트로 센다. 알 수 없으면 null.</summary>
    long? Played { get; }

    /// <summary>페이드에 쓰는 크기. 0~1을 샘플에 그대로 곱한다.</summary>
    void SetLevel(float level);

    void Play();
    /// <summary>이미 넘긴 소리까지 마저 내고 멈춘다.</summary>
    void Pause();

    /// <summary>멈추라고 한 뒤, 이미 넘긴 소리가 다 날 때까지 기다린다.</summary>
    void WaitQuiet();
}
