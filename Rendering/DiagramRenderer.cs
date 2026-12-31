/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-Map (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using Avalonia;
using Avalonia.Media;
using System.Globalization;
using SiaGlobe.UI.Kit.Theming;
using SiaPLC.Map.Models;
using SiaPLC.Map.Services;

namespace SiaPLC.Map.Rendering;

/// <summary>Геометрия стрелок и общий рендер тематической схемы. Ничего не исполняет и не генерирует код.</summary>
public static class DiagramRenderer
{
    public static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

    public static Typeface Face(SiaThemeSpec t, bool bold = false, bool mono = false) =>
        new(new FontFamily(mono ? t.Monospace : t.UiFont), FontStyle.Normal, bold ? FontWeight.Bold : FontWeight.Normal);

    public static IBrush Solid(string color) => new SolidColorBrush(Color.Parse(color));

    public static Color AccentColor(SiaThemeSpec t, string accent) => accent switch
    {
        "blue" => Color.Parse(t.Blue),
        "green" => Color.Parse(t.Green),
        "red" => Color.Parse(t.Alarm),
        "purple" => Mix(Color.Parse(t.Accent), Color.Parse(t.Blue), 0.55),
        "muted" => Color.Parse(t.Muted),
        _ => Color.Parse(t.Accent),
    };

    public static Color Mix(Color a, Color b, double amount)
    {
        byte m(byte x, byte y) => (byte)Math.Round(x * (1 - amount) + y * amount);
        return Color.FromArgb(m(a.A, b.A), m(a.R, b.R), m(a.G, b.G), m(a.B, b.B));
    }

    public static IBrush Alpha(Color c, byte a) => new SolidColorBrush(Color.FromArgb(a, c.R, c.G, c.B));
    public static IBrush Alpha(string color, byte a) => Alpha(Color.Parse(color), a);
    public static Color OnColor(Color background) =>
        (0.299 * background.R + 0.587 * background.G + 0.114 * background.B) > 155
            ? Color.Parse("#101820") : Color.Parse("#FFFFFF");

    public static FormattedText Text(string text, Typeface face, double size, IBrush brush) =>
        new(text ?? "", Culture, FlowDirection.LeftToRight, face, Math.Max(1, size), brush);

    public static double Width(string text, Typeface face, double size)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        return Text(text, face, size, Brushes.Black).Width;
    }

    public static List<string> Wrap(string? text, Typeface face, double size, double maxWidth)
    {
        var lines = new List<string>();
        foreach (string paragraph in (text ?? "").Replace("\r", "").Split('\n'))
        {
            if (paragraph.Length == 0) { lines.Add(""); continue; }
            string current = "";
            foreach (string word in paragraph.Split(' '))
            {
                string candidate = current.Length == 0 ? word : current + " " + word;
                if (current.Length > 0 && Width(candidate, face, size) > maxWidth)
                {
                    lines.Add(current);
                    current = word;
                }
                else current = candidate;
            }
            if (current.Length > 0) lines.Add(current);
        }
        return lines.Count == 0 ? new List<string> { "" } : lines;
    }

    public static void DrawBlockText(DrawingContext ctx, string? text, Typeface face, double size, IBrush brush,
        double x, double y, double width, double lineFactor = 1.42, double maxHeight = double.PositiveInfinity)
    {
        if (string.IsNullOrEmpty(text)) return;
        double step = size * lineFactor;
        foreach (string line in Wrap(text, face, size, width))
        {
            if (y + size * 1.24 > maxHeight + 0.5) break;
            ctx.DrawText(Text(line, face, size, brush), new Point(x, y));
            y += step;
        }
    }

    /// <summary>Подбирает размер текста, чтобы он целиком поместился в карточку в любой палитре и с любым шрифтом темы.</summary>
    public static double FitSize(string? text, SiaThemeSpec t, double desired, double width, double available, double lineFactor, bool bold = false)
    {
        if (string.IsNullOrEmpty(text) || width <= 4 || available <= 4) return desired;
        var face = Face(t, bold);
        for (double size = desired; size >= 10; size -= 0.5)
        {
            int count = Wrap(text, face, size, width).Count;
            if (count * size * lineFactor <= available + 0.5) return size;
        }
        return 10;
    }

    public static Rect Bounds(MapNode n) => new(n.X, n.Y, n.W, n.H);
    public static Point Center(MapNode n) => new(n.X + n.W / 2, n.Y + n.H / 2);
    public static MapNode? Find(MapDocument doc, string id) => doc.Nodes.FirstOrDefault(n => n.Id == id);

    public static Point Port(MapNode n, string side)
    {
        return side switch
        {
            "left" => new Point(n.X, n.Y + n.H / 2),
            "right" => new Point(n.X + n.W, n.Y + n.H / 2),
            "top" => new Point(n.X + n.W / 2, n.Y),
            "bottom" => new Point(n.X + n.W / 2, n.Y + n.H),
            _ => Center(n),
        };
    }

    /// <summary>Центр круглого вывода FBD на левой или правой стороне карточки.</summary>
    public static Point PinPort(MapNode n, string side, int index)
    {
        if (!FbdSettings.IsFbdKind(n.Kind) || side is not ("left" or "right")) return Port(n, side);
        int count = side == "left" ? FbdSettings.LeftPins(n) : FbdSettings.RightPins(n);
        if (count <= 0) return Port(n, side);
        return new Point(side == "left" ? n.X : n.X + n.W, FbdSettings.PinY(n, Math.Clamp(index, 0, count - 1), count));
    }

    /// <summary>
    /// Точка острия входящей стрелки: снаружи кружка, с зазором до его внешнего края.
    /// Номер вывода и привязка остаются прежними — смещается только кончик наконечника.
    /// </summary>
    public static Point PinApproach(MapNode n, string side, int index)
    {
        var center = PinPort(n, side, index);
        if (!FbdSettings.IsFbdKind(n.Kind) || side is not ("left" or "right")) return center;
        double dx = FbdSettings.PinTargetOffset(n);
        return new Point(side == "left" ? center.X - dx : center.X + dx, center.Y);
    }

    /// <summary>Ближайший круглый вывод FBD в пределах радиуса попадания; координаты — в единицах документа.</summary>
    public static (string side, int index)? HitFbdPin(MapNode n, Point p, double tolerance)
    {
        if (!FbdSettings.IsFbdKind(n.Kind)) return null;
        (string side, int index)? best = null;
        double bestDistance = Math.Max(tolerance, FbdSettings.PinRadius(n) + 2);
        for (int i = 0; i < FbdSettings.LeftPins(n); i++)
        {
            var pt = PinPort(n, "left", i);
            double d = Math.Sqrt((p.X - pt.X) * (p.X - pt.X) + (p.Y - pt.Y) * (p.Y - pt.Y));
            if (d <= bestDistance) { bestDistance = d; best = ("left", i); }
        }
        for (int i = 0; i < FbdSettings.RightPins(n); i++)
        {
            var pt = PinPort(n, "right", i);
            double d = Math.Sqrt((p.X - pt.X) * (p.X - pt.X) + (p.Y - pt.Y) * (p.Y - pt.Y));
            if (d <= bestDistance) { bestDistance = d; best = ("right", i); }
        }
        return best;
    }

    private static bool IsHorizontal(string side) => side is "left" or "right";

    public static List<Point> Route(MapDocument doc, MapLink link)
    {
        var a = Find(doc, link.From);
        var b = Find(doc, link.To);
        if (a is null || b is null) return new();
        string from = link.FromSide, to = link.ToSide;
        var ac = Center(a); var bc = Center(b);
        bool autoHorizontal = Math.Abs(bc.X - ac.X) >= Math.Abs(bc.Y - ac.Y);
        if (from == "auto" && to == "auto")
        {
            if (autoHorizontal) { from = bc.X >= ac.X ? "right" : "left"; to = bc.X >= ac.X ? "left" : "right"; }
            else { from = bc.Y >= ac.Y ? "bottom" : "top"; to = bc.Y >= ac.Y ? "top" : "bottom"; }
        }
        else
        {
            if (from == "auto") from = autoHorizontal ? (bc.X >= ac.X ? "right" : "left") : (bc.Y >= ac.Y ? "bottom" : "top");
            if (to == "auto") to = autoHorizontal ? (bc.X >= ac.X ? "left" : "right") : (bc.Y >= ac.Y ? "top" : "bottom");
        }
        var p1 = link.FromPin is int fp && FbdSettings.IsFbdKind(a.Kind) ? PinPort(a, from, fp) : Port(a, from);
        var p2 = link.ToPin is int tp && FbdSettings.IsFbdKind(b.Kind) ? PinApproach(b, to, tp) : Port(b, to);
        var direct = SimpleRoute(p1, p2, from, to);
        var v1 = Outward(from); var v2 = Outward(to);
        // Сначала пробуем обойти карточки с комфортным зазором; в тесной раскладке
        // уменьшаем его, но никогда не пускаем линию сквозь блок.
        foreach (double clearance in new[] { 16d, 10d, 6d, 3d })
        {
            // Перед наконечником оставляем прямой подход: изгиб не должен попадать в его основание.
            var around = RouteAroundCards(doc, a, b, p1, p2, v1, v2, clearance, Math.Max(80, clearance + 2));
            if (around is not null) return around;
        }
        // В очень тесной схеме длинный подход не помещается: сохраняем прежнюю трассу,
        // а DrawLink сам уменьшит наконечник, оставив прямую часть перед ним.
        foreach (double clearance in new[] { 16d, 10d, 6d, 3d })
        {
            var around = RouteAroundCards(doc, a, b, p1, p2, v1, v2, clearance, clearance + 2);
            if (around is not null) return around;
        }
        return direct;
    }

    private static List<Point> SimpleRoute(Point p1, Point p2, string from, string to)
    {
        var points = new List<Point> { p1 };
        bool h1 = IsHorizontal(from), h2 = IsHorizontal(to);
        if (h1 && h2)
        {
            double mid = (p1.X + p2.X) / 2;
            if (Math.Abs(p1.Y - p2.Y) > 1)
            {
                if (Math.Abs(mid - p1.X) < 2 && Math.Abs(mid - p2.X) < 2) mid = (p1.X + p2.X) / 2;
                points.Add(new Point(mid, p1.Y)); points.Add(new Point(mid, p2.Y));
            }
        }
        else if (!h1 && !h2)
        {
            double mid = (p1.Y + p2.Y) / 2;
            if (Math.Abs(p1.X - p2.X) > 1)
            {
                points.Add(new Point(p1.X, mid)); points.Add(new Point(p2.X, mid));
            }
        }
        else if (h1)
        {
            // Сначала горизонтально до координаты X конца, затем вертикально.
            points.Add(new Point(p2.X, p1.Y));
        }
        else
        {
            points.Add(new Point(p1.X, p2.Y));
        }
        if (points[^1] != p2) points.Add(p2);
        return points;
    }

    private static (double dx, double dy) Outward(string side) => side switch
    {
        "left" => (-1, 0), "right" => (1, 0), "top" => (0, -1), "bottom" => (0, 1), _ => (0, 0),
    };

    private static Rect Inflate(Rect r, double by) => new(r.X - by, r.Y - by, r.Width + by * 2, r.Height + by * 2);

    // Изгиб дороже небольшого обхода: так трасса остаётся спокойной, а не «лесенкой».
    private const double BendPenalty = 28;
    private const double CoordEpsilon = 1e-7;

    private static List<double> DistinctCoordinates(IEnumerable<double> source)
    {
        var result = new List<double>();
        foreach (double v in source.OrderBy(v => v))
            if (result.Count == 0 || Math.Abs(result[^1] - v) > 1e-6) result.Add(v);
        return result;
    }

    private static int NearestCoordinate(IReadOnlyList<double> values, double target)
    {
        int best = 0;
        for (int i = 1; i < values.Count; i++)
            if (Math.Abs(values[i] - target) < Math.Abs(values[best] - target)) best = i;
        return best;
    }

    private static bool SegmentBlocked(IReadOnlyList<Rect> obstacles, Point a, Point b)
    {
        double minX = Math.Min(a.X, b.X), maxX = Math.Max(a.X, b.X);
        double minY = Math.Min(a.Y, b.Y), maxY = Math.Max(a.Y, b.Y);
        bool horizontal = Math.Abs(a.Y - b.Y) < CoordEpsilon;
        bool vertical = Math.Abs(a.X - b.X) < CoordEpsilon;
        if (!horizontal && !vertical) return true;
        foreach (var r in obstacles)
        {
            double right = r.X + r.Width, bottom = r.Y + r.Height;
            if (horizontal)
            {
                if (a.Y > r.Y + CoordEpsilon && a.Y < bottom - CoordEpsilon &&
                    maxX > r.X + CoordEpsilon && minX < right - CoordEpsilon) return true;
            }
            else if (a.X > r.X + CoordEpsilon && a.X < right - CoordEpsilon &&
                     maxY > r.Y + CoordEpsilon && minY < bottom - CoordEpsilon) return true;
        }
        return false;
    }

    private static bool SamePoint(Point a, Point b) => Math.Abs(a.X - b.X) < 1e-6 && Math.Abs(a.Y - b.Y) < 1e-6;

    private static List<Point> SimplifyRoute(List<Point> points)
    {
        var result = new List<Point>();
        foreach (var p in points)
        {
            if (result.Count > 0 && SamePoint(result[^1], p)) continue;
            while (result.Count >= 2)
            {
                var a = result[^2]; var b = result[^1];
                bool sameX = Math.Abs(a.X - b.X) < CoordEpsilon && Math.Abs(b.X - p.X) < CoordEpsilon;
                bool sameY = Math.Abs(a.Y - b.Y) < CoordEpsilon && Math.Abs(b.Y - p.Y) < CoordEpsilon;
                if (!sameX && !sameY) break;
                result.RemoveAt(result.Count - 1);
            }
            result.Add(p);
        }
        return result;
    }

    /// <summary>Проверка трассы для автотеста: ни один отрезок не заходит внутрь карточки.</summary>
    public static bool CrossesCardInterior(MapDocument doc, MapLink link, IReadOnlyList<Point>? points = null)
        => FirstCardCrossing(doc, link, points) is not null;

    public static string? FirstCardCrossing(MapDocument doc, MapLink link, IReadOnlyList<Point>? points = null)
    {
        var pts = points ?? Route(doc, link);
        foreach (var n in doc.Nodes)
        {
            if (n.Kind == "container" && n.Id != link.From && n.Id != link.To) continue;
            var r = Bounds(n);
            for (int i = 0; i + 1 < pts.Count; i++)
                if (SegmentBlocked(new[] { r }, pts[i], pts[i + 1])) return n.Id + "@" + i + "(" + pts[i].X.ToString("0.#") + "," + pts[i].Y.ToString("0.#") + "->" + pts[i + 1].X.ToString("0.#") + "," + pts[i + 1].Y.ToString("0.#") + ")";
        }
        return null;
    }

    private static List<Point>? RouteAroundCards(MapDocument doc, MapNode source, MapNode target,
        Point p1, Point p2, (double dx, double dy) v1, (double dx, double dy) v2, double clearance, double endStub)
    {
        // Контейнер — общая рамка для своих карточек, а не препятствие внутри неё.
        // Его учитываем только когда он сам является началом или концом стрелки.
        var inflated = new List<Rect>();
        var otherThanSource = new List<Rect>();
        var otherThanTarget = new List<Rect>();
        foreach (var n in doc.Nodes)
        {
            if (n.Kind == "container" && n.Id != source.Id && n.Id != target.Id) continue;
            var r = Inflate(Bounds(n), clearance);
            inflated.Add(r);
            if (n.Id != source.Id) otherThanSource.Add(r);
            if (n.Id != target.Id) otherThanTarget.Add(r);
        }
        double stub = clearance + 2;
        var e1 = new Point(p1.X + v1.dx * stub, p1.Y + v1.dy * stub);
        var e2 = new Point(p2.X + v2.dx * endStub, p2.Y + v2.dy * endStub);
        // Вывод из порта законно проходит через раздвинутую рамку своей карточки,
        // но не имеет права задеть любую другую.
        if (SegmentBlocked(otherThanSource, p1, e1) || SegmentBlocked(otherThanTarget, p2, e2)) return null;

        // Достаточные координаты ортогонального лабиринта: линии портов и все стороны
        // раздвинутых препятствий. Пересечения этих линий образуют свободные коридоры.
        var xs = new List<double> { e1.X, e2.X };
        var ys = new List<double> { e1.Y, e2.Y };
        foreach (var r in inflated)
        {
            xs.Add(r.X); xs.Add(r.X + r.Width);
            ys.Add(r.Y); ys.Add(r.Y + r.Height);
        }
        xs = DistinctCoordinates(xs); ys = DistinctCoordinates(ys);
        int nx = xs.Count, ny = ys.Count, total = nx * ny;
        int ix1 = NearestCoordinate(xs, e1.X), iy1 = NearestCoordinate(ys, e1.Y);
        int ix2 = NearestCoordinate(xs, e2.X), iy2 = NearestCoordinate(ys, e2.Y);
        int start = iy1 * nx + ix1, goal = iy2 * nx + ix2;
        var best = new double[total, 3];
        var prevNode = new int[total, 3];
        var prevDir = new int[total, 3];
        for (int i = 0; i < total; i++)
            for (int d = 0; d < 3; d++) { best[i, d] = double.PositiveInfinity; prevNode[i, d] = -1; prevDir[i, d] = -1; }
        var queue = new PriorityQueue<(int node, int dir), double>();
        best[start, 0] = 0; queue.Enqueue((start, 0), 0);
        int goalDir = -1;
        int[] dx = { -1, 1, 0, 0 }, dy = { 0, 0, -1, 1 };
        while (queue.TryDequeue(out var state, out double dist))
        {
            if (dist > best[state.node, state.dir] + 1e-9) continue;
            if (state.node == goal) { goalDir = state.dir; break; }
            int ix = state.node % nx, iy = state.node / nx;
            for (int k = 0; k < 4; k++)
            {
                int x2 = ix + dx[k], y2 = iy + dy[k];
                if (x2 < 0 || x2 >= nx || y2 < 0 || y2 >= ny) continue;
                int next = y2 * nx + x2;
                var a = new Point(xs[ix], ys[iy]); var b = new Point(xs[x2], ys[y2]);
                if (SegmentBlocked(inflated, a, b)) continue;
                int dir = k < 2 ? 1 : 2;
                double step = Math.Abs(b.X - a.X) + Math.Abs(b.Y - a.Y);
                if (step < CoordEpsilon) continue;
                double cost = dist + step + (state.dir != 0 && state.dir != dir ? BendPenalty : 0);
                if (cost + 1e-9 >= best[next, dir]) continue;
                best[next, dir] = cost; prevNode[next, dir] = state.node; prevDir[next, dir] = state.dir;
                queue.Enqueue((next, dir), cost);
            }
        }
        if (goalDir < 0) return null;
        var trail = new List<Point>();
        int cn = goal, cd = goalDir;
        while (cn >= 0)
        {
            trail.Add(new Point(xs[cn % nx], ys[cn / nx]));
            int pn = prevNode[cn, cd], pd = prevDir[cn, cd];
            cn = pn; cd = pd;
        }
        trail.Reverse();
        var all = new List<Point> { p1 };
        all.AddRange(trail);
        all.Add(p2);
        var route = SimplifyRoute(all);
        // Страховка: результат обязан быть чистым относительно настоящих границ карточек.
        if (CrossesCardInterior(doc, new MapLink { From = source.Id, To = target.Id }, route)) return null;
        return route;
    }

    public static double DistanceToSegment(Point p, Point a, Point b)
    {
        double dx = b.X - a.X, dy = b.Y - a.Y;
        if (dx == 0 && dy == 0) return Math.Sqrt((p.X - a.X) * (p.X - a.X) + (p.Y - a.Y) * (p.Y - a.Y));
        double t = Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / (dx * dx + dy * dy), 0, 1);
        double x = a.X + t * dx, y = a.Y + t * dy;
        return Math.Sqrt((p.X - x) * (p.X - x) + (p.Y - y) * (p.Y - y));
    }

    public static (double distance, string? linkId) HitLink(MapDocument doc, Point p, double tolerance)
    {
        double best = tolerance; string? id = null;
        foreach (var link in doc.Links)
        {
            var pts = Route(doc, link);
            for (int i = 0; i + 1 < pts.Count; i++)
            {
                double d = DistanceToSegment(p, pts[i], pts[i + 1]);
                if (d < best) { best = d; id = link.Id; }
            }
        }
        return (best, id);
    }

    public static void Draw(DrawingContext ctx, MapDocument doc, SiaThemeSpec t, string themeName,
        IReadOnlySet<string>? selected = null, string? selectedLink = null, bool grid = false, bool handles = true,
        string? linkSource = null)
    {
        var bounds = new Rect(0, 0, doc.Width, doc.Height);
        ctx.DrawRectangle(Solid(t.Bg), null, bounds);
        if (grid && doc.Grid >= 4)
        {
            var gpen = new Pen(Alpha(t.Line, 75), 1);
            for (double x = 0; x <= doc.Width; x += doc.Grid)
                ctx.DrawLine(gpen, new Point(x, 0), new Point(x, doc.Height));
            for (double y = 0; y <= doc.Height; y += doc.Grid)
                ctx.DrawLine(gpen, new Point(0, y), new Point(doc.Width, y));
        }
        var containers = doc.Nodes.Where(n => n.Kind == "container").ToList();
        var rest = doc.Nodes.Where(n => n.Kind != "container").ToList();
        foreach (var n in containers) DrawNode(ctx, n, t, doc);
        // Выбранная стрелка рисуется последней: её подсветка не теряется под соседними линиями.
        foreach (var link in doc.Links.Where(l => l.Id != selectedLink)) DrawLink(ctx, doc, link, t, false);
        var selectedConnector = selectedLink is null ? null : doc.Links.FirstOrDefault(l => l.Id == selectedLink);
        if (selectedConnector is not null) DrawLink(ctx, doc, selectedConnector, t, true);
        foreach (var n in rest) DrawNode(ctx, n, t, doc);

        if (selected is not null)
        {
            foreach (var n in doc.Nodes.Where(n => selected.Contains(n.Id)))
            {
                var pen = new Pen(Solid(t.AccentHover), 2.4, dashStyle: new DashStyle(new double[] { 6, 4 }, 0));
                var b0 = Bounds(n);
                ctx.DrawRectangle(null, pen, new RoundedRect(new Rect(b0.X - 2, b0.Y - 2, b0.Width + 4, b0.Height + 4), n.Kind == "chip" || n.Kind == "badge" ? n.H / 2 + 2 : 10));
                if (handles)
                {
                    var r = new Rect(n.X + n.W - 7, n.Y + n.H - 7, 14, 14);
                    ctx.DrawRectangle(Solid(t.Panel), new Pen(Solid(t.AccentHover), 2), new RoundedRect(r, 3));
                }
            }
        }

        // Двойной клик выбрал исходную карточку: внутренний сплошной контур отличает её
        // от обычного выделения и говорит, что теперь нужно указать другой блок.
        if (!string.IsNullOrEmpty(linkSource))
        {
            var source = doc.Nodes.FirstOrDefault(n => n.Id == linkSource);
            if (source is not null)
            {
                var accent = Color.Parse(t.Accent);
                var b1 = Bounds(source);
                double inset = Math.Min(5, Math.Max(2, Math.Min(b1.Width, b1.Height) * 0.12));
                double radius = source.Kind is "chip" or "badge" ? source.H / 2 : source.Kind == "container" ? 20 : 12;
                var inner = new Rect(b1.X + inset, b1.Y + inset, Math.Max(0, b1.Width - inset * 2), Math.Max(0, b1.Height - inset * 2));
                ctx.DrawRectangle(new SolidColorBrush(Color.FromArgb(24, accent.R, accent.G, accent.B)),
                    new Pen(new SolidColorBrush(accent), 2.8), new RoundedRect(inner, Math.Max(2, radius - inset)));
            }
        }
    }

    private static void DrawNode(DrawingContext ctx, MapNode n, SiaThemeSpec t, MapDocument doc)
    {
        var rect = Bounds(n);
        var c = AccentColor(t, n.Accent);
        var accent = new SolidColorBrush(c);
        var soft = Alpha(c, t.Id == "vectra-9" || t.Id == "qubit-11" ? (byte)44 : (byte)28);
        var titleBrush = new SolidColorBrush(n.Accent == "muted" ? Color.Parse(t.Muted) : c);
        var textBrush = Solid(t.Text);
        var muted = Solid(t.Muted);
        switch (n.Kind)
        {
            case "container":
            {
                ctx.DrawRectangle(new SolidColorBrush(Color.FromArgb(24, 0, 0, 0)), null, new RoundedRect(new Rect(n.X, n.Y + 5, n.W, n.H), 22));
                ctx.DrawRectangle(Alpha(t.Panel, 232), new Pen(Alpha(c, 110), 1.5), new RoundedRect(rect, 20));
                double size = n.TitleSize > 0 ? n.TitleSize : 32;
                double tx = n.X + 34, ty = n.Y + 24;
                ctx.DrawText(Text(n.Title, Face(t, true), size, titleBrush), new Point(tx, ty));
                if (!string.IsNullOrWhiteSpace(n.Badge))
                {
                    var b = Text(n.Badge, Face(t, true), FontSizing.EffectiveLabel(n), titleBrush);
                    double bw = b.Width + 34, bh = Math.Max(34, b.Height + 12);
                    var br = new Rect(n.X + n.W - bw - 28, n.Y + 45 - bh / 2, bw, bh);
                    ctx.DrawRectangle(soft, null, new RoundedRect(br, bh / 2));
                    ctx.DrawText(b, new Point(br.X + 17, br.Y + (bh - b.Height) / 2));
                }
                break;
            }
            case "chip":
            {
                ctx.DrawRectangle(soft, new Pen(Alpha(c, 55), 1), new RoundedRect(rect, n.H / 2));
                double dot = 4;
                ctx.DrawEllipse(accent, null, new Point(n.X + 17, n.Y + n.H / 2), dot, dot);
                double size = n.TitleSize > 0 ? n.TitleSize : 15;
                var ft = Text(n.Title, Face(t, true), size, titleBrush);
                ctx.DrawText(ft, new Point(n.X + 29, n.Y + (n.H - ft.Height) / 2));
                break;
            }
            case "badge":
            {
                ctx.DrawRectangle(accent, null, new RoundedRect(rect, n.H / 2));
                double size = n.TitleSize > 0 ? n.TitleSize : 14;
                var ft = Text(n.Title, Face(t, true), size, new SolidColorBrush(OnColor(c)));
                ctx.DrawText(ft, new Point(n.X + (n.W - ft.Width) / 2, n.Y + (n.H - ft.Height) / 2));
                break;
            }
            case "heading":
            {
                double size = n.TitleSize > 0 ? n.TitleSize : 17;
                var face = Face(t, true);
                var ft = Text(n.Title, face, size, titleBrush);
                ctx.DrawText(ft, new Point(n.X, n.Y + (n.H - ft.Height) / 2));
                double sx = n.X + ft.Width + 15, sy = n.Y + n.H / 2;
                if (sx < n.X + n.W - 8)
                    ctx.DrawLine(new Pen(Alpha(c, 150), 1.4), new Point(sx, sy), new Point(n.X + n.W, sy));
                break;
            }
            case "note":
            {
                double size = n.BodySize > 0 ? n.BodySize : 16;
                size = FitSize(n.Body, t, size, n.W, n.H, 1.38);
                var brush = n.Accent == "muted" ? muted : textBrush;
                DrawBlockText(ctx, n.Body.Length > 0 ? n.Body : n.Title, Face(t), size, brush, n.X, n.Y, n.W, 1.38, n.Y + n.H);
                if (n.Accent != "muted" && string.IsNullOrEmpty(n.Body))
                    ctx.DrawText(Text(n.Title, Face(t, true), size, titleBrush), new Point(n.X, n.Y));
                break;
            }
            case "role":
            {
                DrawShadow(ctx, rect, 16);
                ctx.DrawRectangle(Solid(t.Panel), new Pen(Solid(t.Line), 1), new RoundedRect(rect, 16));
                ctx.DrawRectangle(accent, null, new RoundedRect(new Rect(n.X + 16, n.Y + 23, 5, 40), 2.5));
                double tx = n.X + 35, tw = n.W - 58;
                double ts = n.TitleSize > 0 ? n.TitleSize : 24;
                ctx.DrawText(Text(n.Title, Face(t, true), ts, textBrush), new Point(tx, n.Y + 21));
                double by = n.Y + 21 + ts * 1.52;
                double labelSize = FontSizing.EffectiveLabel(n);
                double limit = n.Y + n.H - (string.IsNullOrWhiteSpace(n.Footer) ? 16 : Math.Max(36, labelSize * 1.25 + 16));
                double bs = n.BodySize > 0 ? n.BodySize : 16;
                bs = FitSize(n.Body, t, bs, tw, limit - by, 1.43);
                DrawBlockText(ctx, n.Body, Face(t), bs, textBrush, tx, by, tw, 1.43, limit);
                if (!string.IsNullOrWhiteSpace(n.Footer))
                {
                    var footer = Text(n.Footer, Face(t, true), labelSize, titleBrush);
                    ctx.DrawText(footer, new Point(tx, n.Y + n.H - 12 - footer.Height));
                }
                break;
            }
            case "arrow":
            {
                // Отдельный графический указатель — обычный перетаскиваемый элемент, не связь.
                double inset = Math.Min(18, n.W * 0.09);
                double tail = n.X + inset, tip = n.X + n.W - inset;
                double head = Math.Min(26, Math.Max(12, n.H * 0.38));
                bool hasTitle = !string.IsNullOrWhiteSpace(n.Title);
                double cy = hasTitle ? n.Y + n.H * 0.67 : n.Y + n.H / 2;
                var shaft = new Pen(accent, Math.Max(3, Math.Min(6, n.H * 0.085)), lineJoin: PenLineJoin.Round, lineCap: PenLineCap.Round);
                ctx.DrawLine(shaft, new Point(tail, cy), new Point(tip - 3, cy));
                var g = new StreamGeometry();
                using (var gc = g.Open())
                {
                    gc.BeginFigure(new Point(tip, cy), true);
                    gc.LineTo(new Point(tip - head, cy - head * 0.58));
                    gc.LineTo(new Point(tip - head, cy + head * 0.58));
                    gc.EndFigure(true);
                }
                ctx.DrawGeometry(accent, null, g);
                if (hasTitle)
                {
                    double size = n.TitleSize > 0 ? n.TitleSize : 15;
                    var ft = Text(n.Title, Face(t, true), size, titleBrush);
                    ctx.DrawText(ft, new Point(n.X + (n.W - ft.Width) / 2, n.Y + Math.Max(3, (n.H - head) * 0.16)));
                }
                break;
            }
            case "fbd":
            case "fbd-and":
            case "fbd-or":
            case "fbd-not":
            {
                DrawFbdNode(ctx, n, t);
                break;
            }
            case "stage":
            case "card":
            default:
            {
                DrawShadow(ctx, rect, n.Kind == "stage" ? 15 : 12);
                ctx.DrawRectangle(Solid(t.Panel), new Pen(Solid(t.Line), 1), new RoundedRect(rect, n.Kind == "stage" ? 15 : 12));
                double pad = 20;
                // Верхняя акцентная черта у обычной карточки; у этапа — ещё и мягкая полоса.
                ctx.DrawRectangle(accent, null, new RoundedRect(new Rect(n.X + pad, n.Y + 17, 36, 5), 2.5));
                if (n.Kind == "stage") ctx.DrawRectangle(soft, null, new RoundedRect(new Rect(n.X + 1, n.Y + 29, 4, n.H - 56), 2));
                double ts = n.TitleSize > 0 ? n.TitleSize : (n.Kind == "stage" ? 21 : 19);
                double tx = n.X + pad, tw = n.W - pad * 2;
                var titleFace = Face(t, true);
                double ty = n.Y + 35;
                ctx.DrawText(Text(n.Title, titleFace, ts, titleBrush), new Point(tx, ty));
                double bs = n.BodySize > 0 ? n.BodySize : 16;
                double by = ty + ts * 1.55 + 6;
                double labelSize = FontSizing.EffectiveLabel(n);
                double limit = n.Y + n.H - (string.IsNullOrWhiteSpace(n.Footer) ? 4 : Math.Max(36, labelSize * 1.25 + 16));
                bs = FitSize(n.Body, t, bs, tw, limit - by, 1.44);
                DrawBlockText(ctx, n.Body, Face(t), bs, textBrush, tx, by, tw, 1.44, limit);
                if (!string.IsNullOrWhiteSpace(n.Footer))
                {
                    var footer = Text(n.Footer, Face(t, true), labelSize, titleBrush);
                    ctx.DrawText(footer, new Point(tx, n.Y + n.H - 13 - footer.Height));
                }
                break;
            }
        }
    }

    /// <summary>
    /// Универсальная визуальная имитация FBD: количество выводов, подписи и размеры берутся из свойств блока.
    /// Это только рисунок для документации, не исполняемая логика.
    /// </summary>
    private static void DrawFbdNode(DrawingContext ctx, MapNode n, SiaThemeSpec t)
    {
        var rect = Bounds(n);
        var c = AccentColor(t, n.Accent);
        var accent = new SolidColorBrush(c);
        var soft = Alpha(c, t.Id == "vectra-9" || t.Id == "qubit-11" ? (byte)44 : (byte)28);
        var pinBrush = new SolidColorBrush(Color.FromArgb(215, c.R, c.G, c.B));
        DrawShadow(ctx, rect, 14);
        ctx.DrawRectangle(soft, new Pen(accent, 2), new RoundedRect(rect, 16));
        double lead = Math.Min(Math.Max(24, n.W * 0.2), 44);
        var pinPen = new Pen(pinBrush, FbdSettings.PinStroke, lineJoin: PenLineJoin.Round, lineCap: PenLineCap.Round);
        double pinRadius = FbdSettings.PinRadius(n);
        double pinLabelSize = FontSizing.EffectiveLabel(n);
        int leftCount = FbdSettings.LeftPins(n), rightCount = FbdSettings.RightPins(n);

        void DrawPins(int count, string? labels, bool left)
        {
            if (count <= 0) return;
            for (int i = 0; i < count; i++)
            {
                double y = FbdSettings.PinY(n, i, count);
                double edgeX = left ? n.X : n.X + n.W;
                double endX = left ? n.X + lead : n.X + n.W - lead;
                ctx.DrawLine(pinPen, new Point(edgeX, y), new Point(endX, y));
                // Контактная площадка как у порта FBD: крупный пустой кружок на кромке блока.
                ctx.DrawEllipse(Solid(t.Bg), new Pen(accent, FbdSettings.PinStroke), new Point(edgeX, y), pinRadius, pinRadius);
                string caption = FbdSettings.LabelAt(labels, i);
                if (string.IsNullOrWhiteSpace(caption)) continue;
                var ft = Text(caption, Face(t, true), pinLabelSize, new SolidColorBrush(c));
                double tx = left ? endX + 10 : endX - 10 - ft.Width;
                ctx.DrawText(ft, new Point(tx, y - ft.Height / 2));
            }
        }

        DrawPins(leftCount, n.FbdLeftLabels, true);
        DrawPins(rightCount, n.FbdRightLabels, false);
        if (!string.IsNullOrWhiteSpace(n.Title))
        {
            double ts = n.TitleSize > 0 ? n.TitleSize : 24;
            var ft = Text(n.Title, Face(t, true), ts, new SolidColorBrush(c));
            double titleY = FbdSettings.TitleY(n, ft.Height);
            if (n.FbdTitlePlate)
            {
                double padX = Math.Max(10, ts * 0.28), padY = Math.Max(4, ts * 0.12);
                var plate = new RoundedRect(new Rect(n.X + (n.W - ft.Width) / 2 - padX, titleY - padY, ft.Width + padX * 2, ft.Height + padY * 2), 12);
                ctx.DrawRectangle(Solid(t.Panel), new Pen(Alpha(c, 185), 1.6), plate);
            }
            ctx.DrawText(ft, new Point(n.X + (n.W - ft.Width) / 2, titleY));
        }
    }

    private static void DrawShadow(DrawingContext ctx, Rect rect, double radius)
    {
        ctx.DrawRectangle(new SolidColorBrush(Color.FromArgb(15, 0, 0, 0)), null, new RoundedRect(new Rect(rect.X + 1, rect.Y + 4, rect.Width, rect.Height), radius));
        ctx.DrawRectangle(new SolidColorBrush(Color.FromArgb(10, 0, 0, 0)), null, new RoundedRect(new Rect(rect.X, rect.Y + 2, rect.Width, rect.Height), radius));
    }

    private static void DrawLink(DrawingContext ctx, MapDocument doc, MapLink link, SiaThemeSpec t, bool selected)
    {
        var pts = Route(doc, link);
        if (pts.Count < 2) return;
        Color c = link.Color switch
        {
            "blue" => Color.Parse(t.Blue), "green" => Color.Parse(t.Green), "red" => Color.Parse(t.Alarm),
            "muted" => Color.Parse(t.Muted), _ => Color.Parse(t.Accent)
        };
        if (selected) c = Color.Parse(t.AccentHover);
        var brush = new SolidColorBrush(c);
        double baseWidth = LinkThicknessSettings.Normalize(doc.LinkThickness);
        double width = selected ? LinkThicknessSettings.SelectedWidth(baseWidth) : baseWidth;
        var dash = link.Style switch { "dashed" => new DashStyle(new double[] { 6, 4 }, 0), "dotted" => new DashStyle(new double[] { 1.2, 3 }, 0), _ => null };
        var glowBrush = new SolidColorBrush(Color.FromArgb(105, c.R, c.G, c.B));
        // Наконечник: стержень заканчивается у основания треугольника, а не проходит сквозь него.
        // Поэтому толстая линия не даёт квадратный выступ на острие и остаётся аккуратной.
        var e = pts[^1]; var prev = pts[^2];
        double dx = e.X - prev.X, dy = e.Y - prev.Y;
        double tailLength = Math.Sqrt(dx * dx + dy * dy);
        double ux = tailLength > 0.01 ? dx / tailLength : 1, uy = tailLength > 0.01 ? dy / tailLength : 0;
        // Прямой хвост перед треугольником должен вмещать скругление поворота и сам наконечник.
        double maxHeadLength = Math.Max(4, tailLength - width * 0.5 - 4);
        double headLength = tailLength > 0.01 ? Math.Min(LinkThicknessSettings.ArrowLength(width), maxHeadLength) : 0;
        double headHalf = LinkThicknessSettings.ArrowHalfWidth(width);
        var baseCenter = new Point(e.X - ux * headLength, e.Y - uy * headLength);
        var shaft = new List<Point>(pts);
        if (headLength > 0) shaft[^1] = baseCenter;

        StreamGeometry Polyline(IReadOnlyList<Point> points)
        {
            var geometry = new StreamGeometry();
            using var gc = geometry.Open();
            gc.BeginFigure(points[0], false);
            for (int i = 1; i < points.Count; i++) gc.LineTo(points[i]);
            gc.EndFigure(false);
            return geometry;
        }
        // Один непрерывный контур вместо отдельных DrawLine: на изгибах нет ступенек и щелей.
        var shaftGeometry = Polyline(shaft);
        if (selected)
        {
            // Светлая подложка + цветное свечение вокруг всей трассы: выбранная стрелка
            // читается даже среди нескольких линий того же цвета и при пунктирном стиле.
            var halo = new Pen(glowBrush, width + 10, lineJoin: PenLineJoin.Round, lineCap: PenLineCap.Flat);
            var casing = new Pen(Solid(t.Panel), width + 4, lineJoin: PenLineJoin.Round, lineCap: PenLineCap.Flat);
            ctx.DrawGeometry(null, halo, shaftGeometry);
            ctx.DrawGeometry(null, casing, shaftGeometry);
        }
        // Плоский торец на основании скрыт наконечником; зазор до кружка FBD сохраняется.
        var pen = new Pen(brush, width, dashStyle: dash, lineJoin: PenLineJoin.Round, lineCap: PenLineCap.Flat);
        ctx.DrawGeometry(null, pen, shaftGeometry);
        if (selected)
        {
            // Узлы трассы: начало и каждый изгиб видны как ручки выбранной стрелки.
            var handlePen = new Pen(Solid(t.AccentHover), Math.Max(2.4, width * 0.55));
            for (int i = 0; i + 1 < pts.Count; i++)
            {
                double radius = (i == 0 ? 5.4 : 4.1) + Math.Max(0, width - 4.2) * 0.55;
                ctx.DrawEllipse(Solid(t.Panel), handlePen, pts[i], radius, radius);
            }
        }

        if (headLength > 0)
        {
            StreamGeometry Triangle(double length, double halfWidth)
            {
                var basePoint = new Point(e.X - ux * length, e.Y - uy * length);
                var p1 = new Point(basePoint.X - uy * halfWidth, basePoint.Y + ux * halfWidth);
                var p2 = new Point(basePoint.X + uy * halfWidth, basePoint.Y - ux * halfWidth);
                var geometry = new StreamGeometry();
                using (var gc = geometry.Open())
                {
                    gc.BeginFigure(p1, true); gc.LineTo(e); gc.LineTo(p2); gc.EndFigure(true);
                }
                return geometry;
            }
            if (selected)
            {
                double glowLength = Math.Min(tailLength, headLength + 4);
                ctx.DrawGeometry(glowBrush, new Pen(glowBrush, 1.5), Triangle(glowLength, headHalf + 3));
            }
            var g = Triangle(headLength, headHalf);
            ctx.DrawGeometry(brush, selected ? new Pen(Solid(t.Panel), 1.4) : new Pen(brush, 0.5), g);
        }
        if (!string.IsNullOrWhiteSpace(link.Label))
        {
            var face = Face(t, true);
            var ft = Text(link.Label, face, FontSizing.EffectiveLinkLabel(link), brush);
            double total = 0;
            for (int i = 0; i + 1 < pts.Count; i++) total += Math.Sqrt(Math.Pow(pts[i + 1].X - pts[i].X, 2) + Math.Pow(pts[i + 1].Y - pts[i].Y, 2));
            double want = total / 2, acc = 0; Point mid = pts[0];
            for (int i = 0; i + 1 < pts.Count; i++)
            {
                double d = Math.Sqrt(Math.Pow(pts[i + 1].X - pts[i].X, 2) + Math.Pow(pts[i + 1].Y - pts[i].Y, 2));
                if (acc + d >= want && d > 0.001) { double k = (want - acc) / d; mid = new Point(pts[i].X + (pts[i + 1].X - pts[i].X) * k, pts[i].Y + (pts[i + 1].Y - pts[i].Y) * k); break; }
                acc += d;
            }
            var r = new Rect(mid.X - ft.Width / 2 - 8, mid.Y - ft.Height / 2 - 4, ft.Width + 16, ft.Height + 8);
            ctx.DrawRectangle(Solid(t.Panel), new Pen(Alpha(c, 100), 1), new RoundedRect(r, 9));
            ctx.DrawText(ft, new Point(r.X + 8, r.Y + 4));
        }
    }
}
