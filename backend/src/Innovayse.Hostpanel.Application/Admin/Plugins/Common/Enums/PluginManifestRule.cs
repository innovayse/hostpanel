namespace Innovayse.Hostpanel.Application.Admin.Plugins.Common.Enums;

/// <summary>
/// A rule a plugin manifest (and the assemblies beside it) must meet before the host loads or installs the plugin.
/// The same rule names the logged reason when a plugin is skipped at startup and picks the error code when an
/// upload is refused. Values start at 1; 0 is not a rule.
/// </summary>
public enum PluginManifestRule
{
    /// <summary>The <c>manifestVersion</c> is not one this host reads.</summary>
    ManifestVersionUnknown = 1,

    /// <summary>The plugin assembly was built against an older SDK major version than the host's.</summary>
    SdkAssemblyOutdated = 2,

    /// <summary>A client route, page or slot entry names a permission that is neither a client permission nor <c>Any</c>.</summary>
    PermissionUnknown = 3,

    /// <summary>An admin route, page or slot entry declares a permission, and the admin area takes none.</summary>
    AdminPermissionDeclared = 4,

    /// <summary>A route path is not lowercase segments and parameters, or has an empty or dot segment.</summary>
    RoutePathInvalid = 5,

    /// <summary>The same method and path template is declared twice in one area.</summary>
    RouteDuplicate = 6,

    /// <summary>A text key used by a menu, page, setting or slot is missing from the English texts.</summary>
    LabelKeyMissing = 7,

    /// <summary>A slot entry names a slot the host does not offer.</summary>
    SlotUnknown = 8,

    /// <summary>A slot entry asks for a context key its slot does not offer.</summary>
    SlotContextKeyNotOffered = 9,

    /// <summary>A file in the plugin folder could not be read, so its SDK reference could not be checked.</summary>
    AssemblyUnreadable = 10,

    /// <summary>A slot widget id is not lowercase letters, digits, hyphen and underscore starting with a letter or digit.</summary>
    SlotWidgetIdInvalid = 11,

    /// <summary>The same widget id is declared twice for one slot in one plugin.</summary>
    SlotWidgetDuplicate = 12,

    /// <summary>The manifest id is not a valid plugin id (lowercase words joined by single hyphens).</summary>
    PluginIdInvalid = 13,

    /// <summary>A page or slot names a view document the package does not hold, or a path that is not a package-relative <c>.json</c> file.</summary>
    ViewMissing = 14,

    /// <summary>A view document is not a JSON object with a <c>schema</c> and a <c>blocks</c> array, or holds a malformed route reference.</summary>
    ViewInvalid = 15,

    /// <summary>A view document declares a <c>schema</c> version this host does not render.</summary>
    ViewSchemaUnsupported = 16,

    /// <summary>A view document holds a block whose <c>kind</c> the view schema does not define.</summary>
    ViewBlockKindUnknown = 17,

    /// <summary>A view document names a route the plugin does not declare in the area that shows the view.</summary>
    ViewRouteUndeclared = 18,

    /// <summary>A menu names an icon that is not 1 to 64 lowercase letters, digits and hyphens.</summary>
    MenuIconInvalid = 19,

    /// <summary>
    /// A client or admin page id is not a <c>PluginPageIdentifier</c> (1 to 64 lowercase letters, digits, hyphens and
    /// underscores, starting with a letter or digit), or the same page id is declared twice in one area.
    /// </summary>
    PageIdInvalid = 20,

    /// <summary>The manifest version is not a strict semantic version (<c>major.minor.patch</c>, no leading zeros).</summary>
    VersionInvalid = 21,

    /// <summary>
    /// A plugin that is not an app plugin declares <c>api</c> routes or <c>ui</c> menus, pages or slots without the
    /// <c>endpoints</c> capability, so the host would never serve them.
    /// </summary>
    EndpointsNotDeclared = 22,

    /// <summary>
    /// The <c>capabilities</c> list names a capability the SDK does not define, names one twice, or one the plugin type may not carry
    /// (<c>storedCredentials</c> on anything but a payment plugin).
    /// </summary>
    CapabilityNotAllowed = 23,

    /// <summary>
    /// <c>hostAccess</c> names a kind of access the SDK does not define (<c>PluginHostAccess.All</c>), names one twice, or
    /// appears in a version 1 manifest.
    /// </summary>
    HostAccessUnknown = 24,

    /// <summary>
    /// A view document holds a <c>visibleWhen</c>, or a follow-up <c>until</c>, that is not a condition: an object with a
    /// GET <c>route</c>, a dotted <c>field</c> and an <c>equals</c> value or list of 1 to
    /// <c>PluginViews.MaxConditionValues</c> values; or a <c>visibleWhen</c> on something that is not a block; or a stat
    /// block's <c>toneWhen</c> that is not 1 to <c>PluginViews.MaxToneRules</c> rules of a dotted <c>field</c>, an
    /// <c>equals</c> and a known <c>tone</c>, or that sits anywhere but on a stat block with a <c>source</c> and the
    /// <c>badge</c> format.
    /// </summary>
    ViewConditionInvalid = 25,

    /// <summary>
    /// A view document holds a <c>followUp</c> that is not <c>{ refresh, until }</c> on an action block or a form's
    /// <c>submit</c>, whose <c>refresh</c> lists a block id the document does not hold, a <c>repeatUntil</c> that is not
    /// <c>{ field, equals }</c> on an action block or a form's <c>submit</c>, or a <c>resetOnSuccess</c> that is not a boolean
    /// in a form's <c>submit</c>.
    /// </summary>
    ViewFollowUpInvalid = 26,

    /// <summary>A callback route in <c>api.callbacks</c> declares a permission or streams; a callback has no signed-in caller and one reply.</summary>
    CallbackInvalid = 27,

    /// <summary>The manifest names an <c>icon</c> file the package does not hold.</summary>
    IconMissing = 28,

    /// <summary>
    /// The manifest <c>icon</c> is not a package-relative <c>.svg</c> or <c>.png</c> path, is over the size limit, is not a
    /// real PNG, or is an SVG that is not well-formed or carries script, event handlers or external references.
    /// </summary>
    IconInvalid = 29,

    /// <summary>The manifest declares the <c>endpoints</c> capability, but the entry type does not implement <c>IPluginEndpoints</c>.</summary>
    EndpointsNotImplemented = 30,

    /// <summary>A page declares a <c>layout</c> that is not one of <c>PluginPageLayouts.All</c>, or any <c>layout</c> on an admin page.</summary>
    PageLayoutUnknown = 31,

    /// <summary>A view document holds a <c>split</c> that does not have exactly two panes of blocks, or that nests inside a split.</summary>
    ViewSplitInvalid = 32,

    /// <summary>
    /// A view document holds a <c>preview</c> whose <c>sources</c> or <c>size</c> break the shape, or that is shown anywhere
    /// but on a client page, the one place the host narrows the frames a document may load.
    /// </summary>
    ViewPreviewInvalid = 33,

    /// <summary>
    /// A view document holds a <c>bodySource</c> that breaks its shape, sits outside an action block, on an action with no
    /// id, that calls no method with a body, whose label is read from another route, or outside the client area.
    /// </summary>
    ViewActionBodyInvalid = 34,

    /// <summary>
    /// A view document holds a preview <c>selection</c> or a chat <c>selection</c> that breaks its shape, or a chat that
    /// asks for a selection in a document whose preview offers none.
    /// </summary>
    ViewSelectionInvalid = 35,

    /// <summary>
    /// A view document gives one <c>id</c> to more than one block, at any depth. The panel keys a block's refresh, its
    /// follow-up watch and its render on the id, so blocks sharing one would act as a single block.
    /// </summary>
    ViewBlockIdRepeated = 36,

    /// <summary>
    /// The <c>tags</c> list has more tags than allowed, a tag that is not 2 to 30 lowercase letters, digits and hyphens,
    /// or the same tag twice.
    /// </summary>
    TagsInvalid = 37,

    /// <summary>The <c>minHostVersion</c> or <c>maxHostVersion</c> is not a valid semantic version.</summary>
    HostVersionInvalid = 38,

    /// <summary>The <c>minHostVersion</c> is above the <c>maxHostVersion</c>.</summary>
    HostVersionRangeInverted = 39,

    /// <summary>The <c>changelog</c> is longer than the SDK allows.</summary>
    ChangelogTooLong = 40,

    /// <summary>The <c>serverAccountIdLabel</c> is empty, longer than the SDK allows or holds a control character.</summary>
    AccountIdLabelInvalid = 41,

    /// <summary>
    /// A view document holds an <c>openUrlFrom</c> that is not a field name, sits outside an action block, on an action that
    /// calls no route, or beside a <c>navigate</c>.
    /// </summary>
    ViewOpenUrlInvalid = 42,

    /// <summary>The <c>agentProfile</c> is not one of the SSH key agent profiles the SDK defines.</summary>
    AgentProfileInvalid = 43,

    /// <summary>
    /// The <c>serverModules</c> list is not valid: a plugin that declares the <c>provisioningPanel</c> or <c>virtualServer</c>
    /// capability lists no server module or one the SDK refuses (empty, too long, a bad character or a repeat), or a plugin
    /// without either capability lists some.
    /// </summary>
    ServerModulesInvalid = 44,

    /// <summary>A setting names a <c>connectionRole</c> in a plugin that is not a registrar plugin.</summary>
    ConnectionRoleNotRegistrar = 45,

    /// <summary>Two settings of a registrar plugin name the same <c>connectionRole</c>.</summary>
    ConnectionRoleDuplicate = 46,

    /// <summary>A <c>connectionRole</c> sits on a setting of a type that cannot carry it (<c>apiKey</c> needs a secret, <c>apiUrl</c> a url, <c>testMode</c> a boolean).</summary>
    ConnectionRoleTypeMismatch = 47,

    /// <summary>A registrar plugin names a <c>connectionRole</c> but not both <c>accountName</c> and <c>apiKey</c>.</summary>
    ConnectionRolesIncomplete = 48,

    /// <summary>The <c>sdkPackageVersion</c> is not a valid semantic version.</summary>
    SdkPackageVersionInvalid = 49,

    /// <summary>
    /// The <c>minHostVersion</c> is missing or below the first host release that ships the SDK the plugin was built
    /// against.
    /// </summary>
    MinHostVersionBelowSdk = 50,

    /// <summary>
    /// The <c>sdkPackageVersion</c> is newer than the SDK this host ships, so the plugin's assembly cannot load here.
    /// </summary>
    SdkNewerThanHost = 51,

    /// <summary>
    /// The plugin is installed and its manifest is accepted, but none of its assemblies could be loaded or none defines
    /// the entry point; the plugin's detail carries the load error.
    /// </summary>
    AssemblyLoadFailed = 52,

    /// <summary>
    /// The <c>sshAgentProfile</c> is not a well formed profile id or is the profile id the host keeps for its own default
    /// profile.
    /// </summary>
    SshAgentProfileInvalid = 53,

    /// <summary>The <c>sshAgentProfile</c> is set on a plugin that does not declare the <c>provisioningPanel</c> capability.</summary>
    SshAgentProfileNotAllowed = 54,

    /// <summary>The manifest names an <c>sshAgentProfile</c> but the package has no profile file.</summary>
    SshAgentProfileMissing = 55,

    /// <summary>
    /// The profile file of the package cannot be used: it is too large, not a regular file, not text in the agent's
    /// configuration format, sets a key the agent does not define, names another <c>provider</c> than the manifest, sets a
    /// <c>binding</c>, points outside the agent's helper folder, or sits behind a link.
    /// </summary>
    SshAgentProfileFileInvalid = 56,

    /// <summary>A helper of the package has a name that is not allowed, is not a regular file or is too large, or there are too many helpers.</summary>
    SshAgentHelperInvalid = 57,

    /// <summary>A plugin that is not a registrar plugin declares <c>domainFields</c>.</summary>
    DomainFieldsNotRegistrar = 58,

    /// <summary>A domain field key is not well formed, or two fields of one set share a key.</summary>
    DomainFieldKeyInvalid = 59,

    /// <summary>A set of domain fields names no zone, or a zone that is not well formed.</summary>
    DomainZoneInvalid = 60,

    /// <summary>A zone is named by two sets that apply to the same registrant and the same operation.</summary>
    DomainZoneDuplicate = 61,

    /// <summary>A set of domain fields names no operation, or a bit that is not an operation.</summary>
    DomainOperationsInvalid = 62,

    /// <summary>A domain field has options but is not a select field, or a select field has none or lists a value twice or an empty one.</summary>
    DomainFieldOptionsInvalid = 63,

    /// <summary>A domain field pattern is not a valid regular expression, is too long or runs too long.</summary>
    DomainFieldPatternInvalid = 64,

    /// <summary>A domain field has a negative length bound or a minimum length above its maximum.</summary>
    DomainFieldLengthInvalid = 65,

    /// <summary>A plugin that declares neither the <c>provisioningPanel</c> nor the <c>virtualServer</c> capability declares <c>serverSettings</c>.</summary>
    ServerSettingsNotAllowed = 66,

    /// <summary>A server setting key is not well formed, two server settings share a key, or a server setting names a <c>connectionRole</c>.</summary>
    ServerSettingKeyInvalid = 67,

    /// <summary>A <c>frameSubdomains</c> entry is not one lowercase DNS label (no dot, no wildcard), is listed twice, or the list has more than 10 entries.</summary>
    FrameSubdomainsInvalid = 68,
}
