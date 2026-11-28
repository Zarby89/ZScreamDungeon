using Sheeter;

namespace ZeldaFullEditor
{
    internal static class ZsSheeterExtensions
    {
        extension<TFormat>(ReadOnlySpan<TFormat> tiles) where TFormat : unmanaged, IConvertibleTile<TFormat>
        {
            public void CopyToIndexedImage(ZSBitmap image)
            {
                var vp = new TiledIndexedBitmapViewport(image);
                var temp = tiles;

                foreach (var tile in vp)
                {
                    temp[0].ToIndexedTile(tile);
                    temp = temp[1..];
                }
            }
        }
    }
}
