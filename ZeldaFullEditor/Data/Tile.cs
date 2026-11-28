namespace ZeldaFullEditor
{
    // TODO POST MIGRATION - replace this with sheeter's

    // Tiles Information
    // iiiiiiii vhoopppc
    // i = tile index
    // v - vertical flip
    // h - horizontal flip
    // p - palette
    // o - on top?
    // c - the 9th(and most significant) bit of the character number for this sprite.

    [Serializable]
    public class Tile
    {
        /// <summary>
        /// True if high priority
        /// </summary>
        public bool Priority { get; set; }

        /// <summary>
        /// True if h flip
        /// </summary>
        public bool HFlip { get; set; }

        /// <summary>
        /// True if v flip
        /// </summary>
        public bool VFlip { get; set; }

        // TODO look into getting rid of this
        /// <summary>
        /// 0x0001 if h flip
        /// </summary>
        public ushort HFlipShort
        {
            get => (ushort) (HFlip ? 1 : 0);
            set => HFlip = value == 0x0001;
        }

        /// <summary>
        /// 0x0001 if v flip
        /// </summary>
        public ushort VFlipShort
        {
            get => (ushort) (VFlip ? 1 : 0);
            set => VFlip = value == 0x0001;
        }

        public ushort Name { get; set; }
        public byte Palette { get; set; }

        public Tile(ushort id, byte palette, bool priority, bool hflip, bool vflip)
        {
            Name = id;
            HFlip = hflip;
            VFlip = vflip;
            Priority = priority;
            Palette = palette;
        }

        public TileInfo GetTileInfo()
        {
            return new TileInfo(Name, Palette, Priority, HFlip, VFlip);
        }


        // TODO make this take in a ushort
        /// <summary>
        /// Creates a tile from game data
        /// </summary>
        public Tile(byte b1, byte b2)
        {
            Name = (ushort)(((b2 & 0x01) << 8) + (b1));
            VFlip = (b2 & 0x80) == 0x80;
            HFlip = (b2 & 0x40) == 0x40;
            Priority = (b2 & 0x20) == 0x20;
            Palette = (byte)((b2 >> 2) & 0x07);
        }

        public unsafe void SetTile(int xx, int yy, byte layer)
        {
            if (xx + (yy * 64) < 4096)
            {
                ushort t = GFX.getshortilesinfo(GetTileInfo());
                if (layer == 0)
                {

                    GFX.tilesBg1Buffer[xx + (yy * 64)] = t;
                }
                else
                {
                    GFX.tilesBg2Buffer[xx + (yy * 64)] = t;
                }
            }
        }

        public ushort getshortileinfo()
        {
            ushort value = 0;

            // vhopppcc cccccccc
            if (Priority) { value |= Constants.TilePriorityBit; };
            if (HFlip) { value |= Constants.TileHFlipBit; };
            if (VFlip) { value |= Constants.TileVFlipBit; };
            value |= (ushort)((Palette << 10) & 0x1C00);
            value |= (ushort)(Name & Constants.TileNameMask);
            return value;
        }

        public unsafe void Draw(IntPtr bitmapPointer)
        {
            // TODO: Add something here?
        }

        public unsafe void CopyTile(int x, int y, int xx, int yy)
        {
            // TODO: Add something here?
        }
    }
}
