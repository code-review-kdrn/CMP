using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MusicPlayer.Settings;

/// <summary>항목 종류에 맞는 입력 컨트롤 템플릿을 고른다. 새 종류를 만들면 여기와 SettingsWindow.xaml에 추가한다.</summary>
public sealed partial class SettingEditorSelector : DataTemplateSelector
{
    public DataTemplate? Slider { get; set; }
    public DataTemplate? Toggle { get; set; }
    public DataTemplate? Startup { get; set; }
    public DataTemplate? Choice { get; set; }
    public DataTemplate? Device { get; set; }
    public DataTemplate? Shortcut { get; set; }
    public DataTemplate? Link { get; set; }
    public DataTemplate? Backup { get; set; }
    public DataTemplate? Info { get; set; }
    public DataTemplate? Version { get; set; }

    protected override DataTemplate? SelectTemplateCore(object item) => item switch
    {
        SliderSetting => Slider,
        ToggleSetting => Toggle,
        StartupSetting => Startup,
        ChoiceSetting => Choice,
        DeviceSetting => Device,
        ShortcutSetting => Shortcut,
        LinkSetting => Link,
        BackupSetting => Backup,
        InfoSetting => Info,
        VersionSetting => Version,
        _ => null,
    };

    protected override DataTemplate? SelectTemplateCore(object item, DependencyObject container) => SelectTemplateCore(item);
}
