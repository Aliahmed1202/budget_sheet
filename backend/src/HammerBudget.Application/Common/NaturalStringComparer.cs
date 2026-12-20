namespace HammerBudget.Application.Common;

/// <summary>
/// Compares strings in natural alphanumeric ascending order so codes like
/// "BENIN-2" sort before "BENIN-10".
/// </summary>
public sealed class NaturalStringComparer : IComparer<string?>
{
    public static readonly NaturalStringComparer Instance = new();

    public int Compare(string? x, string? y)
    {
        if (ReferenceEquals(x, y))
        {
            return 0;
        }

        if (x is null)
        {
            return -1;
        }

        if (y is null)
        {
            return 1;
        }

        ReadOnlySpan<char> sx = x.AsSpan();
        ReadOnlySpan<char> sy = y.AsSpan();
        int ix = 0;
        int iy = 0;

        while (ix < sx.Length && iy < sy.Length)
        {
            bool dx = char.IsAsciiDigit(sx[ix]);
            bool dy = char.IsAsciiDigit(sy[iy]);

            if (dx && dy)
            {
                int startX = ix;
                while (ix < sx.Length && char.IsAsciiDigit(sx[ix]))
                {
                    ix++;
                }

                int startY = iy;
                while (iy < sy.Length && char.IsAsciiDigit(sy[iy]))
                {
                    iy++;
                }

                ReadOnlySpan<char> runX = sx.Slice(startX, ix - startX);
                ReadOnlySpan<char> runY = sy.Slice(startY, iy - startY);

                ReadOnlySpan<char> trimX = runX.TrimStart('0');
                ReadOnlySpan<char> trimY = runY.TrimStart('0');

                int lenCmp = trimX.Length.CompareTo(trimY.Length);
                if (lenCmp != 0)
                {
                    return lenCmp;
                }

                int valCmp = trimX.CompareTo(trimY, StringComparison.Ordinal);
                if (valCmp != 0)
                {
                    return valCmp;
                }

                int origLenCmp = runX.Length.CompareTo(runY.Length);
                if (origLenCmp != 0)
                {
                    return origLenCmp;
                }
            }
            else
            {
                int chCmp = char.ToUpperInvariant(sx[ix]).CompareTo(char.ToUpperInvariant(sy[iy]));
                if (chCmp != 0)
                {
                    return chCmp;
                }

                ix++;
                iy++;
            }
        }

        return sx.Length.CompareTo(sy.Length);
    }
}
