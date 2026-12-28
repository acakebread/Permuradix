using System.Numerics;

// Independent implementation of Hart, Nelson & Forcade (2012), §§3.1–3.2.
// Same symbol priority, input validation, Pascal table and buffers as Rank.
// The first group chosen is now the LEAST significant digit (their Eq. 3).
public sealed partial class PermutationSpace
{
    internal BigInteger HartRank(ReadOnlySpan<int> sequence, bool complement)
    {
        Span<ulong> masks = stackalloc ulong[groups.Length];
        FillMasks(sequence, masks);
        Span<ulong> digits = stackalloc ulong[groups.Length];
        ulong available = AllSlots;
        for (int i = groups.Length - 1; i > 0; i--)
        {
            ulong mask = masks[i];
            digits[i] = complement
                ? groups[i].Radix - 1 - SubsetRank(mask, available)
                : HartDigit(mask, available);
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

    internal void HartUnrank(BigInteger id, Span<int> output, bool complement)
    {
        if (id < 0 || id >= Size) throw new ArgumentOutOfRangeException(nameof(id));
        if (output.Length != Length) throw new ArgumentException("Wrong output length.");
        if (Length == 0) return;
        Span<ulong> digits = stackalloc ulong[groups.Length];
        for (int i = groups.Length - 1; i > 0; i--)
        {
            id = BigInteger.DivRem(id, groups[i].Radix, out var digit);
            digits[i] = complement ? groups[i].Radix - 1 - (ulong)digit : (ulong)digit;
        }
        if (complement)
        {
            PlaceDigits(digits, output);
            return;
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
