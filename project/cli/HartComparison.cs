using System.Numerics;

// Independent implementation of Hart, Nelson & Forcade (2012), §§3.1–3.2.
// Same symbol priority, input validation, Pascal table and buffers as Rank.
// The first group chosen is now the LEAST significant digit (their Eq. 3).
public sealed partial class PermutationSpace
{
    // Specialise the packed loop for each experiment so the timing does
    // not include a strategy switch for each symbol.
    private interface IHartSum
    {
        static abstract ulong Digit(ulong mask, ulong available, Group group);
        static abstract ulong Finish(ulong value, ulong radix);
    }

    private readonly struct Zeros : IHartSum
    {
        public static ulong Digit(ulong mask, ulong available, Group group) => HartDigit(mask, available);
        public static ulong Finish(ulong value, ulong radix) => value;
    }

    private readonly struct Ones : IHartSum
    {
        public static ulong Digit(ulong mask, ulong available, Group group) => SubsetRank(mask, available);
        // Reversing every digit is one subtraction for the whole chunk.
        public static ulong Finish(ulong value, ulong radix) => radix - 1 - value;
    }

    private readonly struct SmallerSide : IHartSum
    {
        public static ulong Digit(ulong mask, ulong available, Group group)
        {
            // Flipping all eligible bits reverses fixed-weight mask order.
            // Both branches produce a Hart digit directly.
            if (2 * group.Count > BitOperations.PopCount(available))
                return SubsetRank(available ^ mask, available);
            return group.Radix - 1 - SubsetRank(mask, available);
        }

        public static ulong Finish(ulong value, ulong radix) => value;
    }

    internal BigInteger RankHartDirect(ReadOnlySpan<int> sequence) => RankHartPacked<Zeros>(sequence);
    internal BigInteger RankHart(ReadOnlySpan<int> sequence) => RankHartPacked<Ones>(sequence);
    internal BigInteger RankHartAdaptive(ReadOnlySpan<int> sequence) => RankHartPacked<SmallerSide>(sequence);

    // Control for packing. Accumulate in the same order as RankHartDirect
    // but do one BigInteger multiply/add per digit, like the reference.
    internal BigInteger RankHartWide(ReadOnlySpan<int> sequence)
    {
        Span<ulong> masks = stackalloc ulong[groups.Length];
        FillMasks(sequence, masks);
        if (Length == 0) return 0;
        ulong available = masks[0];
        BigInteger id = 0;
        for (int i = 1; i < groups.Length; i++)
        {
            available |= masks[i];
            id = id * groups[i].Radix + HartDigit(masks[i], available);
        }
        return id;
    }

    // Hart's most significant variable digit is group 1.
    private BigInteger RankHartPacked<T>(ReadOnlySpan<int> sequence) where T : struct, IHartSum
    {
        Span<ulong> masks = stackalloc ulong[groups.Length];
        FillMasks(sequence, masks);
        if (Length == 0) return 0;
        ulong available = masks[0];
        BigInteger id = 0;
        for (int j = 0; j < chunks.Length; j++)
        {
            var chunk = chunks[j];
            ulong value = 0;
            for (int i = chunk.First; i <= chunk.Last; i++)
            {
                // Grow the same set of eligible positions that Rank shrinks.
                ulong mask = masks[i];
                available |= mask;
                value = value * groups[i].Radix + T.Digit(mask, available, groups[i]);
            }
            value = T.Finish(value, chunk.Radix);
            id = j == 0 ? value : id * chunk.Radix + value;
        }
        return id;
    }

    internal void UnrankHart(BigInteger id, Span<int> output) => UnrankHartPacked<Ones>(id, output);
    internal void UnrankHartDirect(BigInteger id, Span<int> output) => UnrankHartPacked<Zeros>(id, output);

    private void UnrankHartPacked<T>(BigInteger id, Span<int> output) where T : struct, IHartSum
    {
        if (id < 0 || id >= Size) throw new ArgumentOutOfRangeException(nameof(id));
        if (output.Length != Length) throw new ArgumentException("Wrong output length.");
        if (chunks.Length == 0)
        {
            if (Length != 0) output.Fill(groups[0].Value);
            return;
        }
        Span<ulong> digits = stackalloc ulong[groups.Length];
        Span<ulong> values = stackalloc ulong[chunks.Length];
        SplitChunks(id, values, hart: true);
        for (int j = chunks.Length - 1; j >= 0; j--)
        {
            var chunk = chunks[j];
            ulong value = T.Finish(values[j], chunk.Radix);
            for (int i = chunk.Last; i > chunk.First; i--)
                (value, digits[i]) = ulong.DivRem(value, groups[i].Radix);
            digits[chunk.First] = value;
        }
        if (typeof(T) == typeof(Zeros)) PlaceHartDigits(digits, output);
        else PlaceDigits(digits, output);
    }

    // Independent reference for validating the optimized numbering.
    internal BigInteger HartReferenceRank(ReadOnlySpan<int> sequence)
    {
        Span<ulong> masks = stackalloc ulong[groups.Length];
        FillMasks(sequence, masks);
        Span<ulong> digits = stackalloc ulong[groups.Length];
        ulong available = AllSlots;
        for (int i = groups.Length - 1; i > 0; i--)
        {
            ulong mask = masks[i];
            digits[i] = HartDigit(mask, available);
            available &= ~mask;
        }

        BigInteger id = 0;
        for (int i = 1; i < groups.Length; i++)
            id = id * groups[i].Radix + digits[i];
        return id;
    }

    private static ulong HartDigit(ulong mask, ulong available)
    {
        // Sum C(slots to the right, ones to the right - 1) at zeros
        // before the last one. Skip the trailing zeros in one operation.
        ulong zeros = available & ~(mask | (mask - 1));
        ulong digit = 0;
        for (ulong bits = zeros; bits != 0; bits &= bits - 1)
        {
            ulong below = (bits ^ (bits - 1)) >> 1;
            int slots = BitOperations.PopCount(below & available);
            int ones = BitOperations.PopCount(below & mask);
            digit += Choose[slots, ones - 1];
        }
        return digit;
    }

    internal void HartReferenceUnrank(BigInteger id, Span<int> output)
    {
        if (id < 0 || id >= Size) throw new ArgumentOutOfRangeException(nameof(id));
        if (output.Length != Length) throw new ArgumentException("Wrong output length.");
        Span<ulong> digits = stackalloc ulong[groups.Length];
        for (int i = groups.Length - 1; i > 0; i--)
        {
            id = BigInteger.DivRem(id, groups[i].Radix, out var digit);
            digits[i] = (ulong)digit;
        }

        PlaceHartDigits(digits, output);
    }

    private void PlaceHartDigits(ReadOnlySpan<ulong> digits, Span<int> output)
    {
        if (Length == 0) return;
        output.Fill(groups[0].Value);
        ulong available = AllSlots;
        for (int i = groups.Length - 1; i > 0; i--)
        {
            int left = groups[i].Count;
            int after = BitOperations.PopCount(available);
            ulong digit = digits[i];
            for (ulong slots = available; left > 0; slots &= slots - 1)
            {
                ulong firstBlock = Choose[--after, left - 1];
                if (digit >= firstBlock)
                {
                    digit -= firstBlock;
                    continue;
                }
                int position = BitOperations.TrailingZeroCount(slots);
                output[position] = groups[i].Value;
                available &= ~(1UL << position);
                left--;
            }
        }
    }
}
