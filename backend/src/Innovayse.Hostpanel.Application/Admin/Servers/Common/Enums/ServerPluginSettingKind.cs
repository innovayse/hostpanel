namespace Innovayse.Hostpanel.Application.Admin.Servers.Common.Enums;

/// <summary>The input a per-server plugin setting takes on the server form. Values start at 1.</summary>
public enum ServerPluginSettingKind
{
    /// <summary>One line of text.</summary>
    Text = 1,

    /// <summary>An absolute http or https address.</summary>
    Url = 2,

    /// <summary>One of the setting's options.</summary>
    Select = 3,

    /// <summary>A secret: stored encrypted and never sent back to a browser.</summary>
    Secret = 4,

    /// <summary>A number within the setting's bounds.</summary>
    Number = 5,

    /// <summary>On or off, stored as <c>true</c> or <c>false</c>.</summary>
    Boolean = 6,

    /// <summary>Several lines of text.</summary>
    Textarea = 7,
}
