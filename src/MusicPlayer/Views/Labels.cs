using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace MusicPlayer.Views;

public static class Labels
{
    /// <summary>상태에 따라 뜻이 바뀌는 아이콘 버튼의 툴팁과 화면 낭독기 이름을 함께 바꾼다.</summary>
    public static void SetLabel(this DependencyObject control, string text)
    {
        ToolTipService.SetToolTip(control, text);
        AutomationProperties.SetName(control, text);
    }
}
