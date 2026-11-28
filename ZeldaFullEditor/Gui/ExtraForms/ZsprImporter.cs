using System.Text;
using Sheeter;
using Sheeter.Snes;

namespace ZeldaFullEditor.Gui.ExtraForms
{
    public partial class ZsprImporter : Form
    {
        PointeredImage ptrImage = new PointeredImage(128, 448);
        Color[] pal1 = new Color[64];
        byte[] gfxData = new byte[0x7000];
        public ZsprImporter(string image)
        {
            InitializeComponent();

            using var f = new FileStream(image, FileMode.Open,FileAccess.Read);
            using var br = new BinaryReader(f);

            byte[] header = { br.ReadByte(), br.ReadByte(), br.ReadByte(), br.ReadByte() };
            if (header[0] == 0x5A && header[1] == 0x53 && header[2] == 0x50 && header[3] == 0x52) // this is a recognized ZSPR file
            {
                byte version = br.ReadByte();
                int checksum = br.ReadInt32();
                int dataStart = br.ReadInt32();
                ushort length = br.ReadUInt16();
                int dataPalStart = br.ReadInt32();
                ushort lengthPal = br.ReadUInt16();
                ushort sprType = br.ReadUInt16();

                br.ReadInt16(); // 6 empty bytes
                br.ReadInt32();

                long npos = br.BaseStream.Position;

                _ = br.ReadUInt16();

                int count = 2;
                while (true)
                {
                    if (br.ReadUInt16() == 0)
                    {
                        break;
                    }
                    count += 2;
                }
                
                br.BaseStream.Seek(npos, SeekOrigin.Begin);
                byte[] displayTextBytes = br.ReadBytes(count);
                string displayText = Encoding.Unicode.GetString(displayTextBytes);
                _ = br.ReadUInt16(); // burn the 2 zero bytes

                npos = br.BaseStream.Position;

                _ = br.ReadUInt16();

                count = 2;
                while (true)
                {
                    if (br.ReadUInt16() == 0)
                    {
                        break;
                    }

                    count += 2;
                }

                br.BaseStream.Seek(npos, SeekOrigin.Begin);
                byte[] displayAuthorBytes = br.ReadBytes(count);
                string author = Encoding.Unicode.GetString(displayAuthorBytes);
                //string displayText = br.ReadString();
                //string author = br.ReadString();

                labelInfos.Text = $"{displayText}\r\n{author}\r\n{version}";

                br.BaseStream.Seek(dataStart, SeekOrigin.Begin);
                br.ReadExactly(gfxData);

                ptrImage.Draw8bppTiles(0, 0, Snes4bppTile.CreateSpanFromBytes(gfxData).ConvertAllToIndexed().AsBytes(), 16, 0, 0);


                br.BaseStream.Seek(dataPalStart, SeekOrigin.Begin);
                pal1[0] = Color.FromArgb(220, 220, 220);
                for (int i = 0; i < 15; i++)
                {
                    pal1[i+1] = GFX.getColor(br.ReadInt16());
                    ptrImage.UpdatePalettes(pal1);

                }
                for (int i = 0; i < 15; i++)
                {
                    pal1[i + 17] = GFX.getColor(br.ReadInt16());

                }
                for (int i = 0; i < 15; i++)
                {
                    pal1[i + 33] = GFX.getColor(br.ReadInt16());

                }
                for (int i = 0; i < 15; i++)
                {
                    pal1[i + 49] = GFX.getColor(br.ReadInt16());

                }
            }
        }

        private void ZsprImporter_Load(object? sender, EventArgs e)
        {

        }

        private void gfxPicturebox_Paint(object? sender, PaintEventArgs e)
        {
            e.Graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
            e.Graphics.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
            e.Graphics.DrawImage(ptrImage.bitmap, new Rectangle(0, 0, 256, 896), new Rectangle(0, 0, 128, 448), GraphicsUnit.Pixel);
        }

        private void palettePicturebox_Paint(object? sender, PaintEventArgs e)
        {
            for (int i = 0; i < 64; i++)
            {
                using var brush = new SolidBrush(pal1[i]);
                e.Graphics.FillRectangle(brush, new Rectangle((i &0xF) << 4, i & ~0xF, 16, 16));
            }
        }

        private void button2_Click(object? sender, EventArgs e)
        {
            Close();
        }

        private void button1_Click(object? sender, EventArgs e)
        {
            if (checkBox1.Checked)
            {
                ROM.Write(0x80000, gfxData);
            }
            if (checkBox2.Checked)
            {
                for(int i = 0; i<15;i++)
                {
                    Palettes.ArmorPalettes[0][i] = pal1[i + 1];
                    Palettes.ArmorPalettes[1][i] = pal1[i + 17];
                    Palettes.ArmorPalettes[2][i] = pal1[i + 33];
                    Palettes.ArmorPalettes[3][i] = pal1[i + 49];
                }
            }

            Close();
        }

    }
}
