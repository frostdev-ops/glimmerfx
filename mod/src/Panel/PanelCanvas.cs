// SPDX-License-Identifier: MIT
// The page's canvas in the game: Kiln's game look. Render thread, inside a window's draw callback.
#pragma warning disable KILNX033  // the game-look widget set
using System.Text.Json;
using Kiln;

namespace GlimmerFX;

/// <summary>The pictures of the effects: one image with a cell for each, made by tools/panel_stills.py from the films' stills.</summary>
internal sealed class PanelStills : IDisposable
{
    private sealed record Sheet(int Columns, int Width, int Height, string[] Names);

    private readonly Dictionary<string, int> _at = [];
    private readonly Sheet? _sheet;
    private UiImage? _image;
    private bool _asked;

    internal PanelStills()
    {
        using var stream = Open("panel/stills.json");
        if (stream is null || (_sheet = JsonSerializer.Deserialize<Sheet>(stream, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })) is null) return;
        for (var i = 0; i < _sheet.Names.Length; i++) _at[_sheet.Names[i]] = i;
    }

    internal static Stream? Open(string name) => typeof(PanelStills).Assembly.GetManifestResourceStream(name);

    /// <summary>Where an effect's picture is, as fractions of the image; null when it has none.</summary>
    internal (float U0, float V0, float U1, float V1)? Cell(string effect)
    {
        if (_sheet is null || !_at.TryGetValue(effect, out var n)) return null;
        float rows = MathF.Ceiling(_sheet.Names.Length / (float)_sheet.Columns), x = n % _sheet.Columns, y = n / _sheet.Columns;
        return (x / _sheet.Columns, y / rows, (x + 1) / _sheet.Columns, (y + 1) / rows);
    }

    /// <summary>Loaded when the panel is first drawn, not when the game starts.</summary>
    internal UiImage? Image
    {
        get
        {
            if (_asked) return _image;
            _asked = true;
            using var stream = Open("panel/stills.png");
            if (stream is null) return null;
            var png = new byte[stream.Length];
            stream.ReadExactly(png);
            return _image = Ui.LoadImage(png);
        }
    }

    public void Dispose() => _image?.Dispose();
}

internal sealed class PanelCanvas : ICanvas
{
    private readonly UiKit _k;
    private readonly PanelStills _stills;
    private readonly float _x, _y;
    private UiItem _item;

    internal PanelCanvas(UiKit k, PanelStills stills)
    {
        (_k, _stills) = (k, stills);
        var area = k.ContentArea;
        (_x, _y, Width, Height) = (area.X, area.Y, area.Width / k.Scale, area.Height / k.Scale);
    }

    private PanelCanvas(PanelCanvas from, float x, float y, float width, float height) => (_k, _stills, _x, _y, Width, Height) = (from._k, from._stills, x, y, width, height);

    public float Width { get; }
    public float Height { get; }
    public float Grow => _k.TextGrow;

    private float X(float units) => _x + _k.U(units);
    private float Y(float units) => _y + _k.U(units);

    private static (GameTextStyle Style, float Size) Of(Lettering how) => how switch
    {
        Lettering.Name => (GameTextStyle.UiListName, 23),
        Lettering.Small => (GameTextStyle.UiSecondary, 15),
        Lettering.Caption => (GameTextStyle.UiCaption, 14),
        _ => (GameTextStyle.UiControl, 18),
    };

    public Touch Area(string id, Box at, bool off = false)
    {
        (var clicked, _item) = _k.Hit("##" + id, X(at.X), Y(at.Y), X(at.Right), Y(at.Bottom), disabled: off);
        return new(clicked, _item.Hovered, _item.Focused && _k.NavVisible);
    }

    /// <summary>For the area asked for last.</summary>
    public bool Tile(Box at, bool chosen, Touch touch) => _k.Tile(X(at.X), Y(at.Y), X(at.Right), Y(at.Bottom), chosen, _item);

    public void Fill(Box at, UiToken colour, float alpha = 1) => Fill(at, _k.TokenColor(colour, alpha));
    public void Fill(Box at, Color colour) => _k.Rect(X(at.X), Y(at.Y), X(at.Right), Y(at.Bottom), colour);
    public void Edge(Box at, UiToken colour, float thick = 1) => _k.Rect(X(at.X), Y(at.Y), X(at.Right), Y(at.Bottom), _k.TokenColor(colour), Math.Max(1, _k.U(thick)));

    public void Say(float x, float y, string text, Lettering how, UiToken ink, float most, TextAlign align = TextAlign.Left)
    {
        var (style, size) = Of(how);
        _k.Text(X(x), Y(y), _k.Fit(text, style, size, _k.U(most)), style, size, ink, align);
    }

    public float Tell(Box at, string text, UiToken ink)
    {
        const float size = 17;
        return _k.Paragraph(X(at.X), Y(at.Y), _k.U(at.W), text, GameTextStyle.UiSecondary, size, ink, Math.Max(1, _k.LinesIn(_k.U(at.H), GameTextStyle.UiSecondary, size, 1.1f)), 1.1f) / _k.Scale;
    }

    public float Long(string text, Lettering how) => _k.Measure(text, Of(how).Style, Of(how).Size).Width / _k.Scale;

    public void Picture(Box at, FxInfo info)
    {
        if (_stills.Cell(info.Name) is { } cell && _stills.Image is { } image)
        {
            _k.At(X(at.X), Y(at.Y));
            _k.Draw.ImagePart(image, _k.U(at.W), _k.U(at.H), cell.U0, cell.V0, cell.U1, cell.V1);
            return;
        }
        // a sequence, or an effect that came after the pictures were made: a mark in the colour of its element
        var colour = info.Tags.Count > 0 && FxTint.Read(info.Tags[0]) is { } own ? own : FxTint.White;
        _k.Diamond(X(at.X + at.W / 2), Y(at.Y + at.H / 2), _k.U(at.H * 0.5f), colour with { A = 90 });
        _k.Diamond(X(at.X + at.W / 2), Y(at.Y + at.H / 2), _k.U(at.H * 0.22f), colour);
    }

    public bool Choice(string id, Box at, ref int index, IReadOnlyList<string> choices)
    {
        _k.Draw.PlaceNextWidget(X(at.X), Y(at.Y), X(at.Right), Y(at.Bottom));
        return _k.Draw.Dropdown("##" + id, ref index, choices);
    }

    public bool Mixer(Box at, ref Color colour)
    {
        _k.At(X(at.X), Y(at.Y));
        return _k.Draw.ColorPicker("mixer", ref colour, default, _k.U(at.W));
    }

    public void Scroll(string id, Box at, float high, Action<ICanvas> draw)
    {
        var body = _k.BeginBody("##" + id, X(at.X), X(at.Right) - _k.U(Rail), Y(at.Y), Y(at.Bottom));
        try { draw(new PanelCanvas(this, body.X0, body.Top, body.Width / _k.Scale, high)); }
        finally { _k.EndBody(body.Top + _k.U(high)); }
    }

    // the room Kiln keeps right of a scrolling body for its rail
    private const float Rail = 14;

    public void Reveal() => _k.Draw.ScrollHere(0.5f);
}
