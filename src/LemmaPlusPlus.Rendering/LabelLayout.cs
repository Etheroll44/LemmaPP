using SkiaSharp;

namespace LemmaPlusPlus.Rendering;

/// <summary>Inline math between dollar signs. All metrics are in the same 64-unit em as plain labels.</summary>
internal sealed class LabelLayout
{
    public const float Em = 64;
    public float Width { get; private set; } = 1;
    public float Height { get; private set; }
    public bool HasFallback { get; private set; }
    private readonly List<(Box Row, float Baseline)> _rows = [];

    // Each box has a baseline at y = 0. Above and Below are positive distances.
    private sealed record Box(float Width, float Above, float Below, Action<SKCanvas, SKFont, SKPaint> Draw)
    {
        public void Place(SKCanvas canvas, SKFont font, SKPaint paint, float x, float y, float scale = 1)
        {
            using var state = new SKAutoCanvasRestore(canvas);
            canvas.Translate(x, y);
            if (scale != 1)
                canvas.Scale(scale, scale);
            Draw(canvas, font, paint);
        }
    }

    public LabelLayout(string text)
    {
        using var font = new SKFont(SKTypeface.Default, Em);
        foreach (var line in text.Split('\n'))
        {
            var row = Line(font, line);
            _rows.Add((row, Height + row.Above));
            Height += row.Above + row.Below;
            Width = Math.Max(Width, row.Width);
        }
    }

    public void Draw(SKCanvas canvas, SKPaint paint)
    {
        using var font = new SKFont(SKTypeface.Default, Em);
        foreach (var (row, baseline) in _rows)
            row.Place(canvas, font, paint, 0, baseline);
    }

    private static Box Text(SKFont font, string value) =>
        new(font.MeasureText(value), Em, 18, (c, f, p) => c.DrawText(value, 0, 0, SKTextAlign.Left, f, p));

    private static Box Join(List<Box> boxes)
    {
        if (boxes.Count == 1)
            return boxes[0];
        return new(boxes.Sum(b => b.Width), boxes.Max(b => b.Above), boxes.Max(b => b.Below), (c, f, p) =>
        {
            float x = 0;
            foreach (var box in boxes)
            {
                box.Place(c, f, p, x, 0);
                x += box.Width;
            }
        });
    }

    private Box Line(SKFont font, string line)
    {
        var boxes = new List<Box>();
        int offset = 0;
        while (line.IndexOf('$', offset) is int start && start >= 0)
        {
            int end = line.IndexOf('$', start + 1);
            if (end < 0)
            {
                HasFallback = true;
                break;
            }
            if (start > offset)
                boxes.Add(Text(font, line[offset..start]));
            try
            {
                boxes.Add(new Formula(font, line[(start + 1)..end]).Read());
            }
            catch (FormatException)
            {
                HasFallback = true;
                // Incomplete or unsupported formulas stay editable and visible verbatim.
                boxes.Add(Text(font, line[start..(end + 1)]));
            }
            offset = end + 1;
        }
        if (offset < line.Length || boxes.Count == 0)
            boxes.Add(Text(font, line[offset..]));
        return Join(boxes);
    }

    private static Box Fraction(Box top, Box bottom)
    {
        const float scale = 0.82f;
        float width = Math.Max(top.Width, bottom.Width) * scale + 16;
        float y1 = -22 - scale * top.Below;
        float y2 = -10 + scale * bottom.Above;
        return new(width, scale * top.Above - y1, y2 + scale * bottom.Below, (c, f, p) =>
        {
            top.Place(c, f, p, (width - scale * top.Width) / 2, y1, scale);
            bottom.Place(c, f, p, (width - scale * bottom.Width) / 2, y2, scale);
            c.DrawRect(2, -18, width - 4, 3.5f, p);
        });
    }

    private static Box Root(Box value) =>
        new(value.Width + 48, value.Above + 10, value.Below + 2, (c, f, p) =>
        {
            value.Place(c, f, p, 40, 0);
            // Draw the radical as a path so the bar spans nested fractions at any zoom.
            float top = -value.Above, foot = value.Below - 9;
            using var path = new SKPath();
            path.MoveTo(2, foot - 27);
            path.LineTo(11, foot - 32);
            path.LineTo(21, foot);
            path.LineTo(35, top);
            path.LineTo(value.Width + 45, top);
            using var pen = new SKPaint { Style = SKPaintStyle.Stroke, StrokeWidth = 3.5f,
                StrokeJoin = SKStrokeJoin.Round, IsAntialias = true, Color = p.Color };
            c.DrawPath(path, pen);
        });

    private static Box Script(Box value, Box? upper, Box? lower)
    {
        const float scale = 0.65f;
        float y1 = Math.Min(-30, 34 - value.Above) - scale * (upper?.Below ?? 0);
        float y2 = Math.Max(4, value.Below - 14) + scale * (lower?.Above ?? 0) - 17;
        return new(value.Width + 4 + scale * Math.Max(upper?.Width ?? 0, lower?.Width ?? 0),
            Math.Max(value.Above, scale * (upper?.Above ?? 0) - y1),
            Math.Max(value.Below, y2 + scale * (lower?.Below ?? 0)), (c, f, p) =>
            {
                value.Draw(c, f, p);
                upper?.Place(c, f, p, value.Width + 2, y1, scale);
                lower?.Place(c, f, p, value.Width + 2, y2, scale);
            });
    }

    private sealed class Formula(SKFont font, string source)
    {
        private int _i;
        private char Next => _i < source.Length ? source[_i] : '\0';

        public Box Read()
        {
            var formula = Group(0);
            if (_i != source.Length)
                throw new FormatException();
            return formula;
        }

        private Box Group(int depth)
        {
            List<Box> boxes = [];
            while (_i < source.Length && Next != '}')
            {
                var atom = Atom(depth);
                if (Next is '^' or '_')
                {
                    Box? upper = null, lower = null;
                    while (Next is '^' or '_')
                    {
                        char op = source[_i++];
                        if (op == '^' && upper is null)
                            upper = Atom(depth + 1);
                        else if (op == '_' && lower is null)
                            lower = Atom(depth + 1);
                        else
                            throw new FormatException();
                    }
                    atom = Script(atom, upper, lower);
                }
                boxes.Add(atom);
            }
            return boxes.Count > 0 ? Join(boxes) : throw new FormatException();
        }

        private Box Atom(int depth)
        {
            if (depth > 16 || Next is '\0' or '}' or '_' or '^')
                throw new FormatException();
            int start = _i;
            char current = source[_i++];
            if (current == '{')
            {
                var group = Group(depth + 1);
                if (Next != '}')
                    throw new FormatException();
                _i++;
                return group;
            }
            if (current != '\\')
            {
                if (char.IsSurrogatePair(current, Next))
                    _i++;
                return Text(font, current == '-' ? "−" : source[start.._i]);
            }
            int command = _i;
            while (char.IsAsciiLetter(Next))
                _i++;
            string name = source[command.._i];
            if (name is "frac" or "dfrac" or "tfrac" or "sqrt")
            {
                var first = Argument(depth);
                return name == "sqrt" ? Root(first) : Fraction(first, Argument(depth));
            }
            return Text(font, name switch
            {
                "lvert" or "rvert" or "vert" or "mid" => "|", "circ" => "°", "ldots" or "dots" => "…",
                "perp" => "⊥", "parallel" => "∥", "triangle" => "△", "sim" => "∼",
                "forall" => "∀", "exists" => "∃", "emptyset" => "∅", "subset" => "⊂", "subseteq" => "⊆",
                "arcsin" or "arccos" or "arctan" or "min" or "max" or "lg" => name + " ",
                "pm" => "±", "mp" => "∓", "cdot" => "·", "times" => "×", "div" => "÷",
                "le" or "leq" => "≤", "ge" or "geq" => "≥", "ne" or "neq" => "≠",
                "approx" => "≈", "equiv" => "≡", "infty" => "∞", "sum" => "∑", "prod" => "∏",
                "int" => "∫", "partial" => "∂", "to" or "rightarrow" => "→", "Rightarrow" => "⇒",
                "in" => "∈", "notin" => "∉", "cup" => "∪", "cap" => "∩", "angle" => "∠",
                "sin" or "cos" or "tan" or "cot" or "log" or "ln" or "lim" or "exp" => name + " ",
                "alpha" => "α", "beta" => "β", "gamma" => "γ", "delta" => "δ", "epsilon" => "ε",
                "zeta" => "ζ", "eta" => "η", "theta" => "θ", "iota" => "ι", "kappa" => "κ",
                "lambda" => "λ", "mu" => "μ", "nu" => "ν", "xi" => "ξ", "omicron" => "ο",
                "pi" => "π", "rho" => "ρ", "sigma" => "σ", "tau" => "τ", "upsilon" => "υ",
                "phi" => "φ", "chi" => "χ", "psi" => "ψ", "omega" => "ω",
                "Gamma" => "Γ", "Delta" => "Δ", "Theta" => "Θ", "Lambda" => "Λ", "Xi" => "Ξ",
                "Pi" => "Π", "Sigma" => "Σ", "Upsilon" => "Υ", "Phi" => "Φ", "Psi" => "Ψ",
                "Omega" => "Ω", _ => throw new FormatException()
            });
        }

        private Box Argument(int depth)
        {
            while (Next == ' ')
                _i++;
            return Next == '{' ? Atom(depth + 1) : throw new FormatException();
        }
    }
}
