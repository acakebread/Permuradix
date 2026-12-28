using System.Numerics;

// Independent implementation of Hart, Nelson & Forcade (2012), §§3.1–3.2.
// Same symbol priority, input validation, Pascal table and buffers as Rank.
// The first group chosen is now the LEAST significant digit (their Eq. 3).
public sealed partial class PermutationSpace
{
    // Use the very same per-symbol masks, subset sums, and 64-bit chunks
    // as Rank. Hart's most significant variable digit is group 1.
    internal BigInteger RankHart(ReadOnlySpan<int> sequence)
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
                value = value * groups[i].Radix + SubsetRank(mask, available);
            }
            // Reversing every digit is one subtraction for the whole chunk.
            value = chunk.Radix - 1 - value;
            id = j == 0 ? value : id * chunk.Radix + value;
        }
        return id;
    }

    internal void UnrankHart(BigInteger id, Span<int> output)
    {
        if (id < 0 || id >= Size) throw new ArgumentOutOfRangeException(nameof(id));
        if (output.Length != Length) throw new ArgumentException("Wrong output length.");
        Span<ulong> digits = stackalloc ulong[groups.Length];
        for (int j = chunks.Length - 1; j >= 0; j--)
        {
            var chunk = chunks[j];
            BigInteger remainder = id;
            if (j > 0)
                id = BigInteger.DivRem(id, chunk.Radix, out remainder);
            ulong value = chunk.Radix - 1 - (ulong)remainder;
            for (int i = chunk.Last; i > chunk.First; i--)
                (value, digits[i]) = ulong.DivRem(value, groups[i].Radix);
            digits[chunk.First] = value;
        }
        PlaceDigits(digits, output);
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
        if (Length == 0) return;
        Span<ulong> digits = stackalloc ulong[groups.Length];
        for (int i = groups.Length - 1; i > 0; i--)
        {
            id = BigInteger.DivRem(id, groups[i].Radix, out var digit);
            digits[i] = (ulong)digit;
        }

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
