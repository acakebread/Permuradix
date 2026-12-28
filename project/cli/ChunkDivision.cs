using System.Buffers.Binary;
using System.Numerics;

public sealed partial class PermutationSpace
{
    // A valid ID is below 64! (296 bits). Divide at most five words in
    // place, without creating a BigInteger for each quotient and remainder.
    private void SplitChunks(BigInteger id, Span<ulong> values, bool hart)
    {
        if (values.Length == 1)
        {
            values[0] = (ulong)id;
            return;
        }
        Span<byte> bytes = stackalloc byte[5 * sizeof(ulong)];
        bytes.Clear();
        if (!id.TryWriteBytes(bytes, out int length, isUnsigned: true))
            throw new InvalidOperationException("ID exceeds the five-word buffer.");
        int high = (length - 1) / sizeof(ulong);
        int index = hart ? values.Length - 1 : 0;
        int step = hart ? -1 : 1;
        for (int left = values.Length; left > 1; left--, index += step)
        {
            ulong divisor = chunks[index].Radix;
            ulong remainder = 0;
            for (int i = high; i >= 0; i--)
            {
                Span<byte> word = bytes.Slice(i * sizeof(ulong), sizeof(ulong));
                ulong low = BinaryPrimitives.ReadUInt64LittleEndian(word);
                // remainder < divisor, so the quotient always fits one word.
                var (q, r) = UInt128.DivRem(((UInt128)remainder << 64) | low, divisor);
                ulong quotient = (ulong)q;
                remainder = (ulong)r;
                BinaryPrimitives.WriteUInt64LittleEndian(word, quotient);
                if (i == high && i > 0 && quotient == 0) high--;
            }
            values[index] = remainder;
        }
        values[index] = BinaryPrimitives.ReadUInt64LittleEndian(bytes);
    }
}
