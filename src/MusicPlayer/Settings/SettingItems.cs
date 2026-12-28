using System.ComponentModel;
using System.Linq.Expressions;
using System.Reflection;
using MusicPlayer.Localization;
using MusicPlayer.Playback;

namespace MusicPlayer.Settings;

/// <summary>설정 창 왼쪽 목록의 한 화면.</summary>
public sealed class SettingsPage(string title, string glyph, SettingsSection[] sections) : INotifyPropertyChanged
{
    public string Title { get; } = title;
    public string Glyph { get; } = glyph;
    public SettingsSection[] Sections { get; } = sections;

    /// <summary>새 버전 표시가 있는 화면인지.</summary>
    public bool HasVersion => Sections.SelectMany(s => s.Items).Any(i => i is VersionSetting);

    /// <summary>이름 옆에 새 버전이 있다는 점을 보여준다.</summary>
    public bool ShowsUpdate
    {
        get;
        set { field = value; PropertyChanged?.Invoke(this, new(nameof(ShowsUpdate))); }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public bool CanReset => Sections.SelectMany(s => s.Items).Any(i => i.CanReset);

    public void Reset()
    {
        foreach (var item in Sections.SelectMany(s => s.Items)) item.Reset();
    }

    /// <summary>더 쓰지 않을 화면이 설정이 바뀌는 것을 듣지 않게 한다.</summary>
    public void Close()
    {
        foreach (var item in Sections.SelectMany(s => s.Items)) item.Close();
    }
}

/// <summary>화면 안에서 함께 묶여 보이는 항목들.</summary>
public sealed record SettingsSection(string Title, SettingItem[] Items);

/// <summary>설정 창의 한 줄. 종류마다 어떤 컨트롤로 그릴지는 SettingsWindow.xaml의 템플릿이 정한다.</summary>
public abstract class SettingItem : INotifyPropertyChanged
{
    public required string Label { get; init; }
    public string Description { get; init; } = "";
    public bool HasDescription => Description != "";

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>저장되는 값이 있어 기본값으로 되돌릴 수 있는 항목인지.</summary>
    public virtual bool CanReset => false;
    public virtual void Reset() { }

    public virtual void Close() { }

    protected void NotifyChanged() => PropertyChanged?.Invoke(this, new(null));     // null = 모든 속성
}

/// <summary><see cref="AppSettings"/>의 속성 하나와 이어진 항목. 어느 쪽에서 바뀌든 서로 맞춰진다.</summary>
public abstract class SettingItem<T> : SettingItem
{
    private static readonly AppSettings Defaults = new();
    private readonly PropertyInfo _property;

    protected SettingItem(AppSettings settings, Expression<Func<AppSettings, T>> property)
    {
        Settings = settings;
        _property = (PropertyInfo)((MemberExpression)property.Body).Member;
        settings.PropertyChanged += OnSettingChanged;
    }

    protected AppSettings Settings { get; }

    public T Value
    {
        get => (T)_property.GetValue(Settings)!;
        set => _property.SetValue(Settings, value);
    }

    public override bool CanReset => true;
    public override void Reset() => Value = (T)_property.GetValue(Defaults)!;

    public override void Close() => Settings.PropertyChanged -= OnSettingChanged;

    private void OnSettingChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == _property.Name) NotifyChanged();
    }
}

/// <summary>음악 파일 형식을 이 플레이어로 연결하는 버튼. 형식이 여러 개면 한꺼번에 연결한다.</summary>
public sealed class LinkSetting : SettingItem
{
    private static bool s_busy;                     // 윈도우 설정 화면은 하나뿐이라 한 번에 하나만 한다
    private static event Action? StateChanged;
    private readonly string[] _formats;
    private bool _failed;

    public LinkSetting(params string[] formats)
    {
        _formats = formats;
        StateChanged += NotifyChanged;
    }

    public override void Close() => StateChanged -= NotifyChanged;

    /// <summary>연결이 끝나 윈도우 설정이 닫힘.</summary>
    public static event Action? Finished;

    /// <summary>다른 곳에서 연결이 바뀌었을 수 있으니 다시 읽는다.</summary>
    public static void Refresh() => StateChanged?.Invoke();

    private int LinkedCount => _formats.Count(FileLinks.IsLinked);
    public bool CanRun => !s_busy && LinkedCount < _formats.Length;
    public string Button => LinkedCount == _formats.Length ? Strings.Linked : _formats.Length > 1 ? Strings.LinkAll : Strings.Link;
    public string Status => _failed && LinkedCount < _formats.Length ? Strings.LinkFailed
        : _formats.Length > 1 ? Strings.LinkedCount(_formats.Length, LinkedCount) : FileLinks.CurrentApp(_formats[0]);

    public async void Run()
    {
        s_busy = true;
        _failed = false;
        Refresh();
        var ui = SynchronizationContext.Current!;
        _failed = (await FileLinks.LinkAsync(_formats, () => ui.Post(_ => Refresh(), null))).Length > 0;
        s_busy = false;
        Refresh();
        if (!_failed) Finished?.Invoke();
    }
}

/// <summary>윈도우에 로그인할 때 함께 켤지 (<see cref="Startup"/>).</summary>
public sealed class StartupSetting : SettingItem
{
    private static event Action? StateChanged;

    public StartupSetting() => StateChanged += NotifyChanged;

    public override void Close() => StateChanged -= NotifyChanged;

    /// <summary>작업 관리자에서 바뀌었을 수 있으니 다시 읽는다.</summary>
    public static void Refresh() => StateChanged?.Invoke();

    public bool Value
    {
        get => Startup.IsOn;
        set
        {
            if (value == Startup.IsOn) return;
            Startup.Set(value);
            Refresh();      // 바꾸지 못했으면 원래대로 보인다
        }
    }

    public override bool CanReset => true;
    public override void Reset() => Value = false;
}

/// <summary>보여주기만 하는 글자.</summary>
public sealed class InfoSetting(string text) : SettingItem
{
    public string Text { get; } = text;
}

/// <summary>지금 버전. 새 버전이 있으면 받는 곳을 여는 버튼이 함께 보인다.</summary>
public sealed class VersionSetting : SettingItem
{
    public VersionSetting() => Updates.Found += NotifyChanged;

    public override void Close() => Updates.Found -= NotifyChanged;

    public string Text => Updates.Current.ToString(3);
    public bool HasUpdate => Updates.Newer is not null;
    public void Open() => Updates.OpenPage();
}

/// <summary>설정과 재생목록을 파일로 내보내거나 가져오는 버튼 (<see cref="BackupEditor"/>).</summary>
/// <param name="imports">true면 가져오기, false면 내보내기.</param>
public sealed class BackupSetting(AppSettings settings, bool imports) : SettingItem
{
    public AppSettings Settings { get; } = settings;
    public bool Imports { get; } = imports;
    public string Button => Imports ? Strings.Import : Strings.Export;
}

/// <summary>켬/끔.</summary>
public sealed class ToggleSetting(AppSettings settings, Expression<Func<AppSettings, bool>> property)
    : SettingItem<bool>(settings, property);

/// <summary>범위 안의 숫자.</summary>
public sealed class SliderSetting(AppSettings settings, Expression<Func<AppSettings, double>> property)
    : SettingItem<double>(settings, property)
{
    public double Min { get; init; }
    public double Max { get; init; } = 100;
    public double Step { get; init; } = 1;
    public string Unit { get; init; } = "%";
    public string ValueText => $"{Value:0.##}{Unit}";
}

/// <summary>단축키.</summary>
public sealed class ShortcutSetting(AppSettings settings, Expression<Func<AppSettings, Shortcut>> property)
    : SettingItem<Shortcut>(settings, property)
{
    /// <summary>새 키를 지정한다. 다른 동작이 쓰던 키면 그쪽에서는 뺀다.</summary>
    public void Assign(Shortcut shortcut)
    {
        foreach (var other in typeof(AppSettings).GetProperties().Where(p => p.PropertyType == typeof(Shortcut)))
            if (shortcut.Equals(other.GetValue(Settings))) other.SetValue(Settings, default(Shortcut));
        Value = shortcut;
    }
}

/// <summary>선택지 하나. Id가 설정에 저장된다.</summary>
public sealed record Choice(int Id, string Name);

/// <summary>여러 개 중 하나 고르기.</summary>
public sealed class ChoiceSetting(AppSettings settings, Expression<Func<AppSettings, int>> property, Choice[] choices)
    : SettingItem<int>(settings, property)
{
    public Choice[] Choices { get; } = choices;

    /// <summary>true면 화면을 기본값으로 되돌릴 때 이 항목은 그대로 둔다.</summary>
    public bool KeepOnReset { get; init; }
    public override bool CanReset => !KeepOnReset;
    public override void Reset() { if (!KeepOnReset) base.Reset(); }

    /// <summary>저장된 Id가 목록에 없으면 첫 번째를 보여준다.</summary>
    public int SelectedIndex
    {
        get
        {
            for (int i = 0; i < Choices.Length; i++) if (Choices[i].Id == Value) return i;
            return 0;
        }
        set { if (value >= 0) Value = Choices[value].Id; }      // 화면이 정리될 때 -1이 들어온다
    }
}

/// <summary>출력 장치 고르기. 장치가 연결되거나 빠지면 목록도 바뀐다.</summary>
public sealed class DeviceSetting : SettingItem<OutputDevice?>
{
    private List<OutputDevice?> _devices = [];      // 첫 번째는 Windows의 기본 장치(null)

    public DeviceSetting(AppSettings settings) : base(settings, x => x.OutputDevice)
    {
        Read();
        OutputDevices.ListChanged += Refresh;
    }

    public override void Close()
    {
        base.Close();
        OutputDevices.ListChanged -= Refresh;
    }

    private void Refresh()
    {
        Read();
        NotifyChanged();
    }

    private void Read()
    {
        var connected = OutputDevices.List();
        _devices = [null, .. connected];
        string[] names = [Strings.DefaultDevice, .. connected.Select(d => d.Name)];
        // 고른 장치가 빠져 있어도 무엇을 골랐는지 보이고, 다시 연결하면 그대로 쓴다
        if (Value is { } chosen && connected.All(d => d.Id != chosen.Id))
        {
            _devices.Add(chosen);
            names = [.. names, Strings.NotConnected(chosen.Name)];
        }
        Names = names;
    }

    public string[] Names { get; private set; } = [];

    public int SelectedIndex
    {
        get => Math.Max(0, _devices.FindIndex(d => d?.Id == Value?.Id));
        set
        {
            if (value < 0 || _devices[value]?.Id == Value?.Id) return;      // 목록이 바뀌는 동안 -1이 들어온다
            Value = _devices[value];
        }
    }
}
