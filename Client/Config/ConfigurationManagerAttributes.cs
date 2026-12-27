using System;

namespace PhysicallyAccurateRecoil.Client.Config;

/// <summary>
/// Standard BepInEx ConfigurationManager metadata attributes (duck-typed by ConfigurationManager).
/// </summary>
#pragma warning disable CS0649
internal sealed class ConfigurationManagerAttributes
{
    public bool? ShowRangeAsPercent;
    public Action<BepInEx.Configuration.ConfigEntryBase>? CustomDrawer;
    public bool? Browsable;
    public string? Category;
    public object? DefaultValue;
    public bool? HideDefaultButton;
    public bool? HideSettingName;
    public string? Description;
    public string? DispName;
    public int? Order;
    public bool? ReadOnly;
    public bool? IsAdvanced;
    public Func<object, string>? ObjToStr;
    public Func<string, object>? StrToObj;
}
#pragma warning restore CS0649
