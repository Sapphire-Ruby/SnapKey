using System;
using System.Collections.Generic;
using System.Drawing;

namespace SnapKey
{
    internal enum Direction { Left, Right, Up, Down }
    internal enum Zone
    {
        Keep, Left, Right, TopLeft, TopRight, BottomLeft, BottomRight,
        ThirdLeft, ThirdCenter, ThirdRight, Maximize
    }

    internal sealed class Display
    {
        internal readonly string Id;
        internal readonly Rectangle Bounds, Work;
        internal readonly bool Primary;
        internal Display(string id, Rectangle bounds, Rectangle work, bool primary)
        {
            Id = id;
            Bounds = bounds;
            Work = work;
            Primary = primary;
        }
    }

    internal static class Layout
    {
        // Always split at shared boundaries, even for odd dimensions and negative origins.
        internal static Rectangle Place(Rectangle work, Zone zone, int[] ratios = null)
        {
            int x = work.Left, y = work.Top, r = work.Right, b = work.Bottom;
            int[] v = ratios ?? new [] {1,1,1,1,1,1,1};
            int midX = x + work.Width * v[0] / (v[0]+v[1]);
            int midY = y + work.Height * v[2] / (v[2]+v[3]);
            int sum = v[4]+v[5]+v[6];
            int x1 = x + work.Width * v[4] / sum, x2 = x + work.Width * (v[4]+v[5]) / sum;
            midX = Math.Max(x+1,Math.Min(r-1,midX));
            midY = Math.Max(y+1,Math.Min(b-1,midY));
            x1 = Math.Max(x+1,Math.Min(r-2,x1));
            x2 = Math.Max(x1+1,Math.Min(r-1,x2));
            switch (zone)
            {
                case Zone.Maximize: return work;
                case Zone.Left: return Rectangle.FromLTRB(x, y, midX, b);
                case Zone.Right: return Rectangle.FromLTRB(midX, y, r, b);
                case Zone.TopLeft: return Rectangle.FromLTRB(x, y, midX, midY);
                case Zone.TopRight: return Rectangle.FromLTRB(midX, y, r, midY);
                case Zone.BottomLeft: return Rectangle.FromLTRB(x, midY, midX, b);
                case Zone.BottomRight: return Rectangle.FromLTRB(midX, midY, r, b);
                case Zone.ThirdLeft: return Rectangle.FromLTRB(x, y, x1, b);
                case Zone.ThirdCenter: return Rectangle.FromLTRB(x1, y, x2, b);
                case Zone.ThirdRight: return Rectangle.FromLTRB(x2, y, r, b);
                default: throw new ArgumentOutOfRangeException("zone");
            }
        }

        // Use desktop coordinates, never DISPLAY numbers. Prefer a shared row/column,
        // then the smallest gap, then the closest perpendicular centre.
        internal static Display Neighbour(IList<Display> screens, Display current, Direction dir)
        {
            bool horizontal = dir == Direction.Left || dir == Direction.Right;
            bool positive = dir == Direction.Right || dir == Direction.Down;
            Rectangle a = current.Bounds;
            Display result = null;
            Tuple<int, double, int, string> best = null;
            foreach (Display candidate in screens)
            {
                if (candidate.Id == current.Id) continue;
                Rectangle b = candidate.Bounds;
                int gap = horizontal
                    ? (positive ? b.Left - a.Right : a.Left - b.Right)
                    : (positive ? b.Top - a.Bottom : a.Top - b.Bottom);
                if (gap < 0) continue;
                int sideGap = horizontal
                    ? Math.Max(b.Top - a.Bottom, a.Top - b.Bottom)
                    : Math.Max(b.Left - a.Right, a.Left - b.Right);
                int dx = Math.Abs(b.Left + b.Right - a.Left - a.Right);
                int dy = Math.Abs(b.Top + b.Bottom - a.Top - a.Bottom);
                int offset = horizontal ? dy : dx;
                bool aligned = sideGap < 0;
                if (!aligned && offset > (horizontal ? dx : dy)) continue;
                double distance = (double)gap * gap + (aligned ? 0 : (double)sideGap * sideGap);
                var score = Tuple.Create(aligned ? 0 : 1, distance, offset, candidate.Id);
                if (best == null || ((IComparable)score).CompareTo(best) < 0)
                {
                    result = candidate;
                    best = score;
                }
            }
            return result;
        }

        internal static Rectangle Transfer(Rectangle frame, Rectangle from, Rectangle to, int[] ratios = null)
        {
            // Preserve a snapped window's exact fraction when crossing different resolutions.
            foreach (Zone z in Enum.GetValues(typeof(Zone)))
            {
                if (z == Zone.Keep) continue;
                Rectangle p = Place(from, z, ratios);
                if (Near(frame, p, 2)) return Place(to, z, ratios);
            }
            int w = Math.Max(1, Math.Min(to.Width, Scale(frame.Width, from.Width, to.Width)));
            int h = Math.Max(1, Math.Min(to.Height, Scale(frame.Height, from.Height, to.Height)));
            int x = Scale(frame.Left - from.Left, from.Width, to.Width);
            int y = Scale(frame.Top - from.Top, from.Height, to.Height);
            return new Rectangle(to.Left + Math.Min(Math.Max(x, 0), to.Width - w),
                to.Top + Math.Min(Math.Max(y, 0), to.Height - h), w, h);
        }

        private static int Scale(int n, int source, int target)
        {
            return (int)Math.Round((double)n * target / source);
        }

        internal static bool Near(Rectangle a, Rectangle b, int tolerance)
        {
            return Math.Abs(a.Left - b.Left) <= tolerance && Math.Abs(a.Top - b.Top) <= tolerance &&
                Math.Abs(a.Right - b.Right) <= tolerance && Math.Abs(a.Bottom - b.Bottom) <= tolerance;
        }
    }
}
