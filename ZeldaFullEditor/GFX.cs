using System.Drawing.Imaging;
using Sheeter;
using Sheeter.Snes;
using ZeldaFullEditor.Properties;

// TODO: Move all the magic numbers to the constants.cs file.
namespace ZeldaFullEditor
{
    public static class GFX
    {
        public const int SheetHeight3bpp = 32;
        public const int SheetWidth = 128;

        public static readonly SpriteSheet[] AllSheets = new SpriteSheet[Constants.NumberOfSheets];
        public static readonly ZSBitmap FontSheet = new(128, 128);

        public static readonly ZSBitmap allgfxBitmap = new ZSBitmap(128, 7136);
        public static readonly ZSBitmap currentgfx16Bitmap = new ZSBitmap(128, 512);

        public static readonly ZSBitmap currentEditingfx16Bitmap = new ZSBitmap(128, 512);
        public static readonly ZSBitmap currentTileScreengfx16Bitmap = new ZSBitmap(128, 512);
        public static readonly ZSBitmap currentOWgfx16Bitmap = new ZSBitmap(128, 512);

        public static readonly ZSBitmap previewgfx16Bitmap = new ZSBitmap(128, 512);
        public static readonly ZSBitmap editort16Bitmap = new ZSBitmap(128, 512);
        public static readonly ZSBitmap editortileBitmap = new ZSBitmap(16, 16);

        public static readonly ZSBitmap mapgfx16Bitmap = new ZSBitmap(128, 7520);

        public static readonly ZSBitmap fontgfxBitmap = new ZSBitmap(128, 128);

        public static readonly ZSBitmap currentfontgfx16Bitmap = new ZSBitmap(172, 4096);

        public static readonly ZSBitmap mapblockset16Bitmap = new ZSBitmap(128, 8192);

        public static readonly ZSBitmap scratchblockset16Bitmap = new ZSBitmap(256, 4096);

        public static readonly ZSBitmap OverworldMapBitmap = new ZSBitmap(128, 128);
        public static readonly ZSBitmap OWActualMapBitmap = new ZSBitmap(512, 512);

        public static readonly ZSBitmap roomBgLayoutBitmap = new ZSBitmap(512, 512);

        public static readonly ZSBitmap[] previewObjectsBitmap;
        public static readonly ZSBitmap[] previewSpritesBitmap;
        public static readonly ZSBitmap[] previewChestsBitmap;

        public static ushort[] tilesBg1Buffer = new ushort[4096];
        public static readonly ZSBitmap roomBg1Bitmap = new ZSBitmap(512, 512);

        public static ushort[] tilesBg2Buffer = new ushort[4096];
        public static readonly ZSBitmap roomBg2Bitmap = new ZSBitmap(512, 512);

        public static ushort[] tilesObjectsBuffer = new ushort[4096];
        public static readonly ZSBitmap roomObjectsBitmap = new ZSBitmap(512, 512);

        public static readonly ZSBitmap editingtile16Bitmap = new ZSBitmap(16, 16);

        public static int animated_frame = 0;
        public static int animation_timer = 0;

        public static bool useOverworldGFX = false;

        public static readonly Bitmap spriteFont;
        public static readonly Bitmap moveableBlock;
        public static readonly Bitmap favStar1;
        public static readonly Bitmap favStar2;

        public static Color[] palettes = new Color[256];

        public static bool paletteWarning = true;
        public static Random random = new Random();

        public static Color[,] loadedPalettes = new Color[1, 1];

        public static Color[,] loadedSprPalettes = new Color[1, 1];

        public static byte[] spriteFontSpacing = Constants.GetFontSpacings();

        public static unsafe void DrawBG1()
        {
            var alltilesData = (byte*)currentgfx16Bitmap.Pointer;
            byte* ptr = (byte*)roomBg1Bitmap.Pointer;

            for (int yy = 0; yy < 64; yy++) // For each tile on the tile buffer
            {
                for (int xx = 0; xx < 64; xx++)
                {
                    if (tilesBg1Buffer[xx + (yy * 64)] != 0xFFFF) // Prevent draw if tile == 0xFFFF since it 0 indexed
                    {
                        TileInfo t = gettilesinfo(tilesBg1Buffer[xx + (yy * 64)]);
                        for (var yl = 0; yl < 8; yl++)
                        {
                            for (var xl = 0; xl < 4; xl++)
                            {
                                int mx = xl * (1 - t.HS) + (3 - xl) * (t.HS);
                                int my = yl * (1 - t.VS) + (7 - yl) * (t.VS);

                                // Formula information to get tile index position in the array
                                //((ID / nbrofXtiles) * (imgwidth/2) + (ID - ((ID/16)*16) ))
                                /*
                                int tx = ((t.id / 16) * 512) + ((t.id - ((t.id / 16) * 16)) * 4);
                                var pixel = alltilesData[tx + (yl * 64) + xl];
                                */

                                int ty = (t.id / 16) * 512;
                                int tx = (t.id % 16) * 4;
                                var pixel = alltilesData[(tx + ty) + (yl * 64) + xl];

                                //nx,ny = object position, xx,yy = tile position, xl,yl = pixel position

                                int index = (xx * 8) + (yy * 4096) + ((mx * 2) + (my * 512));
                                ptr[index + t.HS ^ 1] = (byte)((pixel & 0x0F) + t.palette * 16);
                                ptr[index + t.HS] = (byte)(((pixel >> 4) & 0x0F) + t.palette * 16);
                            }
                        }
                    }
                }
            }
        }

        public static unsafe void DrawBG2()
        {
            var alltilesData = (byte*)currentgfx16Bitmap.Pointer;
            byte* ptr = (byte*)roomBg2Bitmap.Pointer;

            for (int yy = 0; yy < 64; yy++) // for each tile on the tile buffer
            {
                for (int xx = 0; xx < 64; xx++)
                {
                    if (tilesBg2Buffer[xx + (yy * 64)] != 0xFFFF) // Prevent draw if tile == 0xFFFF since it 0 indexed
                    {
                        TileInfo t = gettilesinfo(tilesBg2Buffer[xx + (yy * 64)]);

                        for (var yl = 0; yl < 8; yl++)
                        {
                            for (var xl = 0; xl < 4; xl++)
                            {

                                int mx = xl * (1 - t.HS) + (3 - xl) * (t.HS);
                                int my = yl * (1 - t.VS) + (7 - yl) * (t.VS);

                                // Formula information to get tile index position in the array
                                //((ID / nbrofXtiles) * (imgwidth/2) + (ID - ((ID/16)*16) ))
                                int tx = ((t.id / 16) * 512) + ((t.id - ((t.id / 16) * 16)) * 4);
                                var pixel = alltilesData[tx + (yl * 64) + xl];
                                //nx,ny = object position, xx,yy = tile position, xl,yl = pixel position

                                int index = (xx * 8) + (yy * 4096) + ((mx * 2) + (my * 512));
                                ptr[index + t.HS ^ 1] = (byte)((pixel & 0x0F) + t.palette * 16);
                                ptr[index + t.HS] = (byte)(((pixel >> 4) & 0x0F) + t.palette * 16);
                            }
                        }
                    }
                }
            }
        }

        static GFX()
        {
            moveableBlock = new Bitmap(Resources.Mblock);
            spriteFont = new Bitmap(Resources.spriteFont);
            favStar1 = new Bitmap(Resources.starn);
            favStar2 = new Bitmap(Resources.starl);

            favStar1.MakeTransparent(Color.Fuchsia);
            favStar2.MakeTransparent(Color.Fuchsia);

            previewObjectsBitmap = new ZSBitmap[600];
            previewSpritesBitmap = new ZSBitmap[256];
            previewChestsBitmap = new ZSBitmap[76];

            for (int i = 0; i < 600; i++)
            {
                previewObjectsBitmap[i] = new ZSBitmap(64, 64);
            }

            for (int i = 0; i < 256; i++)
            {
                previewSpritesBitmap[i] = new ZSBitmap(64, 64);
            }

            for (int i = 0; i < 76; i++)
            {
                previewChestsBitmap[i] = new ZSBitmap(64, 64);
            }

            for (int i = 0; i < 4096; i++)
            {
                tilesBg1Buffer[i] = 0xFFFF;
                tilesBg2Buffer[i] = 0xFFFF;
            }
        }

        public static void CreateFontGfxData(byte[] romData)
        {
            Snes2bppTile.CreateSpanFromBytes(romData, Constants.gfx_font, 0x1000).CopyToIndexedImage(FontSheet);
        }

        public static void CreateAllGfxData(byte[] romData)
        {
            using var rent = TemporaryArray.Rent(0x8000, out byte[] decompBuffer);

            for (int i = 0; i < Constants.NumberOfSheets; i++)
            {
                (bool is3bpp, bool isCompressed) = i switch
                {
                    // uncompressed 3bpp
                    >= 0x73 and <= 0x7E => (true, false),

                    // compressed 2bpp
                    0x71 or // weird pointer that dupes 0xDD
                    (>= 0xDA and <= 0xDE) => (false, true),

                    // Everything else is compressed 3bpp
                    _ => (true, true),
                };

                SpriteSheet sheet;

                if (is3bpp)
                {
                    sheet = new Sheet3bpp()
                    {
                        IsCompressed = isCompressed,
                        SheetID = (byte) i,
                    };
                }
                else
                {
                    sheet = new Sheet2bpp()
                    {
                        IsCompressed = isCompressed,
                        SheetID = (byte) i,
                    };
                }

                AllSheets[i]?.Dispose();
                AllSheets[i] = sheet;

                bool decompressed = Compression.TryDecompress(
                    ROM.GetSpanAtSnesAddress(ROM.GetGfxSheetPointer(i)),
                    decompBuffer,
                    sheet.DataSize
                );

                if (!decompressed)
                {
                    // TODO throw or handle
                }
                else
                {
                    var data = decompBuffer.AsSpan(0, sheet.DataSize);

                    if (is3bpp)
                    {
                        Snes3bppTile.CreateSpanFromBytes(data).CopyToIndexedImage(sheet);
                    }
                    else
                    {
                        Snes2bppTile.CreateSpanFromBytes(data).CopyToIndexedImage(sheet);
                    }
                }
            }
        }

        public static TileInfo gettilesinfo(ushort tile)
        {
            // vhopppcc cccccccc
            ushort tid = (ushort)(tile & Constants.TileNameMask);
            byte p = (byte)((tile >> 10) & 0x07);

            bool o = (tile & Constants.TilePriorityBit) == Constants.TilePriorityBit;
            bool h = (tile & Constants.TileHFlipBit) == Constants.TileHFlipBit;
            bool v = (tile & Constants.TileVFlipBit) == Constants.TileVFlipBit;

            return new TileInfo(tid, p, o, h, v);
        }

        public static ushort getshortilesinfo(TileInfo t)
        {
            ushort tinfo = 0;
            // vhopppcc cccccccc
            tinfo |= t.id;
            tinfo |= (ushort)(t.palette << 10);

            if (t.O)
            {
                tinfo |= Constants.TilePriorityBit;
            }
            if (t.H)
            {
                tinfo |= Constants.TileHFlipBit;
            }
            if (t.V)
            {
                tinfo |= Constants.TileVFlipBit;
            }

            return tinfo;
        }

        public static Color getColor(short c)
        {
            return Color.FromArgb(SnesColor.GetRgbFromSnesColorValue(c));
        }

        // Todo: Change palette system entirely
        // TODO magic number
        // Palettes must be loaded on rom load then being able to be modified - Done
        // without affecting the rom directly - Done
        // Change the way the room load the palettes, here change the code to load from the Palettes class
        public static Color[,] LoadDungeonPalette(byte id)
        {
            Color[,] palettes = new Color[16, 8];

            // id = dungeon palette id
            byte dungeon_palette_ptr = GfxGroups.paletteGfx[id][0]; //id of the 1st group of 4

            ushort palette_pos = (ushort)((ROM.DATA[0xDEC4B + dungeon_palette_ptr + 1] << 8) + ROM.DATA[0xDEC4B + dungeon_palette_ptr]);
            int pId = (palette_pos / 180);

            int i = 0;
            /*
            for (int y = 0; y < 2; y++)
            {
                for (int x = 0; x < 16; x++)
                {
                    palettes[x, y] = Color.Black;
                }
            }
            */

            int j = 0;
            for (int y = 0; y < 2; y++)
            {
                for (int x = 0; x < 16; x++)
                {
                    // Hud Palette load from hud array instead of rom
                    //getColor((short)((ROM.DATA[0xDD660 + 1 + j] << 8) + (ROM.DATA[0xDD660 + j])));
                    palettes[x, y] = Palettes.HudPalettes[0][j++];
                }
            }

            for (int y = 2; y < 8; y++)
            {
                for (int x = 0; x < 16; x++)
                {
                    if (x == 0)
                    {
                        palettes[x, y] = Color.Black;
                        continue;
                    }

                    // In order to make it possible to use expanded data, I'm adding this check here to prevent ZS
                    // rom crashing if a value above one of the valid palette values is found.
                    if (pId >= 20 && paletteWarning)
                    {
                        DialogResult check = MessageBox.Show(
                        "Error: Invalid value for Dungeon palette number 0x" + id.ToString("X2") + " detected.\n" +
                        "Note, the palette will still save as this value however the palette will not draw correctly within ZScream.\n" +
                        "Press OK to no longer see this error.",
                        "Palette Error",
                        MessageBoxButtons.OKCancel);

                        if (check == DialogResult.OK)
                        {
                            paletteWarning = false;
                        }
                    }

                    // Dungeon Palette
                    if (pId < 20)
                    {
                        //palettes[x, y] = getColor((short)((ROM.DATA[Constants.dungeons_palettes + palette_pos + 1 + i] << 8) + ROM.DATA[Constants.dungeons_palettes + palette_pos + i]));
                        palettes[x, y] = Palettes.DungeonsMainPalettes[pId][i];
                    }
                    else
                    {
                        // Our palette is invlaid, so instead just make up a random color to show instead of throwing an error.
                        palettes[x, y] = Color.FromArgb(255, random.Next(0, 255), random.Next(0, 255), random.Next(0, 255));
                    }
                    
                    if (x == 8)
                    {
                        palettes[x, y] = Color.Black;
                    }

                    i++;
                }
            }

            return palettes;
        }

        // TODO: clean up magic numbers
        public static Color[,] LoadSpritesPalette(byte id)
        {
            Color[,] palettes = new Color[16, 8];
            byte sprite1_palette_ptr = ROM.DATA[Constants.dungeons_palettes_groups + (id * 4) + 1]; // ID of the 1st group of 4
            byte sprite2_palette_ptr = (byte)(ROM.DATA[Constants.dungeons_palettes_groups + (id * 4) + 2] * 2); // ID of the 1st group of 4
            byte sprite3_palette_ptr = (byte)(ROM.DATA[Constants.dungeons_palettes_groups + (id * 4) + 3] * 2); // ID of the 1st group of 4
                                                                                                                // Console.WriteLine(sprite2_palette_ptr);
            ushort palette_pos1 = (ROM.DATA[0xDEBC6 + sprite1_palette_ptr]); // /14
            ushort palette_pos2 = (ushort)((ROM.DATA[0xDEBD6 + sprite2_palette_ptr + 1] << 8) + ROM.DATA[0xDEBD6 + sprite2_palette_ptr]);// /14
            ushort palette_pos3 = (ushort)((ROM.DATA[0xDEBD6 + sprite3_palette_ptr + 1] << 8) + ROM.DATA[0xDEBD6 + sprite3_palette_ptr]);// /14
                                                                                                                                         //short palette_pos4 = (short)(ROM.DATA[0xDEBC6 + 10]); // 140?

            // In order to make it possible to use expanded data, I'm adding this check here to prevent ZS
            // rom crashing if a value above one of the valid palette values is found.
            if (paletteWarning)
            {
                if (palette_pos1 / 14 >= 12)
                {
                    DialogResult check = MessageBox.Show(
                    "Error: Invalid value for sprite palette 1 number 0x" + id.ToString("X2") + " detected.\n" +
                    "Note, the palette will still save as this value however the palette will not draw correctly within ZScream.\n" +
                    "Press OK to no longer see this error.",
                    "Palette Error",
                    MessageBoxButtons.OKCancel);

                    if (check == DialogResult.OK)
                    {
                        paletteWarning = false;
                    }
                }
                else if (palette_pos2 / 14 >= 24)
                {
                    DialogResult check = MessageBox.Show(
                    "Error: Invalid value for sprite palette 2 number 0x" + id.ToString("X2") + " detected.\n" +
                    "Note, the palette will still save as this value however the palette will not draw correctly within ZScream.\n" +
                    "Press OK to no longer see this error.",
                    "Palette Error",
                    MessageBoxButtons.OKCancel);

                    if (check == DialogResult.OK)
                    {
                        paletteWarning = false;
                    }
                }
                else if (palette_pos3 / 14 >= 24)
                {
                    DialogResult check = MessageBox.Show(
                    "Error: Invalid value for sprite palette 3 number 0x" + id.ToString("X2") + " detected.\n" +
                    "Note, the palette will still save as this value however the palette will not draw correctly within ZScream.\n" +
                    "Press OK to no longer see this error.",
                    "Palette Error",
                    MessageBoxButtons.OKCancel);

                    if (check == DialogResult.OK)
                    {
                        paletteWarning = false;
                    }
                }
            }

            // ID = dungeon palette id
            palettes[9, 5] = Palettes.SwordsPalettes[0][0];
            palettes[10, 5] = Palettes.SwordsPalettes[0][1];
            palettes[11, 5] = Palettes.SwordsPalettes[0][2];
            palettes[12, 5] = Palettes.ShieldsPalettes[0][0];
            palettes[13, 5] = Palettes.ShieldsPalettes[0][1];
            palettes[14, 5] = Palettes.ShieldsPalettes[0][2];
            palettes[15, 5] = Palettes.ShieldsPalettes[0][3];

            for (int x = 0; x < 15; x++)
            {
                if (x < 7)
                {
                    if ((palette_pos1 / 14) < 12)
                    {
                        palettes[x + 1, 0] = Palettes.SpritesAux1Palettes[palette_pos1 / 14][x];
                    }
                    else
                    {
                        // Our palette is invlaid, so instead just make up a random color to show instead of throwing an error.
                        palettes[x + 1, 0] = Color.FromArgb(255, random.Next(0, 255), random.Next(0, 255), random.Next(0, 255));
                    }
                    
                    if ((palette_pos2 / 14) < 11)
                    {
                        palettes[x + 1, 5] = Palettes.SpritesAux3Palettes[palette_pos2 / 14][x];
                    }
                    else
                    {
                        // Our palette is invlaid, so instead just make up a random color to show instead of throwing an error.
                        palettes[x + 1, 0] = Color.FromArgb(255, random.Next(0, 255), random.Next(0, 255), random.Next(0, 255));
                    }

                    if ((palette_pos3 / 14) < 24)
                    {
                        palettes[x + 1, 6] = Palettes.SpritesAux3Palettes[palette_pos3 / 14][x];
                    }
                    else
                    {
                        // Our palette is invlaid, so instead just make up a random color to show instead of throwing an error.
                        palettes[x + 1, 0] = Color.FromArgb(255, random.Next(0, 255), random.Next(0, 255), random.Next(0, 255));
                    }
                }
                else
                {
                    palettes[x + 1, 0] = GFX.loadedPalettes[x - 7, 2];
                    if (x < 14)
                    {
                        palettes[x + 2, 6] = Palettes.SpritesAux2Palettes[10][x - 7];
                    }
                }

                // SP-1
                //getColor((ushort)((ROM.DATA[0xDD218 + i + 1] << 8) + ROM.DATA[0xDD218 + i]));
                palettes[x + 1, 1] = Palettes.GlobalSpritePalettes[0][x];
                // SP-2
                palettes[x + 1, 2] = Palettes.GlobalSpritePalettes[0][x + 15];
                // SP-3
                palettes[x + 1, 3] = Palettes.GlobalSpritePalettes[0][x + 30];
                // SP-4
                palettes[x + 1, 4] = Palettes.GlobalSpritePalettes[0][x + 45];

                //SP-6
                /*
                palettes[x + 1, 12] = getColor((ushort)((ROM.DATA[0xDD4E0 AUX3 + palette_pos3 + i + 1] << 8) + ROM.DATA[0xDD4E0 + palette_pos3 + i]));
                palettes[x + 1, 13] = getColor((ushort)((ROM.DATA[0xDD446 AUX2 + palette_pos4 + i + 1] << 8) + ROM.DATA[0xDD446 + palette_pos4 + i])); //liftable objects
                */

                // IF GHOST PALETTE?
                // SP-7 ???? WTF IT LINK PALETTE
                //palettes[x + 1, 14] = getColor((ushort)((ROM.DATA[0xDD39E + palette_pos1 + i + 1] << 8) + ROM.DATA[0xDD39E + palette_pos1 + i]));
            }

            return palettes;
        }

        public static void LoadOverworldMap()
        {
            var mode7gfx = ROM.GetSpanAtSnesAddress(0x18C000);

            var tiles = SnesMode7Tile.CreateSpanFromBytes(mode7gfx[..0x4000]);
            tiles.CopyToIndexedImage(OverworldMapBitmap);

            UpdatePalette(false);
        }

        public static void UpdatePalette(bool darkWorld)
        {
            int offset = 0;
            if (darkWorld)
            {
                offset = 1;
            }

            ColorPalette cp = OverworldMapBitmap.Palette;
            for (int i = 0; i < 128; i++)
            {
                // 55B27 = US LW
                // 55C27 = US DW
                cp.Entries[i] = Palettes.OverworldMiniMapPalettes[offset][i];
            }

            int k = 0;
            int j = 0;
            for (int y = 10; y < 14; y++)
            {
                for (int x = 0; x < 15; x++)
                {
                    cp.Entries[145 + k] = Palettes.GlobalSpritePalettes[0][j++];
                    k++;
                }

                k++;
            }

            OverworldMapBitmap.Palette = cp;
            OWActualMapBitmap.Palette = cp;
        }

        public static void drawText(Graphics g, int x, int y, string text, ImageAttributes ai = null, bool x2 = false)
        {
            text = text.ToUpper();
            int cpos = 0;
            for (int i = 0; i < text.Length; i++)
            {
                byte arrayPos = (byte)(text[i] - 32);
                if ((byte)text[i] == 10)
                {
                    y += 10;
                    cpos = 0;
                    continue;
                }

                if (ai == null)
                {
                    if (x2)
                    {
                        g.DrawImage(spriteFont, new Rectangle(x + cpos, y, 16, 16), arrayPos * 8, 0, 8, 8, GraphicsUnit.Pixel);
                    }
                    else
                    {
                        g.DrawImage(spriteFont, new Rectangle(x + cpos, y, 8, 8), arrayPos * 8, 0, 8, 8, GraphicsUnit.Pixel);
                    }
                }
                else
                {
                    g.DrawImage(spriteFont, new Rectangle(x + cpos, y, 8, 8), arrayPos * 8, 0, 8, 8, GraphicsUnit.Pixel, ai);
                }

                if (arrayPos > spriteFontSpacing.Length - 1)
                {
                    cpos += 8;
                    continue;
                }

                if (x2)
                {
                    cpos += (spriteFontSpacing[arrayPos] * 2);
                }
                else
                {
                    cpos += spriteFontSpacing[arrayPos];
                }
            }
        }
    }
}
