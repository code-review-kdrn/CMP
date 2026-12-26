using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using MusicPlayer.Localization;
using Windows.System;

namespace MusicPlayer.Settings;

/// <summary>누른 뒤 새 키를 입력해 단축키를 바꾸는 버튼. Esc를 누르거나 다른 곳을 누르면 취소된다.</summary>
public sealed partial class ShortcutEditor : UserControl
{
    private bool _waiting;      // 새 키를 기다리는 중

    public ShortcutEditor()
    {
        InitializeComponent();
        Loaded += (_, _) => { Item!.PropertyChanged += OnItemChanged; Show(); };
        Unloaded += (_, _) => Item!.PropertyChanged -= OnItemChanged;
    }

    public ShortcutSetting? Item { get; set; }

    private void OnItemChanged(object? sender, PropertyChangedEventArgs e) => Show();

    private void Show()
    {
        string text = _waiting ? Strings.PressKey : Item!.Value.ToString();
        KeyButton.Content = text;
        AutomationProperties.SetName(KeyButton, $"{Item!.Label}: {text}");
        AutomationProperties.SetName(ClearButton, Strings.ClearShortcutOf(Item.Label));
        ClearButton.Opacity = Item.Value == default ? 0 : 1;
        ClearButton.IsEnabled = Item.Value != default;
    }

    private void Wait(bool waiting)
    {
        _waiting = waiting;
        Show();
    }

    private void Key_Click(object sender, RoutedEventArgs e) => Wait(!_waiting);
    private void Key_LostFocus(object sender, RoutedEventArgs e) => Wait(false);
    private void Clear_Click(object sender, RoutedEventArgs e) => Item!.Value = default;

    // 버튼이 Space와 Enter를 먼저 가져가지 않게 그 전에 받는다
    private void Key_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (!_waiting) return;
        if (e.Key == VirtualKey.Escape) Wait(false);
        else if (ShortcutKeys.Read(e) is { } shortcut)
        {
            Item!.Assign(shortcut);
            Wait(false);
        }
        else return;
        e.Handled = true;
    }
}
