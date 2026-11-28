using System.Buffers;

namespace ZeldaFullEditor
{
    internal struct TemporaryArray : IDisposable
    {
        private TemporaryArray(int size)
        {
            _array = ArrayPool<byte>.Shared.Rent(size);
        }

        private byte[] _array;

        void IDisposable.Dispose()
        {
            if (_array is not null)
            {
                ArrayPool<byte>.Shared.Return(_array);
                _array = null!;
            }
        }

        /// <summary>
        /// Creates a handle for a rented array. Don't forget <see langword="using"/>.
        /// </summary>
        public static TemporaryArray Rent(int size, out byte[] array)
        {
            TemporaryArray ret = new(size);
            array = ret._array;
            return ret;
        }
    }
}
