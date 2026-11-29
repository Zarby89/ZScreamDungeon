using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.InteropServices;

namespace ZeldaFullEditor
{
    public static class Compression
    {
        private const byte CompressionSentinel = 0xFF;

        private const int MaxSize = 32;
        private const int MaxExtSize = 1024;

        //-----------------------------------------------------------------------------------------------------------
        // Decompression
        //-----------------------------------------------------------------------------------------------------------


        /// <summary>
        /// Parses data from a given file as compressed data instructions and creates a new array
        /// with the data decompressed.
        /// </summary>
        public static bool TryDecompress(ReadOnlySpan<byte> inputData, Span<byte> target, int expectedSize)
        {
            int offset = 0;
            int writeOffset = 0;

            while (true)
            {
                byte readByte = inputData[offset++];

                if (readByte is CompressionSentinel)
                {
                    return offset == expectedSize;
                }

                int size;
                byte command;

                if (readByte >= 0xE0)
                {
                    command = (byte) (readByte << 3);
                    size = inputData[offset++] | ((readByte & 0x03) << 8);
                }
                else
                {
                    command = readByte;
                    size = readByte & 0x1F;
                }

                size++;

                if (size > target.Length)
                {
                    return false;
                }

                Span<byte> fillSlice = target[..size];
                target = target[size..];

                switch (NintendoCompressionBlockMethod.FromByte(command))
                {
                    case NintendoCompressionBlockMethod.CopyLiteral:
                        inputData.Slice(offset, size).CopyTo(fillSlice);
                        break;

                    case NintendoCompressionBlockMethod.CopyBytes:
                        fillSlice.Fill(inputData[offset++]);
                        break;

                    case NintendoCompressionBlockMethod.CopyWords:
                    {
                        int alignedSize = size & ~0x1;

                        ushort addword = BitConverter.ToUInt16(inputData[offset..]);
                        offset += 2;

                        var wspan = MemoryMarshal.Cast<byte, ushort>(fillSlice[..alignedSize]);

                        wspan.Fill(addword);

                        if (size.BitIsOn(0))
                        {
                            if (!BitConverter.IsLittleEndian)
                            {
                                addword >>= 8;
                            }
                            fillSlice[^1] = (byte) addword;
                        }

                        break;
                    }

                    case NintendoCompressionBlockMethod.CopyArithmetic:
                        InsertIncrementing(fillSlice, inputData[offset++]);
                        break;

                    case NintendoCompressionBlockMethod.CopyPast:
                        ushort copyFrom = BinaryPrimitives.ReadUInt16LittleEndian(inputData[offset..]);

                        if (copyFrom > writeOffset)
                        {
                            return false;
                            //throw new InvalidOperationException($"Invalid copy past block at index 0x{offset:X6}");
                        }

                        offset += 2;

                        CopyWithOverlap(target, size, copyFrom, writeOffset);
                        break;
                }


                writeOffset += size;

            }

            throw new InvalidOperationException("The output of this decompression appears too large to be valid.");
        }

        //-----------------------------------------------------------------------------------------------------------
        // Compression
        //-----------------------------------------------------------------------------------------------------------

        /// <summary>
        /// A pseudo-compression algorithm that only adds the necessary copy literal headers
        /// to a data stream so it may be decompressed with the exact same efficiency as any other
        /// stream of data of the same size compressed in the same way.
        /// </summary>
        /// <returns>A new <see langword="byte"/> array containing the compressed data.</returns>
        public static byte[] CompressFake(ReadOnlySpan<byte> data)
        {
            var (blocks, remainder) = Math.DivRem(data.Length, MaxExtSize);

            int totalBytes = blocks * (MaxExtSize + 2) // all the blocks
			+ (remainder > 0 ? remainder + 2 : 0) // the remainder block
			+ 1; // setinel;

            int remaining = data.Length;
            byte[] ret = GC.AllocateUninitializedArray<byte>(totalBytes);

            int writeOffset = 0;
            int readOffset = 0;

            while (remaining > 0)
            {
                int size = Math.Min(MaxExtSize, remaining);

                Span<byte> writeSlice = ret.AsSpan(writeOffset);
                ReadOnlySpan<byte> readSlice = data.Slice(readOffset, size);

                ushort token = (ushort) (0xDFFF + size); // we actually want E000 but size-1

                // yes, big endian is correct here
                // extended header puts higher order bits inside the command byte
                BinaryPrimitives.WriteUInt16BigEndian(writeSlice, token);

                readSlice.CopyTo(writeSlice.Slice(2));
                writeOffset += size + 2;
                readOffset += size;

                remaining -= size;
            }

            ret[^1] = CompressionSentinel;

            return ret;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private record struct CompressionPerformance(NintendoCompressionBlockMethod Method, int Value, int Length, int PayloadSize)
        {
            public readonly int CommandSize => Length - PayloadSize;
        }

        // can probably improve this by instead tokenizing everything to find places where it's better to just use literals instead of byte copy
        // like when a 2 byte copy is squished between 2 literal blocks

        /// <summary>
        /// An unaggressive, single-pass algorithm for compressing data.
        /// </summary>
        /// <returns>A new <see langword="byte"/> array containing the compressed data.</returns>
        public static byte[] Compress(ReadOnlySpan<byte> data)
        {
            using var rent = TemporaryArray.Rent(data.Length * 2, out byte[] tmp);
            var writeBuffer = tmp.AsSpan();

            int dataOffset = 0;
            int literalsStart = 0;
            int writeOffset = 0;

            CompressionPerformance best;

            while (dataOffset < data.Length)
            {
                int reallyGoodThreshold = Math.Min(data.Length - dataOffset, MaxExtSize);

                var (repByteVal, repByteLength) = CountConsecutiveBytes(data, dataOffset, MaxExtSize);

                // don't even bother with anything else if the first command is really good
                if (repByteLength < reallyGoodThreshold)
                {
                    var (repWordVal, repWordLength) = CountConsecutiveWords(data, dataOffset, MaxExtSize);

                    if (repWordLength > repByteLength && repWordLength >= 4)
                    {
                        best = new(NintendoCompressionBlockMethod.CopyWords, repWordVal, repWordLength, 2);
                    }
                    else if (repByteLength >= 3)
                    {
                        best = new(NintendoCompressionBlockMethod.CopyBytes, repByteVal, repByteLength, 1);
                    }
                    else
                    {
                        best = default;
                    }

                    // don't check either of these if we already have a really good command
                    if (best.Length < reallyGoodThreshold)
                    {
                        var (incByteVal, incByteLength) = CountIncrementing(data, dataOffset, MaxExtSize);
                        if (incByteLength >= 3 && incByteLength >= best.CommandSize)
                        {
                            best = new(NintendoCompressionBlockMethod.CopyArithmetic, incByteVal, incByteLength, 1);
                        }

                        var (backwards, pastBlockLength) = FindLargestBlockFromPast(data, dataOffset, MaxExtSize);
                        if (pastBlockLength >= 4 && pastBlockLength >= best.CommandSize)
                        {
                            best = new(NintendoCompressionBlockMethod.CopyPast, backwards, pastBlockLength, 2);
                        }
                    }
                }
                else
                {
                    best = new(NintendoCompressionBlockMethod.CopyBytes, repByteVal, repByteLength, 1);
                }


                if (best == default)
                {
                    dataOffset++;
                }
                else
                {
                    if (dataOffset > literalsStart)
                    {
                        CopyLiterals(dataOffset - literalsStart, data, literalsStart, writeBuffer, ref writeOffset);
                    }

                    int size = best.Length;

                    dataOffset += size;
                    literalsStart = dataOffset;

                    if (size-- > MaxSize)
                    {
                        size |= best.Method.ExtendedHeaderMask;

                        // yes, big endian is correct here
                        // extended header puts higher order bits inside the command byte
                        BinaryPrimitives.WriteUInt16BigEndian(writeBuffer.Slice(writeOffset), (ushort) size);
                        writeOffset += 2;
                    }
                    else
                    {
                        writeBuffer[writeOffset++] = (byte) (best.Method.HeaderByte | size);
                    }

                    if (best.PayloadSize is 2)
                    {
                        BinaryPrimitives.WriteUInt16LittleEndian(writeBuffer.Slice(writeOffset), (ushort) best.Value);
                        writeOffset += 2;
                    }
                    else
                    {
                        writeBuffer[writeOffset++] = (byte) best.Value;
                    }
                }
            }

            if (dataOffset > literalsStart)
            {
                CopyLiterals(dataOffset - literalsStart, data, literalsStart, writeBuffer, ref writeOffset);
            }

            writeBuffer[writeOffset++] = CompressionSentinel;
            byte[] ret = tmp[..writeOffset];

            return ret;
        }

        //-----------------------------------------------------------------------------------------------------------
        // Compression block utility
        //-----------------------------------------------------------------------------------------------------------

        extension(NintendoCompressionBlockMethod method)
        {
            internal byte HeaderByte => (byte) ((byte) method << 5);
            internal ushort ExtendedHeaderMask => (ushort) (0xE000 | ((byte) method << 10));

            internal static NintendoCompressionBlockMethod FromByte(byte b)
            {
                if (!b.BitsAllSet(0xE0)) /*     */ return NintendoCompressionBlockMethod.CopyLiteral;
                if (b.BitIsOn(7)) /*        */ return NintendoCompressionBlockMethod.CopyPast;
                if (!b.BitIsOn(6)) /*       */ return NintendoCompressionBlockMethod.CopyBytes;
                if (!b.BitIsOn(5)) /*       */ return NintendoCompressionBlockMethod.CopyWords;
                /*                           */
                return NintendoCompressionBlockMethod.CopyArithmetic;
            }

        }

        internal static ReadOnlySpan<byte> Incrementing => [
            0x00, 0x01, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08, 0x09, 0x0A, 0x0B, 0x0C, 0x0D, 0x0E, 0x0F,
        0x10, 0x11, 0x12, 0x13, 0x14, 0x15, 0x16, 0x17, 0x18, 0x19, 0x1A, 0x1B, 0x1C, 0x1D, 0x1E, 0x1F,
        0x20, 0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x27, 0x28, 0x29, 0x2A, 0x2B, 0x2C, 0x2D, 0x2E, 0x2F,
        0x30, 0x31, 0x32, 0x33, 0x34, 0x35, 0x36, 0x37, 0x38, 0x39, 0x3A, 0x3B, 0x3C, 0x3D, 0x3E, 0x3F,
        0x40, 0x41, 0x42, 0x43, 0x44, 0x45, 0x46, 0x47, 0x48, 0x49, 0x4A, 0x4B, 0x4C, 0x4D, 0x4E, 0x4F,
        0x50, 0x51, 0x52, 0x53, 0x54, 0x55, 0x56, 0x57, 0x58, 0x59, 0x5A, 0x5B, 0x5C, 0x5D, 0x5E, 0x5F,
        0x60, 0x61, 0x62, 0x63, 0x64, 0x65, 0x66, 0x67, 0x68, 0x69, 0x6A, 0x6B, 0x6C, 0x6D, 0x6E, 0x6F,
        0x70, 0x71, 0x72, 0x73, 0x74, 0x75, 0x76, 0x77, 0x78, 0x79, 0x7A, 0x7B, 0x7C, 0x7D, 0x7E, 0x7F,
        0x80, 0x81, 0x82, 0x83, 0x84, 0x85, 0x86, 0x87, 0x88, 0x89, 0x8A, 0x8B, 0x8C, 0x8D, 0x8E, 0x8F,
        0x90, 0x91, 0x92, 0x93, 0x94, 0x95, 0x96, 0x97, 0x98, 0x99, 0x9A, 0x9B, 0x9C, 0x9D, 0x9E, 0x9F,
        0xA0, 0xA1, 0xA2, 0xA3, 0xA4, 0xA5, 0xA6, 0xA7, 0xA8, 0xA9, 0xAA, 0xAB, 0xAC, 0xAD, 0xAE, 0xAF,
        0xB0, 0xB1, 0xB2, 0xB3, 0xB4, 0xB5, 0xB6, 0xB7, 0xB8, 0xB9, 0xBA, 0xBB, 0xBC, 0xBD, 0xBE, 0xBF,
        0xC0, 0xC1, 0xC2, 0xC3, 0xC4, 0xC5, 0xC6, 0xC7, 0xC8, 0xC9, 0xCA, 0xCB, 0xCC, 0xCD, 0xCE, 0xCF,
        0xD0, 0xD1, 0xD2, 0xD3, 0xD4, 0xD5, 0xD6, 0xD7, 0xD8, 0xD9, 0xDA, 0xDB, 0xDC, 0xDD, 0xDE, 0xDF,
        0xE0, 0xE1, 0xE2, 0xE3, 0xE4, 0xE5, 0xE6, 0xE7, 0xE8, 0xE9, 0xEA, 0xEB, 0xEC, 0xED, 0xEE, 0xEF,
        0xF0, 0xF1, 0xF2, 0xF3, 0xF4, 0xF5, 0xF6, 0xF7, 0xF8, 0xF9, 0xFA, 0xFB, 0xFC, 0xFD, 0xFE, 0xFF,
    ];


        internal static void CopyWithOverlap(Span<byte> data, int size, int sourceOffset, int destinationOffset)
        {
            // if there's no overlap, we can just copy directly
            if (sourceOffset + size <= destinationOffset)
            {
                data.Slice(sourceOffset, size).CopyTo(data.Slice(destinationOffset));

            }
            else
            {
                // if there is overlap, we need to repeat several times until we're filled
                int reps = size / (destinationOffset - sourceOffset);

                reps = (int) BitOperations.RoundUpToPowerOf2((nuint) reps) + 1;

                var srcSpan = data.Slice(sourceOffset, size);
                var dstSpan = data.Slice(destinationOffset);

                while (reps-- > 0)
                {
                    srcSpan.CopyTo(dstSpan);
                }
            }
        }

        internal static void CopyLiterals(int amount, ReadOnlySpan<byte> source, int sourceOffset, Span<byte> destination, ref int destOffset)
        {
            int doff = destOffset;

            while (amount >= MaxExtSize)
            {
                // yes, big endian is correct here
                // extended header puts higher order bits inside the command byte
                BinaryPrimitives.WriteUInt16BigEndian(destination.Slice(doff), MaxExtSize + 0xDFFF);
                doff += 2;

                source.Slice(sourceOffset, MaxExtSize).CopyTo(destination.Slice(doff, MaxExtSize));

                doff += MaxExtSize;
                sourceOffset += MaxExtSize;
                amount -= MaxExtSize;
            }

            while (amount >= MaxSize)
            {
                BinaryPrimitives.WriteUInt16BigEndian(destination.Slice(doff), MaxSize + 0xDFFF);
                doff += 2;

                source.Slice(sourceOffset, MaxSize).CopyTo(destination.Slice(doff, MaxSize));

                doff += MaxSize;
                sourceOffset += MaxSize;
                amount -= MaxSize;
            }

            if (amount is 2 && (source[sourceOffset] != source[sourceOffset + 1]))
            {
                // prefer copy word
                destination[doff++] = (byte) (NintendoCompressionBlockMethod.CopyWords.HeaderByte | 1);
                BinaryPrimitives.WriteUInt16LittleEndian(destination[doff..], BinaryPrimitives.ReadUInt16LittleEndian(source[sourceOffset..]));

                doff += 2;

            }
            else if (amount is 1 or 2)
            {
                // prefer copy byte
                destination[doff++] = (byte) (0x1F + amount);
                destination[doff++] = source[sourceOffset];

            }
            else if (amount > 0)
            {
                destination[doff++] = (byte) (amount + 0xFF);
                source.Slice(sourceOffset, amount).CopyTo(destination.Slice(doff, amount));
                doff += amount;
            }

            destOffset = doff;
        }

        /// <summary>
        /// Fills a span with incrementing values beginning at <paramref name="initial"/>.
        /// </summary>
        /// <param name="span">The span to fill</param>
        /// <param name="initial">Initial value</param>
        public static void InsertIncrementing(Span<byte> span, byte initial)
        {
            var inserts = Incrementing;

            var initials = inserts.Slice(initial);

            if (span.Length < initials.Length)
            {
                initials.Slice(0, span.Length).CopyTo(span);
                return;
            }

            initials.CopyTo(span);

            span = span.Slice(initials.Length);

            while (span.Length > 255)
            {
                inserts.CopyTo(span);
                span = span.Slice(256);
            }

            if (span.Length > 0)
            {
                inserts.Slice(0, span.Length).CopyTo(span);
            }
        }

        /// <summary>
        /// Searches a sequence for the longest run of values where each element
        /// is one more than the previous, with overflow allowed.
        /// </summary>
        /// <param name="span">Data to search</param>
        /// <param name="offset">Offset into data to begin search</param>
        /// <param name="max">Maximum length to search for</param>
        /// <returns>A tuple containing the initial value and the number of bytes it matches</returns>
        public static (byte value, int length) CountIncrementing(ReadOnlySpan<byte> span, int offset, int max)
        {
            var slice = span.Slice(offset);

            // returning with default just to help express intent
            if (slice.Length < 1)
            {
                return (default, default);
            }

            if (slice.Length > max)
            {
                slice = slice.Slice(0, max);
            }

            byte b = slice[0];

            var tests = Incrementing;

            var initialTest = tests[b..];

            int length = MemoryExtensions.CommonPrefixLength(slice, initialTest);

            if (length < initialTest.Length)
            {
                return (b, length);
            }

            slice = slice[length..];

            while (slice.Length > 0)
            {
                int found = MemoryExtensions.CommonPrefixLength(slice, tests);

                length += found;

                if (found < tests.Length)
                {
                    break;
                }

                slice = slice[found..];
            }

            return (b, length);
        }



        /// <summary>
        /// 
        /// </summary>
        /// <param name="span">Data to search</param>
        /// <param name="offset">Offset into data to begin search</param>
        /// <param name="max">Maximum length to search for</param>
        /// <returns>A tuple containing the repeating value and the number of bytes it repeats for</returns>
        public static (byte value, int length) CountConsecutiveBytes(ReadOnlySpan<byte> span, int offset, int max)
        {
            var slice = span.Slice(offset);

            if (slice.Length < 1)
            {
                return (default, default);
            }

            if (slice.Length > max)
            {
                slice = slice.Slice(0, max);
            }

            byte b = slice[0];

            int i = slice.IndexOfAnyExcept(b);

            if (i < 0)
            {
                i = slice.Length;
            }

            return (b, i);
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="span">Data to search</param>
        /// <param name="offset">Offset into data to begin search</param>
        /// <param name="max">Maximum length to search for</param>
        /// <returns>A tuple containing the repeating value and the number of bytes it repeats for</returns>
        public static (ushort value, int length) CountConsecutiveWords(ReadOnlySpan<byte> span, int offset, int max)
        {
            var slice = span.Slice(offset);

            if (slice.Length > max)
            {
                slice = slice.Slice(0, max);
            }

            if (slice.Length < 2)
            {
                return (default, default);
            }

            var wslice = MemoryMarshal.Cast<byte, ushort>(slice.Slice(0, slice.Length & ~1));
            ushort w = wslice[0];

            int wordbad = wslice.IndexOfAnyExcept(w);

            if (wordbad < 0)
            {
                wordbad = wslice.Length;
            }

            wordbad *= 2;

            if (wordbad < slice.Length && slice[wordbad] == slice[0])
            {
                wordbad++;
            }

            return (w, wordbad);
        }


        /// <inheritdoc cref="FindLargestBlockFromPast(ReadOnlySpan{byte}, int, int)"/>
        public static (int start, int size) FindLargestBlockFromPast(ReadOnlySpan<byte> data, int i)
        {
            return FindLargestBlockFromPast(data, i, data.Length);
        }


        /// <summary>
        /// Searches <paramref name="data"/> for the largest contiguous sequence of bytes
        /// that exactly matches the sequence starting at index <paramref name="i"/>.
        /// </summary>
        /// <remarks>
        /// This may find an index that overlaps with the source data.
        /// </remarks>
        /// <param name="data">Data to search in</param>
        /// <param name="i">Index of the sequence to match against</param>
        /// <param name="max">Maximum length to search for</param>
        /// <returns>A tuple containing the index of where the largest past block starts and its size.
        /// If no block is found, the pair (0, 0) will be returned.</returns>
        public static (int start, int size) FindLargestBlockFromPast(ReadOnlySpan<byte> data, int i, int max)
        {
            // we don't want small matches
            if (i < 4)
            {
                return (default, default);
            }

            if ((uint) max >= data.Length)
            {
                max = data.Length;
            }

            int back = 0;
            ReadOnlySpan<byte> sourceSlice;

            if (i + max >= data.Length)
            {
                sourceSlice = data.Slice(i);
                max = sourceSlice.Length;
            }
            else
            {
                sourceSlice = data.Slice(i, max);
            }

            // we don't want small matches
            if (max < 4)
            {
                return (default, default);
            }

            // heuristics for testing
            // make sure at least 4 bytes match before checking for more
            ReadOnlySpan<byte> test = data.Slice(i, 4);

            int globalIndex = data.IndexOf(test);

            // if the first match is at the index (or somehow negative) give up
            if ((uint) globalIndex >= i)
            {
                return (default, default);
            }

            int size = 0;

            while (globalIndex < i)
            {
                ReadOnlySpan<byte> checkSlice = data.Slice(globalIndex);
                int matchLen = MemoryExtensions.CommonPrefixLength(sourceSlice, checkSlice);

                // using >= because we should prefer sequences closer to the source
                // mainly for later compression modes with relative versions of this
                // like WARIO'S WOODS
                if (matchLen >= size)
                {
                    size = matchLen;
                    back = globalIndex;

                    if (matchLen >= max)
                    {
                        size = max;
                        break;
                    }
                }

                // if we've reached the source index, we're done searching
                if (++globalIndex >= i)
                {
                    break;
                }

                // step 1 byte ahead to not match what was just matched
                checkSlice = checkSlice.Slice(1);

                // find next match position
                int checkIndex = checkSlice.IndexOf(test);

                // if the sequence isn't found, give up here
                if (checkIndex < 0)
                {
                    break;
                }

                globalIndex += checkIndex;
            }

            return (back, size);
        }

        /// <inheritdoc cref="FindLargestBlockFromPastWithoutOverlap(ReadOnlySpan{byte}, int, int)"/>
        public static (int start, int size) FindLargestBlockFromPastWithoutOverlap(ReadOnlySpan<byte> data, int i)
        {
            return FindLargestBlockFromPast(data, i, data.Length);
        }

        /// <inheritdoc cref="FindLargestBlockFromPast(ReadOnlySpan{byte}, int, int)" path="//summary|//params|//returns"/>
        public static (int start, int size) FindLargestBlockFromPastWithoutOverlap(ReadOnlySpan<byte> data, int i, int max)
        {
            // we don't want small matches
            if (i < 4)
            {
                return (default, default);
            }

            if ((uint) max >= data.Length)
            {
                max = data.Length;
            }

            int back = 0;

            ReadOnlySpan<byte> sourceSlice;

            if (i + max >= data.Length)
            {
                sourceSlice = data.Slice(i);
                max = sourceSlice.Length;
            }
            else
            {
                sourceSlice = data.Slice(i, max);
            }

            // we don't want small matches
            if (max < 4)
            {
                return (default, default);
            }



            ReadOnlySpan<byte> searchSpace = data.Slice(0, i);

            // heuristics for testing
            // make sure at least 4 bytes match before checking for more
            ReadOnlySpan<byte> test = data.Slice(i, 4);

            int globalIndex = searchSpace.IndexOf(test);

            // if the first match is at the index (or somehow negative) give up
            if (globalIndex < 0)
            {
                return (default, default);
            }

            int size = 0;

            while (true)
            {
                ReadOnlySpan<byte> checkSlice = searchSpace.Slice(globalIndex);
                int matchLen = MemoryExtensions.CommonPrefixLength(sourceSlice, checkSlice);

                // using >= because we should prefer sequences closer to the source
                // mainly for later compression modes with relative versions of this
                // like WARIO'S WOODS
                if (matchLen >= size)
                {
                    size = matchLen;
                    back = globalIndex;

                    if (matchLen >= max)
                    {
                        size = max;
                        break;
                    }
                }

                // if we've reached the source index, we're done searching
                if (++globalIndex >= i)
                {
                    break;
                }

                // step 1 byte ahead to not match what was just matched
                checkSlice = checkSlice.Slice(1);

                // find next match position
                int checkIndex = checkSlice.IndexOf(test);

                // if the sequence isn't found, give up here
                if (checkIndex < 0)
                {
                    break;
                }

                globalIndex += checkIndex;
            }

            return (back, size);
        }
    }

    internal enum NintendoCompressionBlockMethod : byte
    {
        CopyLiteral = 0,
        CopyBytes = 1,
        CopyWords = 2,
        CopyArithmetic = 3,
        CopyPast = 4
    }

}
