using System.Drawing.Imaging;
using Sheeter;
using Sheeter.Snes;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace ZeldaFullEditor.Gui
{
    public partial class GfxImportExport : UserControl
    {
        DungeonMain _mainForm;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int SelectedSheetId {
            get;
            set
            {
                if (field != value)
                {
                    SelectedSheet = GFX.AllSheets[value];
                }
                field = value;
            }
        }

        public SpriteSheet SelectedSheet { get; private set; } = DummySheet.Dummy;

        public PaletteEditor? paletteForm = null;
        public GfxGroupsForm? gfxGroupsForm = null;

        int selectedPal = 0;

        public GfxImportExport(DungeonMain mainForm)
        {
            _mainForm = mainForm;

            InitializeComponent();
        }

        private void pasteIndexed_Click(object? sender, EventArgs e)
        {
            byte[] data = ImgClipboard.GetImageData();
            int nbrColor = 16;

            if (data[32] != 0x00)
            {
                nbrColor = data[32];
            }

            int pos = data[0] + (nbrColor * 4); // Palette data useless for now
            unsafe
            {
                byte* gdata = (byte*)GFX.allgfxBitmap.Pointer;
                int spos = 0;
                //byte* allgfx16Data2 = (byte*)allgfx16EDITPtr.ToPointer();

                for (int y = 31; y >= 0; y--)
                {
                    for (int x = 0; x < 64; x++)
                    {
                        gdata[spos + (SelectedSheetId * Constants.UncompressedSheetSize)] = data[pos + (x + (y * 64))];
                        spos++;
                    }
                }
            }

            allgfxPicturebox.Refresh();
        }

        private void allgfxPicturebox_MouseDown(object? sender, MouseEventArgs e)
        {
            SelectedSheetId = e.Y / 64;
            allgfxPicturebox.Refresh();

            int bitDepth = GFX.AllSheets[SelectedSheetId].BitsPerPixel;

            selectedLabel.Text = $"Selected sheet: {SelectedSheetId:X2} ({bitDepth}bpp)";
        }

        // TODO change this to only draw the visible images directly from the AllSheets
        private void allgfxPicturebox_Paint(object? sender, PaintEventArgs e)
        {
            e.Graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.HighSpeed;
            e.Graphics.DrawImage(GFX.allgfxBitmap, Constants.Rect_0_0_256_14272, Constants.Rect_0_0_128_7136, GraphicsUnit.Pixel);
            e.Graphics.DrawRectangle(Constants.AquaPen2, new Rectangle(0, SelectedSheetId * 64, 256, 64));
            //2bpp debug
            //e.Graphics.DrawImage(GFX.allgfx2bppBitmap, new Rectangle(0, 0, 256, 896), new Rectangle(0, 0, 128, 448), GraphicsUnit.Pixel);
        }

        private void button1_Click(object? sender, EventArgs e)
        {
            SaveFileDialog sfd = new SaveFileDialog();
            sfd.Filter = "all *.bin |*.bin";

            if (sfd.ShowDialog() == DialogResult.OK)
            {
                IndexedTile[] tmp = SelectedSheet.Image.CreateIndexedTiles();

                using FileStream fs = new FileStream(sfd.FileName, FileMode.Create, FileAccess.Write);

                if (SelectedSheet.BitsPerPixel is 2)
                {
                    fs.Write(tmp.ConvertAllTo<Snes2bppTile>().AsBytes());
                }
                else if (SelectedSheet.BitsPerPixel is 3)
                {
                    fs.Write(tmp.ConvertAllTo<Snes3bppTile>().AsBytes());
                }
            }
        }

        /// <summary>
        /// Saves all gfx.
        /// </summary>
        /// <returns> True if saving failed.  </returns>
        public bool SaveAllGfx()
        {
            // TODO allow for expansion into other areas
            Span<byte> vanillaGraphicsArea = ROM.DATA.AsSpan(Constants.VanillaGraphicsStart, Constants.VanillaGraphicsDataSize);

            // TODO change these to read 16
            int gfxPointer1 = Utils.SnesToPc((ROM.DATA[Constants.gfx_1_pointer + 1] << 8) + (ROM.DATA[Constants.gfx_1_pointer]));
            int gfxPointer2 = Utils.SnesToPc((ROM.DATA[Constants.gfx_2_pointer + 1] << 8) + (ROM.DATA[Constants.gfx_2_pointer]));
            int gfxPointer3 = Utils.SnesToPc((ROM.DATA[Constants.gfx_3_pointer + 1] << 8) + (ROM.DATA[Constants.gfx_3_pointer]));

            Span<byte> bankBytes = ROM.DATA.AsSpan(gfxPointer1);
            Span<byte> highBytes = ROM.DATA.AsSpan(gfxPointer2);
            Span<byte> lowBytes = ROM.DATA.AsSpan(gfxPointer3);

            using var rent = TemporaryArray.Rent(0x4000, out byte[] compressionBuffer);

            Span<byte> writeArea = vanillaGraphicsArea;

            int totalSize = 0;
            bool result = true;

            foreach (var sheet in GFX.AllSheets)
            {
                int dataSize = sheet.DataSize;

                int writtenSize = 0;

                int address = 0;

                Span<byte> target = compressionBuffer.AsSpan();
                ReadOnlySpan<byte> payload = compressionBuffer.AsSpan();

                TiledIndexedBitmapViewport vp = new(sheet);

                //
                // swap target to the rom if we're not compressed
                //
                if (!sheet.IsCompressed)
                {
                    target = writeArea;
                }

                //
                // convert the data
                //
                if (sheet.BitsPerPixel is 2)
                {
                    var w = Snes2bppTile.CreateSpanFromBytes(target);
                    payload = w.AsBytes();
                    foreach (var tile in vp)
                    {
                        tile.ConvertTo(ref w[0]);
                        w = w[1..];
                    }
                }
                else if (sheet.BitsPerPixel is 3)
                {
                    var w = Snes3bppTile.CreateSpanFromBytes(target);
                    payload = w.AsBytes();
                    foreach (var tile in vp)
                    {
                        tile.ConvertTo(ref w[0]);
                        w = w[1..];
                    }
                }

                //
                // if compressed, handle that
                //
                if (sheet.IsCompressed)
                {
                    // TODO make TryCompressTo
                    byte[] cbytes = ZCompressLibrary.Compress.ALTTPCompressGraphics(
                        target,
                        0,
                        Constants.Uncompressed3BPPSize);

                    if (cbytes == null)
                    {
                        result = true;
                        return result;
                    }

                    cbytes.CopyTo(writeArea);
                }

                //
                // adjust rom address
                //
                bankBytes[0] = (byte) (address >> 16);
                highBytes[0] = (byte) (address >> 8);
                lowBytes[0] = (byte) address;

                bankBytes = bankBytes[1..];
                highBytes = highBytes[1..];
                lowBytes = lowBytes[1..];

                //
                // advance buffer
                //

                writeArea = writeArea[writtenSize..];
                address += writtenSize;
                totalSize += writtenSize;
            }

            infoLabel.Text = $"Compressed size: 0x{totalSize:X6}\r\nAvailable space: 0x{Constants.VanillaGraphicsDataSize - totalSize:X6}";

            Console.WriteLine("Graphics written to ROM");

            return !result;
        }

        private void palettePicturebox_Paint(object? sender, PaintEventArgs e)
        {
            for (int i = 0; i < 256; i++)
            {
                if (radioButton1.Checked)
                {
#warning MEMORY LEAK
                    e.Graphics.FillRectangle(new SolidBrush(GFX.roomBg1Bitmap.Palette.Entries[i]), new Rectangle((i % 16) * 16, (i / 16) * 16, 16, 16));
                }
                else
                {
#warning MEMORY LEAK
                    e.Graphics.FillRectangle(new SolidBrush(GFX.mapgfx16Bitmap.Palette.Entries[i]), new Rectangle((i % 16) * 16, (i / 16) * 16, 16, 16));
                }
            }

            e.Graphics.DrawRectangle(Pens.Lime, new Rectangle(0, selectedPal * 16, 256, 16));
        }

        // TODO: Test and use this rewritten function.
        /*
        private void palettePicturebox_Paint(object? sender, PaintEventArgs e)
        {
            ColorPalette source;

            if (radioButton1.Checked)
            {
                source = GFX.roomBg1Bitmap.Palette;
            }
            else
            {
                source = GFX.mapgfx16Bitmap.Palette;
            }

            for (int i = 0; i < 256; i++)
            {
                e.Graphics.FillRectangle(new SolidBrush(source.Entries[i]), new Rectangle((i % 16) * 16, i & ~0xF, 16, 16));
            }

            e.Graphics.DrawRectangle(Pens.Lime, new Rectangle(0, selectedPal * 16, 256, 16));
        }
        */

        private void radioButton2_CheckedChanged(object? sender, EventArgs e)
        {
            palettePicturebox.Refresh();
        }

        private void palettePicturebox_MouseDown(object? sender, MouseEventArgs e)
        {
            selectedPal = e.Y / 16;
            bool rightSide = false;
            if (e.X >= 128)
            {
                rightSide = true;
            }

            ColorPalette cp = GFX.allgfxBitmap.Palette;
            for (int i = 0; i < 16; i++)
            {
                if (radioButton1.Checked)
                {
                    if (rightSide)
                    {
                        cp.Entries[i] = GFX.roomBg1Bitmap.Palette.Entries[(i + selectedPal * 16) + 8];
                    }
                    else
                    {
                        cp.Entries[i] = GFX.roomBg1Bitmap.Palette.Entries[(i + selectedPal * 16)];
                    }
                }
                else
                {

                    if (rightSide)
                    {
                        cp.Entries[i] = GFX.mapgfx16Bitmap.Palette.Entries[(i + selectedPal * 16) + 8];
                    }
                    else
                    {
                        cp.Entries[i] = GFX.mapgfx16Bitmap.Palette.Entries[(i + selectedPal * 16)];
                    }
                }
            }

            GFX.allgfxBitmap.Palette = cp;
            allgfxPicturebox.Refresh();
            palettePicturebox.Refresh();
        }

        private static byte[] GetClipboardPalette()
        {
            byte[] pdata = new byte[64];
            for (int i = 0; i < 16; i++)
            {
                pdata[(i * 4) + 0] = GFX.allgfxBitmap.Palette.Entries[i].B;
                pdata[(i * 4) + 1] = GFX.allgfxBitmap.Palette.Entries[i].G;
                pdata[(i * 4) + 2] = GFX.allgfxBitmap.Palette.Entries[i].R;
                pdata[(i * 4) + 3] = GFX.allgfxBitmap.Palette.Entries[i].A;
            }
            return pdata;
        }


        private void copyIndexed_Click(object? sender, EventArgs e)
        {
            byte[] sdata = [..((IndexedBitmap) SelectedSheet).GetPixelSpan()];
            byte[] pdata = GetClipboardPalette();
            ImgClipboard.SetImageData(sdata, pdata);
        }

        private void copy24bpp_Click(object? sender, EventArgs e)
        {
            byte[] sdata = [..((IndexedBitmap) SelectedSheet).GetPixelSpan()];
            byte[] pdata = GetClipboardPalette();
            ImgClipboard.SetImageDataWithPal(sdata, pdata, SelectedSheet.BitsPerPixel is 2);
        }

        public void copy()
        {
            copy24bpp_Click(null, null);
        }

        public void paste()
        {
            paste24bpp_Click(null, null);
        }

        private void paste24bpp_Click(object? sender, EventArgs e)
        {
            if (Clipboard.ContainsImage())
            {
                if (Clipboard.GetImage() is not Bitmap image)
                {
                    UIText.ShowError("Unable to get image.");
                    return;
                }

                int width = SelectedSheet.Width;
                int height = SelectedSheet.Height;

                if (image.Width != width || (image.Height - 8) != height)
                {
                    UIText.ShowError($"The image dimensions ({image.Width} x {image.Height}) did not match " +
                        $"the expected dimensions ({SelectedSheet.Width} x {SelectedSheet.Height + 8}).");
                    return;
                }

                int colorsPerPalette = 1 << SelectedSheet.BitsPerPixel;
                BitmapData? bd = null;

                try
                {
                    using var rent = TemporaryArray.Rent(0x4000, out byte[] decompTemp);
                    bd = image.LockBits(new(0, 0, image.Width, image.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);

                    unsafe
                    {
                        SheeterBitmap tmpSheet = new(width, height, bd.Stride, bd.Scan0);

                        byte* paletteData = (byte*)bd.Scan0.ToPointer();

                        SinglePalette palette = colorsPerPalette switch {
                            4 => new Palette4(),
                            8 => new Palette8(),
                            _ => throw new NotSupportedException()
                        };

                        // TODO wtf is this -4800?????
                        for (int i = 0; i < colorsPerPalette; i++)
                        {
                            palette[i] = new SheetColor(paletteData[(i * 32) + 2 - 0x4800], paletteData[(i * 32) + 1 - 0x4800], paletteData[(i * 32) - 0x4800]);
                        }

                        var indexed = tmpSheet.CreateIndexedTiles(palette);

                        foreach (var tile in new TiledIndexedBitmapViewport(SelectedSheet))
                        {
                            indexed[0].CopyTo(tile);
                            indexed = indexed[1..];
                        }
                    }
                }
                finally
                {

                    if (bd is not null)
                    {
                        image.UnlockBits(bd);
                    }                   
                }

                _mainForm.activeScene.room.reloadGfx();
                _mainForm.activeScene.DrawRoom();
                _mainForm.activeScene.Refresh();
                allgfxPicturebox.Refresh();
                _mainForm.overworldEditor.overworld.InvalidateMaps();
            }
        }

        public void GfxImportExport_Load()
        {
            gfxGroupsForm ??= new GfxGroupsForm(_mainForm);
            paletteForm ??= new PaletteEditor(_mainForm);

            panel2.Controls.Add(_mainForm.gfxGroupsForm);
            panel2.Controls.Add(paletteForm);

            gfxGroupsForm.Location = Constants.Point_0_0;
            paletteForm.Location = new Point(0, 354);

            Refresh();
        }

        private void button3_Click_1(object? sender, EventArgs e)
        {
            OpenFileDialog ofd = new()
            {
                Filter = "Binary files (*.bin) |*.bin"
            };

            if (ofd.ShowDialog() == DialogResult.OK)
            {
                using FileStream fs = new(ofd.FileName, FileMode.Open, FileAccess.Read);

                if (fs.Length > Constants.UncompressedSheetSize)
                {
                    if (MessageBox.Show("This graphics file is larger than expected. Do you wish to proceed?", "Warning", MessageBoxButtons.YesNo) == DialogResult.No)
                    {
                        return;
                    }
                }

                using var rent = TemporaryArray.Rent(0x4000, out byte[] buffer);

                fs.ReadExactly(buffer);

                Span<byte> data = buffer.AsSpan(0, SelectedSheet.DataSize);
                if (SelectedSheet.BitsPerPixel is 3)
                {
                    Snes3bppTile.CreateSpanFromBytes(data).CopyToIndexedImage(SelectedSheet);
                }
                else if (SelectedSheet.BitsPerPixel is 2)
                {
                    Snes2bppTile.CreateSpanFromBytes(data).CopyToIndexedImage(SelectedSheet);
                }
            }
        }

        private void button2_Click(object? sender, EventArgs e)
        {

        }
    }
}
