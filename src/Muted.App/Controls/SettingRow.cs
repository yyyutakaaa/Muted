using System.Collections;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Muted.App.Controls;

/// <summary>
/// One setting in a rounded tile of its own: a name, the control at the right, and what
/// belongs to it (<see cref="More"/>) below. The explanation is in <see cref="HoverHelp"/>, so
/// only a <see cref="Warning"/> is always visible.
/// </summary>
public sealed class SettingRow : ContentControl
{
    public static readonly DependencyProperty TitleProperty = Register(nameof(Title));
    public static readonly DependencyProperty DescriptionProperty = Register(nameof(Description));
    public static readonly DependencyProperty StatusProperty = Register(nameof(Status));
    public static readonly DependencyProperty ValueTextProperty = Register(nameof(ValueText));
    public static readonly DependencyProperty WarningProperty = Register(nameof(Warning));

    public static readonly DependencyProperty WideProperty = DependencyProperty.Register(
        nameof(Wide),
        typeof(bool),
        typeof(SettingRow),
        new PropertyMetadata(false));

    public static readonly DependencyProperty MoreProperty = DependencyProperty.Register(
        nameof(More),
        typeof(FrameworkElement),
        typeof(SettingRow),
        new PropertyMetadata(null, OnMoreChanged));

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    /// <summary>What the setting does, shown when you hold the pointer still on the tile.</summary>
    public string Description
    {
        get => (string)GetValue(DescriptionProperty);
        set => SetValue(DescriptionProperty, value);
    }

    /// <summary>How it is going right now, on a line of its own below the explanation.</summary>
    public string Status
    {
        get => (string)GetValue(StatusProperty);
        set => SetValue(StatusProperty, value);
    }

    /// <summary>A live read-out next to the control, such as "+3 dB".</summary>
    public string ValueText
    {
        get => (string)GetValue(ValueTextProperty);
        set => SetValue(ValueTextProperty, value);
    }

    /// <summary>Something that needs you, so it does not wait for the pointer.</summary>
    public string Warning
    {
        get => (string)GetValue(WarningProperty);
        set => SetValue(WarningProperty, value);
    }

    /// <summary>True for a control that fills its space, such as a slider or a list.</summary>
    public bool Wide
    {
        get => (bool)GetValue(WideProperty);
        set => SetValue(WideProperty, value);
    }

    /// <summary>The choices that belong to this setting, in the same tile.</summary>
    public FrameworkElement? More
    {
        get => (FrameworkElement?)GetValue(MoreProperty);
        set => SetValue(MoreProperty, value);
    }

    /// <summary>Without this, what is in <see cref="More"/> does not get the font and the data of the row.</summary>
    protected override IEnumerator LogicalChildren
    {
        get
        {
            var children = new List<object>();
            for (var inner = base.LogicalChildren; inner.MoveNext();)
            {
                children.Add(inner.Current);
            }

            if (More is not null)
            {
                children.Add(More);
            }

            return children.GetEnumerator();
        }
    }

    /// <summary>A screen reader reads the explanation with the control, without waiting.</summary>
    protected override void OnContentChanged(object oldContent, object newContent)
    {
        base.OnContentChanged(oldContent, newContent);
        if (newContent is FrameworkElement control)
        {
            control.SetBinding(AutomationProperties.HelpTextProperty, new System.Windows.Data.Binding(nameof(Description)) { Source = this });
        }
    }

    private static void OnMoreChanged(DependencyObject target, DependencyPropertyChangedEventArgs e)
    {
        // A logical child, so it gets the same data as the row.
        var row = (SettingRow)target;
        row.RemoveLogicalChild(e.OldValue);
        row.AddLogicalChild(e.NewValue);
    }

    private static DependencyProperty Register(string name) =>
        DependencyProperty.Register(name, typeof(string), typeof(SettingRow), new PropertyMetadata(string.Empty));
}
