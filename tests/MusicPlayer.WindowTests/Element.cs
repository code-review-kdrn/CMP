using System.Runtime.InteropServices;
using Windows.Win32.UI.Accessibility;

namespace MusicPlayer.WindowTests;

/// <summary>
/// 화면에 있는 것 하나. UI Automation으로 본다.
/// 누르기 전에 포커스를 가져오는 기본 동작은 끈다. 같은 PC에서 일하는 사람의 포커스를 뺏고, 가져오지 못하면 누를 때마다 2초씩 멈춘다.
/// </summary>
internal sealed class Element
{
    private static readonly IUIAutomation2 s_ui = Create();
    private readonly IUIAutomationElement _it;

    private Element(IUIAutomationElement it) => _it = it;

    private static IUIAutomation2 Create()
    {
        var ui = (IUIAutomation2)new CUIAutomation8();
        ui.AutoSetFocus = false;
        return ui;
    }

    public static Element? Of(nint window)
    {
        try { return new(s_ui.ElementFromHandle(new(window))); }
        catch (COMException) { return null; }
    }

    public string Name => _it.CurrentName.ToString();
    public string Id => _it.CurrentAutomationId.ToString();
    public UIA_CONTROLTYPE_ID Type => _it.CurrentControlType;
    public bool IsButton => Type == UIA_CONTROLTYPE_ID.UIA_ButtonControlTypeId;
    public bool Enabled => _it.CurrentIsEnabled;
    public bool Visible => !_it.CurrentIsOffscreen;
    public (int Left, int Top, int Right, int Bottom) Bounds { get { var r = _it.CurrentBoundingRectangle; return (r.left, r.top, r.right, r.bottom); } }
    public int Height => Bounds.Bottom - Bounds.Top;
    public int Middle => (Bounds.Bottom + Bounds.Top) / 2;

    // ------------------------------------------------------------ 찾기

    /// <summary>x:Name이나 화면에 보이는 이름이 이것인 것들.</summary>
    public IEnumerable<Element> Find(string name) => Find(TreeScope.TreeScope_Descendants, s_ui.CreateOrCondition(
        Is(UIA_PROPERTY_ID.UIA_AutomationIdPropertyId, name), Is(UIA_PROPERTY_ID.UIA_NamePropertyId, name)));

    public IEnumerable<Element> Find(UIA_CONTROLTYPE_ID type) => Find(TreeScope.TreeScope_Descendants, Is(UIA_PROPERTY_ID.UIA_ControlTypePropertyId, (int)type));
    public IEnumerable<Element> Items => Find(UIA_CONTROLTYPE_ID.UIA_ListItemControlTypeId);
    public string[] Texts => [.. Find(UIA_CONTROLTYPE_ID.UIA_TextControlTypeId).Select(t => t.Name)];
    public IEnumerable<Element> Children => Find(TreeScope.TreeScope_Children, s_ui.CreateTrueCondition());

    private static IUIAutomationCondition Is(UIA_PROPERTY_ID property, object value) => s_ui.CreatePropertyCondition(property, value);

    private List<Element> Find(TreeScope scope, IUIAutomationCondition condition)
    {
        var found = new List<Element>();
        if (_it.FindAll(scope, condition) is not { } all) return found;
        for (int i = 0; i < all.Length; i++) found.Add(new(all.GetElement(i)));
        return found;
    }

    // ------------------------------------------------------------ 조작

    private T? As<T>(UIA_PATTERN_ID pattern) where T : class => _it.GetCurrentPattern(pattern) as T;
    private T Need<T>(UIA_PATTERN_ID pattern) where T : class => As<T>(pattern) ?? throw new InvalidOperationException($"'{Name}'({Type})에 할 수 없는 조작: {pattern}");

    /// <summary>글자가 아니라 조작하는 것.</summary>
    public bool IsControl => Type is UIA_CONTROLTYPE_ID.UIA_ButtonControlTypeId or UIA_CONTROLTYPE_ID.UIA_SliderControlTypeId or UIA_CONTROLTYPE_ID.UIA_ComboBoxControlTypeId or UIA_CONTROLTYPE_ID.UIA_EditControlTypeId or UIA_CONTROLTYPE_ID.UIA_MenuItemControlTypeId;
    public bool CanToggle => As<IUIAutomationTogglePattern>(UIA_PATTERN_ID.UIA_TogglePatternId) is not null;

    public void Click()
    {
        if (As<IUIAutomationInvokePattern>(UIA_PATTERN_ID.UIA_InvokePatternId) is { } button) button.Invoke();
        else Need<IUIAutomationTogglePattern>(UIA_PATTERN_ID.UIA_TogglePatternId).Toggle();
    }

    public bool IsOn => Need<IUIAutomationTogglePattern>(UIA_PATTERN_ID.UIA_TogglePatternId).CurrentToggleState == ToggleState.ToggleState_On;
    public void Select() => Need<IUIAutomationSelectionItemPattern>(UIA_PATTERN_ID.UIA_SelectionItemPatternId).Select();
    public void AlsoSelect() => Need<IUIAutomationSelectionItemPattern>(UIA_PATTERN_ID.UIA_SelectionItemPatternId).AddToSelection();
    public bool IsSelected => Need<IUIAutomationSelectionItemPattern>(UIA_PATTERN_ID.UIA_SelectionItemPatternId).CurrentIsSelected;
    public void Expand() => Need<IUIAutomationExpandCollapsePattern>(UIA_PATTERN_ID.UIA_ExpandCollapsePatternId).Expand();
    public void Collapse() => Need<IUIAutomationExpandCollapsePattern>(UIA_PATTERN_ID.UIA_ExpandCollapsePatternId).Collapse();
    private Element? Chosen => Need<IUIAutomationSelectionPattern>(UIA_PATTERN_ID.UIA_SelectionPatternId).GetCurrentSelection() is { Length: > 0 } chosen ? new(chosen.GetElement(0)) : null;

    /// <summary>펼치는 목록에서 지금과 다른 것을 고른다.</summary>
    public void ChooseOther()
    {
        string? now = Chosen?.Name;
        var list = Need<IUIAutomationExpandCollapsePattern>(UIA_PATTERN_ID.UIA_ExpandCollapsePatternId);
        list.Expand();
        for (int i = 0; i < 50; i++, Thread.Sleep(50))
            if (Items.FirstOrDefault(x => x.Name != now && x.Visible) is { } other) { other.Select(); list.Collapse(); return; }
        throw new InvalidOperationException($"'{Name}'에 고를 것이 없음");
    }

    /// <summary>켜짐과 꺼짐, 막대의 값, 고른 것. 바뀌었는지 견줄 때 쓴다.</summary>
    public string State => CanToggle ? $"{IsOn}" : Type == UIA_CONTROLTYPE_ID.UIA_ComboBoxControlTypeId ? Chosen?.Name ?? "" : $"{Value}";

    public double Scrolled => Need<IUIAutomationScrollPattern>(UIA_PATTERN_ID.UIA_ScrollPatternId).CurrentVerticalScrollPercent;
    public void Focus() => _it.SetFocus();

    public double Value
    {
        get => Need<IUIAutomationRangeValuePattern>(UIA_PATTERN_ID.UIA_RangeValuePatternId).CurrentValue;
        set => Need<IUIAutomationRangeValuePattern>(UIA_PATTERN_ID.UIA_RangeValuePatternId).SetValue(value);
    }

    public string Text
    {
        get => Need<IUIAutomationValuePattern>(UIA_PATTERN_ID.UIA_ValuePatternId).CurrentValue.ToString();
        set => Need<IUIAutomationValuePattern>(UIA_PATTERN_ID.UIA_ValuePatternId).SetValue(new(Marshal.StringToBSTR(value)));
    }

    public override string ToString()
    {
        var (left, top, right, bottom) = Bounds;
        return $"{Type.ToString()[4..].Replace("ControlTypeId", "")} #{Id} '{Name}' {left},{top} {right - left}x{bottom - top}{(Enabled ? "" : " 꺼짐")}{(Visible ? "" : " 안 보임")}";
    }
}
