namespace SimpleFileEncodingViewer.Localization;

/// <summary>
/// Text that can be a culture-invariant literal or a factory resolved against the current UI culture.
/// Use <see cref="Res"/> for anything that should update after <see cref="Loc.SetLanguage"/>.
/// </summary>
public readonly struct LocText
{
    private readonly string? _literal;
    private readonly Func<string>? _factory;

    private LocText(string literal)
    {
        _literal = literal;
        _factory = null;
    }

    private LocText(Func<string> factory)
    {
        _literal = null;
        _factory = factory;
    }

    public static LocText Empty { get; } = new("");

    public static LocText Literal(string value) => new(value ?? "");

    public static LocText Res(Func<string> factory) =>
        new(factory ?? throw new ArgumentNullException(nameof(factory)));

    public string Resolve() => _factory?.Invoke() ?? _literal ?? "";

    public static implicit operator LocText(string value) => Literal(value);
}
