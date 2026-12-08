// 번역 창의 크기와 위치. 맥 버전(Core.swift)의 Placement 를 Windows 좌표(왼쪽 위가 0, 아래로 갈수록 y 가 커진다)로 옮겼다.
// 단위는 그 모니터의 DIP(1/96 인치)다. 화면 픽셀과는 앱에서 바꾼다.
namespace Dranslate.Core;

public readonly record struct PointD(double X, double Y);

public readonly record struct SizeD(double Width, double Height);

public readonly record struct RectD(double X, double Y, double Width, double Height)
{
    public double Left => X;
    public double Top => Y;
    public double Right => X + Width;
    public double Bottom => Y + Height;
    public double MidX => X + Width / 2;
    public double MidY => Y + Height / 2;

    public bool Contains(PointD p) => p.X >= Left && p.X <= Right && p.Y >= Top && p.Y <= Bottom;

    public RectD Inflate(double d) => new(X - d, Y - d, Width + d * 2, Height + d * 2);

    /// <summary>겹치는 부분. 겹치지 않으면 null.</summary>
    public RectD? Intersect(RectD o)
    {
        double l = Math.Max(Left, o.Left), t = Math.Max(Top, o.Top);
        double r = Math.Min(Right, o.Right), b = Math.Min(Bottom, o.Bottom);
        if (r < l || b < t) return null;
        return new RectD(l, t, r - l, b - t);
    }

    public RectD Union(RectD o)
    {
        double l = Math.Min(Left, o.Left), t = Math.Min(Top, o.Top);
        return new RectD(l, t, Math.Max(Right, o.Right) - l, Math.Max(Bottom, o.Bottom) - t);
    }

    public RectD Scale(double s) => new(X * s, Y * s, Width * s, Height * s);
}

public static class Placement
{
    /// <summary>창은 가로와 세로 모두 화면의 30% 를 넘지 않는다. 다만 버튼이 들어갈 만큼은 둔다.</summary>
    public static SizeD MaxSize(RectD screen) =>
        new(Math.Max(360, Math.Round(screen.Width * 0.3)), Math.Max(200, Math.Round(screen.Height * 0.3)));

    /// <summary>
    /// 글의 길이에 맞춘 창 크기. textWidth 는 한 줄로 늘어놓았을 때의 너비,
    /// textHeight(w) 는 너비 w 로 줄을 바꿨을 때의 높이, chrome 은 글 바깥(위 막대, 여백)의 높이.
    /// </summary>
    public static SizeD Size(double textWidth, Func<double, double> textHeight, double chrome, double padding, RectD screen)
    {
        var m = MaxSize(screen);
        // 한 줄이 너무 길면 읽기 힘들어서, 화면이 넓어도 480 쯤에서 줄을 바꾼다
        var w = Math.Min(Math.Max(360, Math.Ceiling(textWidth) + padding * 2 + 4), Math.Min(m.Width, 480));
        var h = Math.Min(Math.Ceiling(textHeight(w - padding * 2)) + chrome, m.Height);
        return new SizeD(w, Math.Max(h, 120));
    }

    /// <summary>
    /// 고른 글 바로 옆에 창을 둔다.
    /// 글이 화면 오른쪽 3분의 1 에 있으면 글의 왼쪽에, 왼쪽이나 가운데면 오른쪽에 둔다.
    /// 그쪽에 자리가 없으면 반대쪽, 그래도 없으면 글 아래나 위에 둔다.
    /// 고른 글이 너무 커서 어디에도 자리가 없으면 마우스(pointer) 바로 옆에 둔다. 화면 밖으로는 나가지 않는다.
    /// </summary>
    public static PointD Origin(SizeD size, RectD beside, RectD screen, PointD? pointer = null, double gap = 10)
    {
        PointD Clamp(double x, double y) => new(
            Math.Min(Math.Max(x, screen.Left), screen.Right - size.Width),
            Math.Min(Math.Max(y, screen.Top), screen.Bottom - size.Height));

        // 화면 밖으로 이어지는 부분(스크롤해서 안 보이는 곳)은 빼고 본다
        var seen = beside.Intersect(screen);
        if (seen is not { } sel || (sel.Width <= 0 && sel.Height <= 0))
        {
            var p = pointer ?? new PointD(screen.MidX, screen.MidY);
            return Clamp(p.X + gap * 2, p.Y + gap * 2);
        }
        var preferLeft = sel.MidX > screen.Left + screen.Width * 2 / 3;
        var rightX = sel.Right + gap;
        var leftX = sel.Left - gap - size.Width;
        var fitsRight = rightX + size.Width <= screen.Right;
        var fitsLeft = leftX >= screen.Left;
        // 창의 윗변을 글의 윗변에 맞춘다
        var y = Math.Min(Math.Max(sel.Top, screen.Top), screen.Bottom - size.Height);
        if (preferLeft ? fitsLeft : fitsRight) return new PointD(preferLeft ? leftX : rightX, y);
        if (preferLeft ? fitsRight : fitsLeft) return new PointD(preferLeft ? rightX : leftX, y);
        var x = Math.Min(Math.Max(sel.Left, screen.Left), screen.Right - size.Width);
        var below = sel.Bottom + gap;
        if (below + size.Height <= screen.Bottom) return new PointD(x, below);
        var above = sel.Top - gap - size.Height;
        if (above >= screen.Top) return new PointD(x, above);
        // 고른 글이 화면을 거의 다 덮는다: 글 위에 겹치더라도 마우스 옆, 글을 끝낸 곳 근처에 둔다
        var pt = pointer ?? new PointD(sel.Right, sel.Bottom);
        var px = pt.X + gap * 2;
        if (px + size.Width > screen.Right) px = pt.X - gap * 2 - size.Width;
        var py = pt.Y + gap * 2;
        if (py + size.Height > screen.Bottom) py = pt.Y - gap * 2 - size.Height;
        return Clamp(px, py);
    }

    /// <summary>글 옆의 작은 번역 버튼 자리: 마우스 오른쪽 아래, 화면 안.</summary>
    public static PointD Bubble(PointD mouse, SizeD size, RectD screen, double gap = 10) => new(
        Math.Min(Math.Max(mouse.X + gap, screen.Left), screen.Right - size.Width),
        Math.Min(Math.Max(mouse.Y + gap, screen.Top), screen.Bottom - size.Height));
}
