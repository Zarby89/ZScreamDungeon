using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Sheeter;

namespace ZeldaFullEditor
{
    public unsafe class ZSBitmap : IDisposable
    {
        public IndexedBitmap Image { get; private set; }
        public Bitmap Bitmap { get; private set; }

        public int Width => Image.Width;
        public int Height => Image.Height;

        public nint Pointer { get; private set; }

        public TiledIndexedBitmapViewport TiledViewport => new(this);
        public IndexedBitmapViewport Viewport => new(this);

        private bool _disposed;

        /// <summary>
        /// Creates a new instance with the specified width and height.
        /// </summary>
        public ZSBitmap(int width, int height)
        {
            int stride = (width + 3) & ~3;

            Pointer = (nint) NativeMemory.AlignedAlloc((nuint) (height * stride), 64);

            Image = new IndexedBitmap(width, height, stride, Pointer);

            Bitmap = new(Image.Width, Image.Height, Image.PixelsPerRow, PixelFormat.Format8bppIndexed, Pointer);
        }

        /// <summary>
        /// Finalizer.
        /// </summary>
        ~ZSBitmap()
        {
            Dispose(false);
        }

        private void Dispose(bool disposing)
        {
            if (_disposed)
            {
                return;
            }

            if (disposing)
            {
                Image?.Dispose();

                Bitmap?.Dispose();
            }

            NativeMemory.AlignedFree((void*) Pointer);
            Bitmap = null!;
            Image = null!;
            _disposed = true;
        }


        public IndexedTileViewport GetTileId(int id)
        {
            return TiledViewport[id & 0xF, id >> 4];
        }

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// Gets or sets the palette used by this bitmap.
        /// </summary>
        public ColorPalette Palette
        {
            get => Bitmap.Palette;
            set => Bitmap.Palette = value;
        }

        /// <summary>
        /// Implicit conversion to <see cref="System.Drawing.Bitmap"/>.
        /// </summary>
        public static implicit operator Bitmap(ZSBitmap image) => image.Bitmap;

        /// <summary>
        /// Implicit conversion to <see cref="IndexedBitmap"/>.
        /// </summary>
        public static implicit operator IndexedBitmap(ZSBitmap image) => image.Image;

        public void Save(string path)
        {
            Bitmap.Save(path);
        }
    }


    // TODO add utility to cache their converted data to avoid always redoing it on save
    public abstract class SpriteSheet(int width, int height) : ZSBitmap(width, height)
    {
        public abstract int BitsPerPixel { get; }
        public bool IsCompressed { get; init; }
        public required byte SheetID { get; init; }
        public abstract int DataSize { get; }
    }

    internal sealed class DummySheet : SpriteSheet
    {
        private DummySheet() : base(8, 8) { }
        public override int BitsPerPixel => 4;
        public override int DataSize => 64;

        public static readonly DummySheet Dummy = new()
        {
            SheetID = 0
        };
    }

    public sealed class Sheet2bpp() : SpriteSheet(128, 64)
    {
        public override int BitsPerPixel => 2;
        public override int DataSize => 0x800;

    }

    public sealed class Sheet3bpp() : SpriteSheet(128, 32)
    {
        public override int BitsPerPixel => 3;
        public override int DataSize => 0x600;
    }

    public sealed class Sheet4bpp() : SpriteSheet(128, 32)
    {
        public override int BitsPerPixel => 4;
        public override int DataSize => 0x800;
    }

}

