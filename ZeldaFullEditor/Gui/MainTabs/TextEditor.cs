using System.Data;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using ZeldaFullEditor.Data;
using ZeldaFullEditor.Gui.TextEditorExtra;

namespace ZeldaFullEditor
{
    public partial class TextEditor : UserControl
    {
        private const byte BankingId = 0x80;
        private const string BankSwapToken = "BANK";
        public const string DictionaryToken = "D";
        public const byte DictionaryBase = 0x88;
        public const byte NumberOfDictionaryEntries = 0x61;
        private const int DictionarySize = 0xEC8D9 - 0xEC7C7;
        public const byte MessageTerminator = 0x7F;
        public const byte NumberOfCharacters = 100;
        private bool NeedRefresh = false;

        readonly byte[] widthArray = new byte[NumberOfCharacters];
        static readonly int defaultColor = 6;
        readonly string romname = string.Empty;

        int textLine = 0;
        int textPos = 0;
        int shownLines = 0;
        int selectedTile = 0;
        bool skipNext = false;
        bool fromForm = false;

        public readonly List<MessageData> AllMessages = [];
        public readonly List<MessageData> DisplayedMessages = new List<MessageData>();
        private MessageData? CurrentMessage;

        private static readonly Pen CharHilite = new Pen(Brushes.HotPink, 2);
        private static readonly Pen GridHilite = new Pen(Color.FromArgb(0x77CCCCCC), 2);

        public static readonly List<DictionaryEntry> WordDictionary = [];

        public TextEditor()
        {
            InitializeComponent();
            TextCommandList.Items.AddRange(TextCommands.Values.ToArray());
            SpecialsList.Items.AddRange(SpecialChars.Values.ToArray());
            pictureBox1.MouseWheel += new MouseEventHandler(PictureBox1_MouseWheel);
            textListbox.DrawItem += TextListbox_DrawItem;
            textListbox.MeasureItem += TextListbox_MeasureItem;
        }

        public static string ReplaceAllDictionaryWords(string str)
        {
            string temp = str;

            foreach (DictionaryEntry dictionaryEntry in WordDictionary)
            {
                if (dictionaryEntry.ContainedInString(temp))
                {
                    temp = dictionaryEntry.ReplaceInstancesOfIn(temp);
                }
            }

            return temp;
        }

        internal static ParsedElement? FindMatchingElement(string str)
        {
            Match match;

            foreach (TextElement textElement in SpecialChars.Values)
            {
                match = textElement.MatchMe(str);

                if (match.Success)
                {
                    if (textElement.HasArgument)
                    {
                        return new ParsedElement(textElement, byte.Parse(match.Groups[1].Value, NumberStyles.HexNumber));
                    }
                    else
                    {
                        return new ParsedElement(textElement, 0);
                    }
                }
            }

            // See if dictionary entry.
            match = DictionaryElement.MatchMe(str);
            if (match.Success)
            {
                return new ParsedElement(
                    DictionaryElement,
                    (byte) (DictionaryBase + byte.Parse(match.Groups[1].Value, NumberStyles.HexNumber)));
            }

            return null;
        }

        internal static TextElement? FindMatchingCommand(byte b)
        {
            _ = TextCommands.TryGetValue(b, out var ret);
            return ret;
        }

        internal static TextElement? FindMatchingSpecial(byte value)
        {
            _ = SpecialChars.TryGetValue(value, out var ret);
            return ret;
        }

        // TODO: Modify this routine to take the dictionary as argument and return the value rather than the position.
        public static int FindDictionaryEntry(byte value)
        {
            if (value is < DictionaryBase or 0xFF)
            {
                return -1;
            }

            return value - DictionaryBase;
        }

        public static byte FindMatchingCharacter(char value)
        {
            foreach (KeyValuePair<byte, char> pair in CharEncoder)
            {
                if (pair.Value == value)
                {
                    return pair.Key;
                }
            }

            return 0xFF;
        }

        public bool SelectMessageID(int id)
        {
            if (id < textListbox.Items.Count)
            {
                textListbox.SelectedIndex = id;
                return true;
            }

            return false;
        }

        public void ReadAllTextDataFromROM()
        {
            int messageID = 0;
            byte value;
            int pos = Constants.text_data;
            var tempBytesRaw = new List<byte>();
            var tempBytesParsed = new List<byte>();

            var currentMessageRaw = new StringBuilder();
            var currentMessageParsed = new StringBuilder();
            TextElement? textElement;

            while (true)
            {
                value = ROM.DATA[pos++];

                if (value == MessageTerminator)
                {
                    var message = new MessageData(
                        messageID++,
                        pos,
                        currentMessageRaw.ToString(),
                        tempBytesRaw.ToArray(),
                        currentMessageParsed.ToString(),
                        tempBytesParsed.ToArray());

                    AllMessages.Add(message);

                    tempBytesRaw.Clear();
                    tempBytesParsed.Clear();
                    currentMessageRaw.Clear();
                    currentMessageParsed.Clear();

                    continue;
                }
                else if (value == 0xFF)
                {
                    break;
                }

                tempBytesRaw.Add(value);

                // Check for command.
                textElement = FindMatchingCommand(value);

                if (textElement != null)
                {
                    tempBytesParsed.Add(value);
                    if (textElement.HasArgument)
                    {
                        value = ROM.DATA[pos++];
                        tempBytesRaw.Add(value);
                        tempBytesParsed.Add(value);
                    }

                    currentMessageRaw.Append(textElement.GetParameterizedToken(value));
                    currentMessageParsed.Append(textElement.GetParameterizedToken(value));

                    if (textElement.Token == BankSwapToken)
                    {
                        pos = Constants.text_data2;
                    }

                    continue;
                }

                // Check for special characters.
                textElement = FindMatchingSpecial(value);

                if (textElement != null)
                {
                    currentMessageRaw.Append(textElement.GetParameterizedToken());
                    currentMessageParsed.Append(textElement.GetParameterizedToken());
                    tempBytesParsed.Add(value);
                    continue;
                }

                // Check for dictionary.
                int dictionary = FindDictionaryEntry(value);

                if (dictionary >= 0)
                {
                    currentMessageRaw.Append($"[{DictionaryToken}:{dictionary:X2}]");

                    int address = Utils.Get24LocalFromPC(Constants.pointers_dictionaries + (dictionary * 2));
                    int addressEnd = Utils.Get24LocalFromPC(Constants.pointers_dictionaries + ((dictionary + 1) * 2));

                    for (int i = address; i < addressEnd; i++)
                    {
                        tempBytesParsed.Add(ROM.DATA[i]);
                        currentMessageParsed.Append(ParseTextDataByte(ROM.DATA[i]));
                    }

                    continue;
                }

                // Everything else.
                if (CharEncoder.TryGetValue(value, out char value2))
                {
                    currentMessageRaw.Append(value2);
                    currentMessageParsed.Append(value2);
                    tempBytesParsed.Add(value);
                }
            }

            //00074703
        }

        // TODO this needs to handle pointers being the same and considering that a stopping point probably
        public static void BuildDictionaryEntriesFromROM()
        {
            for (int i = 0; i < NumberOfDictionaryEntries; i++)
            {
                var bytes = new List<byte>();
                var stringBuilder = new StringBuilder();

                int address = Utils.SnesToPc(0x0E0000 +
                    (ROM.DATA[Constants.pointers_dictionaries + (i * 2) + 1] << 8) +
                    ROM.DATA[Constants.pointers_dictionaries + (i * 2)]);

                int tempAddress = Utils.SnesToPc(0x0E0000 +
                    (ROM.DATA[Constants.pointers_dictionaries + ((i + 1) * 2) + 1] << 8) +
                    ROM.DATA[Constants.pointers_dictionaries + ((i + 1) * 2)]);

                while (address < tempAddress)
                {
                    byte byteDictionary = ROM.DATA[address++];
                    bytes.Add(byteDictionary);
                    stringBuilder.Append(ParseTextDataByte(byteDictionary));
                }

                WordDictionary.Add(new DictionaryEntry((byte) i, stringBuilder.ToString()));
            }

            WordDictionary.Sort(DictionaryEntry.CompareDescending);
        }

        public static byte[] ParseMessageToData(string str)
        {
            var bytes = new List<byte>(0x8000);

            string tempString = str;

            int pos = 0;

            while (pos < tempString.Length)
            {
                // Get next text fragment.
                if (tempString[pos] == '[')
                {
                    int next = tempString.IndexOf(']', pos);
                    if (next == -1)
                    {
                        break;
                    }

                    var parsedElement = FindMatchingElement(tempString.Substring(pos, next - pos + 1));
                    if (parsedElement == null)
                    {
                        break; // TODO: handle badness.
                    }
                    else if (parsedElement.ElementType == DictionaryElement)
                    {
                        bytes.Add(parsedElement.Value);
                    }
                    else
                    {
                        bytes.Add(parsedElement.ElementType.ID);

                        if (parsedElement.ElementType.HasArgument)
                        {
                            bytes.Add(parsedElement.Value);
                        }
                    }

                    pos = next + 1;
                    continue;
                }
                else
                {
                    byte bb = FindMatchingCharacter(tempString[pos++]);

                    if (bb != 0xFF)
                    {
                        // TODO: handle badness.
                        bytes.Add(bb);
                    }
                }
            }

            return [.. bytes];
        }

        public static string ParseTextDataByte(byte value)
        {
            if (CharEncoder.TryGetValue(value, out char value2))
            {
                return value2.ToString();
            }

            // Check for command.
            var textElement = FindMatchingCommand(value);

            if (textElement != null)
            {
                return textElement.GenericToken;
            }

            // Check for special characters.
            textElement = FindMatchingSpecial(value);

            if (textElement != null)
            {
                return textElement.GenericToken;
            }

            // Check for dictionary.
            int dictionary = FindDictionaryEntry(value);

            if (dictionary >= 0)
            {
                return $"[{DictionaryToken}:{dictionary:X2}";
            }

            return string.Empty;
        }

        public void InitializeOnOpen()
        {
            panel1.Enabled = true;
            for (int i = 0; i < NumberOfCharacters; i++)
            {
                widthArray[i] = ROM.DATA[Constants.characters_width + i];
            }

            GFX.fontgfxBitmap = new Bitmap(128, 128, 64, PixelFormat.Format4bppIndexed, GFX.fontgfx16Ptr);
            GFX.currentfontgfx16Bitmap = new Bitmap(172, 4096, 172, PixelFormat.Format8bppIndexed, GFX.currentfontgfx16Ptr);

            var previewColors = new Color[]
            {
                Color.DimGray,
                Color.DarkBlue,
                Color.White,
                Color.DarkOrange,
            };

            ColorPalette palette = GFX.fontgfxBitmap.Palette;
            for (int i = 0; i < previewColors.Length; i++)
            {
                palette.Entries[i] = previewColors[i];
            }

            GFX.fontgfxBitmap.Palette = palette;

            BuildDictionaryEntriesFromROM();
            ReadAllTextDataFromROM();

            DisplayedMessages.AddRange(AllMessages);


            textListbox.BeginUpdate();
            textListbox.DataSource = DisplayedMessages;
            textListbox.EndUpdate();

            textListbox.DisplayMember = "Text";

            pictureBox2.Refresh();

            SelectedTileID.Text = $"{selectedTile:X2}";
            SelectedTileASCII.Text = ParseTextDataByte((byte) selectedTile);

            GFX.CreateFontGfxData(ROM.DATA);
        }

        private void TextListbox_MeasureItem(object? sender, MeasureItemEventArgs e)
        {
            e.ItemHeight = DisplayedMessages[e.Index].Height;
        }

        public static string AddNewLinesToCommands(string str)
        {
            return LineCommandRegex().Replace(str, "\r\n$0");
        }

        private static readonly SolidBrush bg1 = new SolidBrush(Color.FromArgb(255, 240, 240, 255));
        private static readonly SolidBrush bg2 = new SolidBrush(Color.FromArgb(255, 212, 212, 255));
        private static readonly Font boldFont = new Font("Microsoft Sans Serif", 8, FontStyle.Bold);
       
        private void TextListbox_DrawItem(object? sender, DrawItemEventArgs e)
        {
            // TODO POST MIGRATION - span
            string? s = textListbox.Items[e.Index].ToString();
            string? id = s?.Substring(0, 3);
            string? msg = s?.Substring(6);
            s = LineCommandRegex().Replace(msg, "\r\n");
            if (textListbox.SelectedIndex != e.Index)
            {

                if ((e.Index & 0x01) == 0x01)
                {
                    //e.DrawBackground();
                    e.Graphics.FillRectangle(bg1, e.Bounds);
                }
                else
                {
                    //e.DrawBackground();
                    e.Graphics.FillRectangle(bg2, e.Bounds);
                }
            }
            else
            {
                e.DrawBackground();
            }

            e.Graphics.DrawString(id, boldFont, new SolidBrush(e.ForeColor), new RectangleF(e.Bounds.X, e.Bounds.Y, e.Bounds.Width, e.Bounds.Height));
            e.Graphics.DrawString(s, e.Font, new SolidBrush(e.ForeColor), new RectangleF(e.Bounds.X + 32, e.Bounds.Y, e.Bounds.Width, e.Bounds.Height));

            e.Graphics.DrawString(Constants.textsLocations[e.Index], boldFont, new SolidBrush(Color.DarkRed), new RectangleF(e.Bounds.X + 240, e.Bounds.Y, e.Bounds.Width, e.Bounds.Height));

        }

        private void TextListbox_SelectedIndexChanged(object? sender, EventArgs e)
        {
            if (textListbox.SelectedIndex == -1)
            {
                /*
                CurrentMessage = null;
                */

                return;
            }

            /*
            MessageData msg = listOfTexts[(int) (textListbox.Items[textListbox.SelectedIndex] as ListViewItem).Tag];
            */

            CurrentMessage = textListbox.Items[textListbox.SelectedIndex] as MessageData;

            /*
            Console.WriteLine(savedTexts[textListbox.SelectedIndex]);
            for (int i = 0; i < savedBytes[textListbox.SelectedIndex].Length; i++)
            {
                Console.Write(savedBytes[textListbox.SelectedIndex][i].ToString("X2") + " ");
            }

            Console.WriteLine();
            */

            // TODO: Need to adjust this because it keeps moving where the cursor is.
            textBox1.Text = AddNewLinesToCommands(CurrentMessage.ContentsParsed);

            DrawMessagePreview();

            pictureBox1.Refresh();
        }

        public void DrawStringToPreview(string str)
        {
            foreach (char c in str)
            {
                DrawCharacterToPreview(c);
            }
        }

        public void DrawCharacterToPreview(char c)
        {
            DrawCharacterToPreview(FindMatchingCharacter(c));
        }

        public void DrawCharacterToPreview(params byte[] text)
        {
            foreach (byte value in text)
            {
                if (skipNext)
                {
                    skipNext = false;
                    continue;
                }

                if (value < NumberOfCharacters)
                {
                    int srcy = value >> 4;
                    int srcx = value & 0xF;

                    if (textPos >= 170)
                    {
                        textPos = 0;
                        textLine++;
                    }

                    DrawTileToPreview(textPos, textLine * 16, srcx, srcy, 0, 1, 2);
                    textPos += widthArray[value];
                }
                else if (value == 0x73) // scroll text
                {
                    textPos = 0;
                    textLine += 1;
                }
                else if (value == 0x74) // line 1
                {
                    textPos = 0;
                    textLine = 0;
                }
                else if (value == 0x75) // line 2
                {
                    textPos = 0;
                    textLine = 1;
                }
                else if (value == 0x76) // line 3
                {
                    textPos = 0;
                    textLine = 2;
                }
                // command with parameters
                else if (value is 0x6B or 0x6D or 0x6E or 0x77 or 0x78 or 0x79 or 0x7A)
                {
                    skipNext = true;

                    continue;
                }
                else if (value == 0x6C) // BCD numbers
                {
                    DrawCharacterToPreview('0'); // draw a big character since this command draws characters
                    skipNext = true;

                    continue;
                }
                else if (value == 0x6A) // player name
                {
                    // Includes parentheses to be longer, since player names can be up to 6 characters.
                    DrawStringToPreview("(NAME)");
                }
                else if (value is >= DictionaryBase and < (DictionaryBase + NumberOfDictionaryEntries))
                {
                    var dictionaryEntry = WordDictionary.FirstOrDefault(dictionary => dictionary.RealID == value);
                    if (dictionaryEntry != null)
                    {
                        DrawCharacterToPreview(dictionaryEntry.Data);
                    }
                }
            }
        }

        public unsafe void DrawMessagePreview() // From Parsing.
        {
            textLine = 0;
            // TODO try Span<byte> ?
            byte* ptr = (byte*) GFX.currentfontgfx16Ptr.ToPointer();

            for (int i = 0; i < (172 * 4096); i++)
            {
                ptr[i] = 0;
            }

            textPos = 0;
            DrawCharacterToPreview(CurrentMessage.Data);

            shownLines = 0;
        }

        public unsafe void DrawTileToPreview(int x, int y, int srcx, int srcy, int pal, int sizex = 1, int sizey = 1)
        {
            var allTileData = (byte*) GFX.fontgfx16Ptr.ToPointer();

            byte* pointer = (byte*) GFX.currentfontgfx16Ptr.ToPointer();

            int drawid = srcx + (srcy * 32);
            for (int yl = 0; yl < sizey * 8; yl++)
            {
                for (int xl = 0; xl < 4; xl++)
                {
                    int mx = xl;
                    int my = yl;

                    // Formula information to get tile index position in the array.
                    // ((ID / nbrofXtiles) * (imgwidth/2) + (ID - ((ID/16)*16) ))
                    int tx = ((drawid / 16) * 512) + ((drawid & 0xF) << 2);
                    byte pixel = allTileData[tx + (yl * 64) + xl];

                    // nx,ny = object position, xx,yy = tile position, xl,yl = pixel position
                    int index = x + (y * 172) + (mx * 2) + (my * 172);
                    if ((pixel & 0x0F) != 0)
                    {
                        pointer[index + 1] = (byte) ((pixel & 0x0F) + (0 * 4));
                    }

                    if (((pixel >> 4) & 0x0F) != 0)
                    {
                        pointer[index + 0] = (byte) (((pixel >> 4) & 0x0F) + (0 * 4));
                    }
                }
            }
        }

        private void SearchTextbox_TextChanged(object? sender, EventArgs e)
        {
            DisplayedMessages.Clear();
            string searchText = searchTextbox.Text.ToLower();

            // TODO use Where
            foreach (MessageData messageData in AllMessages)
            {
                if (messageData.ContentsParsed.ToLower().Contains(searchText))
                {
                    DisplayedMessages.Add(messageData);
                }
            }

            textListbox.BeginUpdate();
            textListbox.DataSource = null;
            textListbox.DataSource = DisplayedMessages;
            textListbox.EndUpdate();
        }

        private void PictureBox2_Paint(object? sender, PaintEventArgs e)
        {
            e.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
            e.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
            e.Graphics.DrawImage(GFX.fontgfxBitmap, Constants.Rect_0_0_256_256);

            if (fontGridBox.Checked)
            {
                for (int i = 0; i < 16; i++)
                {
                    e.Graphics.DrawLine(GridHilite, 16 * i, 0, 16 * i, 128 * 4);
                }

                for (int j = 0; j < 16; j++)
                {
                    e.Graphics.DrawLine(GridHilite, 0, 32 * j, 64 * 4, 32 * j);
                }
            }

            int srcY = selectedTile / 16;
            int srcX = selectedTile - (srcY * 16);
            e.Graphics.DrawRectangle(CharHilite, new Rectangle(srcX * 16, srcY * 32, 16, 32));
        }

        private void PictureBox3_Paint(object? sender, PaintEventArgs e)
        {
            e.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
            e.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
            e.Graphics.DrawImage(
                GFX.fontgfxBitmap,
                Constants.Rect_0_0_64_128,
                new Rectangle((selectedTile - (selectedTile & 0xF0)) * 8, selectedTile & 0xF0, 8, 16),
                GraphicsUnit.Pixel);

            if (fontGridBox.Checked)
            {
                for (int i = 0; i < 8; i++)
                {
                    e.Graphics.DrawLine(GridHilite, 8 * i, 0, 8 * i, 128);
                }

                for (int j = 0; j < 16; j++)
                {
                    e.Graphics.DrawLine(GridHilite, 0, 8 * j, 64, 8 * j);
                }
            }
        }

        private void PictureBox1_Paint(object? sender, PaintEventArgs e)
        {
            e.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
            ColorPalette colorPallete = GFX.currentfontgfx16Bitmap.Palette;

            for (int i = 0; i < 4; i++)
            {
                if (i == 0)
                {
                    colorPallete.Entries[i] = Color.Transparent;
                }
                else
                {
                    colorPallete.Entries[i] = GFX.roomBg1Bitmap.Palette.Entries[(defaultColor * 4) + i];
                }
            }

            GFX.currentfontgfx16Bitmap.Palette = colorPallete;

            e.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor;

            e.Graphics.DrawImage(
                GFX.currentfontgfx16Bitmap,
                new Rectangle(0, 0, 340, pictureBox2.Height),
                new Rectangle(0, shownLines * 16, 170, pictureBox2.Height / 2),
                GraphicsUnit.Pixel);

            e.Graphics.FillRectangle(
                Constants.HalfRed,
                new Rectangle(344 - 8, 0, 4, pictureBox2.Height));
        }

        private void Button2_Click(object? sender, EventArgs e)
        {
            using var saveFileDialog = new SaveFileDialog();
            if (saveFileDialog.ShowDialog() == DialogResult.OK)
            {
                using var fs = new FileStream(saveFileDialog.FileName, FileMode.OpenOrCreate, FileAccess.Write);
                fs.Write(ROM.DATA.AsSpan(Constants.gfx_font, 0x1000));
                fs.Write(widthArray, 0, NumberOfCharacters);
            }
        }

        private void Button3_Click(object? sender, EventArgs e)
        {
            using var openFileDialog = new OpenFileDialog();
            if (openFileDialog.ShowDialog() == DialogResult.OK)
            {
                byte[] data = new byte[0x1000 + NumberOfCharacters];

                // TODO read directly into ROM instead of using data[]
                using (var fileStream = new FileStream(openFileDialog.FileName, FileMode.Open, FileAccess.Read))
                {
                    fileStream.Read(data, 0, 0x1000 + NumberOfCharacters);
                    fileStream.Close();
                }

                // TODO use Write(addr, byte[])
                for (int i = 0; i < 0x1000; i++)
                {
                    /*
                    ROM.DATA[Constants.gfx_font + i] = data[i];
                    */

                    ROM.Write(Constants.gfx_font + i, data[i], WriteType.FontData);
                }

                for (int i = 0; i < NumberOfCharacters; i++)
                {
                    /*
                    ROM.DATA[Constants.characters_width + i] = data[i + 0x1000];
                    */

                    ROM.Write(Constants.characters_width + i, data[i + 0x1000], WriteType.FontData);
                }

                GFX.CreateFontGfxData(ROM.DATA);
                pictureBox2.Refresh();
            }
        }

        public bool Save()
        {
            byte[] backup = (byte[]) ROM.DATA.Clone();

            // TODO use Write(addr, byte[])
            for (int i = 0; i < NumberOfCharacters; i++)
            {
                /*
                ROM.DATA[Constants.characters_width + i] = widthArray[i];
                */

                ROM.Write(Constants.characters_width + i, widthArray[i], WriteType.FontData);
            }

            int pos = Constants.text_data;
            bool inSecondBank = false;

            foreach (MessageData message in AllMessages)
            {
                foreach (byte value in message.Data)
                {
                    ROM.Write(pos, value, true, "Text data");

                    // TODO: 0x80 somehow means the end of the first block. Need to ask Zarby for clarification as to why this is the case.
                    // Check for the end of the first block.
                    if (value == 0x80)
                    {
                        // Make sure we didn't go over the space available in the first block. 0x7FFF available.
                        if (!inSecondBank & pos > Constants.text_data_end)
                        {
                            CryAboutTooMuchText(pos, true);
                            ROM.DATA = (byte[]) backup.Clone();
                            return true;
                        }

                        // Switch to the second block.
                        pos = Constants.text_data2 - 1;
                        inSecondBank = true;
                    }

                    pos++;
                }

                ROM.Write(pos++, MessageTerminator, true, "Terminator text");
            }

            // Verify that we didn't go over the space available for the second block. 0x14BF available.
            if (inSecondBank & pos > Constants.text_data2_end)
            {
                CryAboutTooMuchText(pos, false);
                ROM.DATA = (byte[]) backup.Clone();
                return true;
            }

            ROM.Write(pos, 0xFF, true, "End of text");

            // TODO test
            /*
                        // Save dictionary data

                        var dictSave = AllDictionaries.ToList(); // get a copy that we can sort
                        dictSave.Sort((a, b) => a.ID.CompareTo(b.ID)); // so that the original stays sorted by length

                        int dictPtr = Constants.pointers_dictionaries;
                        int dictAddr = dictPtr + 2 * NumberOfDictionaryEntries;
                        int dictCount = 0;
                        int dictSize = 0;

                        foreach (var d in AllDictionaries)
                        {
                            ROM.WriteShort(dictPtr, dictAddr.PcToSnes());
                            ROM.Write(dictAddr, d.Data);
                            dictPtr += 2;
                            dictAddr += d.Data.Length;

                            dictCount++;
                            dictSize += d.Data.Length;
                        }

                        if (dictCount > NumberOfDictionaryEntries || dictSize > Dictionarysize)
                        {
                            ROM.DATA = (byte[]) backup.Clone();
                            UIText.CryAboutSaving("The dictionary is too big.");
                            return true;
                        }

                        for (; dictCount <= NumberOfDictionaryEntries + 1; dictCount++) // add remaining end pointers
                        {
                            ROM.WriteShort(dictPtr, dictAddr.PcToSnes()); // add end pointer
                            dictPtr += 2;
                        }

                        // TODO breakpoint with this to make sure everything is good
                        var gggg = ROM.DATA[Constants.pointers_dictionaries + 2 * NumberOfDictionaryEntries];

            */
            return false;
        }

        /// <summary>
        ///		The error text box that shows when you have too much text.
        /// </summary>
        /// <param name="pos"> The last position written to. </param>
        /// <param name="bank"> True = first bank of text, False = second bank of text. </param>
        private static void CryAboutTooMuchText(int pos, bool bank)
        {
            int space = bank ? Constants.text_data_end - Constants.text_data : Constants.text_data2_end - Constants.text_data2;
            string bankSTR = bank ? "1st" : "2nd";
            int posOut = (bank ? pos : pos - Constants.text_data2) & 0xFFFF;

            // TODO UIText.CryAboutSaving
            MessageBox.Show($"There is too much text data in the {bankSTR} block to save.\r\nAvailable: {space:X4} | Used: {posOut:X4}");
        }

        private void NumericUpDown1_ValueChanged(object? sender, EventArgs e)
        {
            if (!fromForm)
            {
                widthArray[selectedTile] = (byte) numericUpDown1.Value;
            }
        }

        private void PictureBox2_MouseDown(object? sender, MouseEventArgs e)
        {
            selectedTile = (e.X / 16) + ((e.Y / 32) * 16);

            if (selectedTile > 98)
            {
                selectedTile = 98;
            }

            fromForm = true;
            numericUpDown1.Value = widthArray[selectedTile];
            fromForm = false;
            SelectedTileID.Text = $"{selectedTile:X2}";
            SelectedTileASCII.Text = ParseTextDataByte((byte) selectedTile);
            pictureBox2.Refresh();
            pictureBox3.Refresh();
        }

        private void TextBox1_TextChanged(object? sender, EventArgs e)
        {
            // TODO is fromForm necessary?
            //if (!fromForm) 
            //{
            UpdateTextBox();
            NeedRefresh = true;
            //}
        }

        /// <summary>
        /// Adds a command to the text field when the Add command button is pressed or the command is double clicked in the list.
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void InsertCommandButton_Click_1(object? sender, EventArgs e)
        {
            if (TextCommandList.SelectedItem is TextElement de)
            {
                InsertSelectedText(de.GetParameterizedToken((byte) ParamsBox.HexValue));
            }
        }

        /// <summary>
        /// Adds a special character to the text field when the Add command button is pressed or the character is double clicked in the list.
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void InsertSpecialButton_Click(object? sender, EventArgs e)
        {
            if (SpecialsList.SelectedItem is TextElement de)
            {
                InsertSelectedText(de.GetParameterizedToken());
            }
        }

        private void InsertSelectedText(string str)
        {
            int textboxPos = textBox1.SelectionStart;
            fromForm = true;
            textBox1.Text = textBox1.Text.Insert(textboxPos, str);
            fromForm = false;
            textBox1.SelectionStart = textboxPos + str.Length;
            textBox1.Focus();
        }

        /// <summary>
        ///		This is called when the text box is updated, updates the preview and writes the char byts to an array.
        /// </summary>
        private void UpdateTextBox()
        {
            if (textListbox.SelectedItem != null)
            {
                CurrentMessage.SetMessage(NewLineRegex().Replace(textBox1.Text, string.Empty));
                DrawMessagePreview();
                pictureBox1.Refresh();
            }
        }

        private void Button4_Click(object? sender, EventArgs e)
        {
            var dictionariesForm = new DictionariesForm();
            dictionariesForm.DictionaryTable.Items.Clear();

            foreach (var dictEnt in WordDictionary)
            {
                dictionariesForm.DictionaryTable.Items.Insert(dictEnt.ID, dictEnt.ToPrettyString());
            }

            dictionariesForm.ShowDialog();
        }

        private void DumpTextsToolStripMenuItem_Click(object? sender, EventArgs e)
        {
            File.WriteAllLines("dump.txt", AllMessages.Select(msg => msg.GetDumpedContents()));
        }

        private void Button5_Click(object? sender, EventArgs e)
        {
            // TODO use Write(addr, byte[])
            for (int i = 0; i < NumberOfCharacters; i++)
            {
                //ROM.DATA[Constants.characters_width + i] = widthArray[i];
                ROM.Write(Constants.characters_width + i, widthArray[i], true, "Font widths");
            }

            // TODO isn't this wrong...?
            using var fileStream = new FileStream(romname, FileMode.OpenOrCreate, FileAccess.Write);
            fileStream.Write(ROM.DATA, 0, ROM.DATA.Length);
            fileStream.Close();
        }

        // TODO: needs a rewrite.
        private void ToolStripButton2_Click(object? sender, EventArgs e)
        {
            /*
			using (OpenFileDialog of = new OpenFileDialog())
			{
				of.DefaultExt = ".txt";
				if (of.ShowDialog() == DialogResult.OK)
				{
					string[] alltexts = File.ReadAllLines(of.FileName);
					for (int i = 0; i < alltexts.Length; i++)
					{
						if (alltexts[i].Length > 3)
						{
							int id = int.Parse(alltexts[i].Substring(0, 3));
							listOfTexts[id] = new StringKey(alltexts[i].Substring(5, alltexts[i].Length - 5), new byte[] { });
						}
					}

					sortText();
				}
			}
			*/
        }

        private void ToolStripButton1_Click(object? sender, EventArgs e)
        {
            using var saveFileDialog = new SaveFileDialog();
            saveFileDialog.DefaultExt = ".txt";
            if (saveFileDialog.ShowDialog() == DialogResult.OK)
            {
                File.WriteAllLines(saveFileDialog.FileName,
                    AllMessages.Select(msg =>
                    $"{msg.ID:x3} : {msg.ContentsParsed}\r\n\r\n"));
            }
        }

        private void ToolStrip1_ItemClicked(object? sender, ToolStripItemClickedEventArgs e)
        {
            // TODO: Add something here?
        }

        public void Delete()
        {
            /*
			// Determine if any text is selected in the TextBox control.
			if (textBox1.SelectionLength == 0)
			{
				// Clear all of the text in the textbox.
				textBox1.Clear();
			}*/
        }

        public void SelectAll()
        {
            // Determine if any text is selected in the TextBox control.
            if (textBox1.SelectionLength == 0)
            {
                // Select all text in the text box.
                textBox1.SelectAll();

                // Move the cursor to the text box.
                textBox1.Focus();
            }
        }

        public void Cut()
        {
            // Ensure that text is currently selected in the text box.
            if (textBox1.SelectedText != string.Empty)
            {
                // Cut the selected text in the control and paste it into the Clipboard.
                textBox1.Cut();
            }
        }

        public void Paste()
        {
            // Determine if there is any text in the Clipboard to paste into the textbox.
            if (Clipboard.GetDataObject().GetDataPresent(DataFormats.Text))
            {
                textBox1.Paste();
            }
        }

        public void Copy()
        {
            // Ensure that text is selected in the text box.
            if (textBox1.SelectionLength > 0)
            {
                // Copy the selected text to the Clipboard.
                textBox1.Copy();

            }
        }

        public void Undo()
        {
            // Determine if last operation can be undone in text box.
            if (textBox1.CanUndo)
            {
                // Undo the last operation.
                textBox1.Undo();

                // Clear the undo buffer to prevent last action from being redone.
                textBox1.ClearUndo();
            }
        }

        private void ListBox1_SelectedIndexChanged(object? sender, EventArgs e)
        {
            ParamsBox.Enabled =
                (TextCommandList.SelectedItem as TextElement)?.HasArgument ?? false;
        }

        private void BytesDDD_Click(object? sender, EventArgs e)
        {
            if (textListbox.SelectedIndex < 0)
            {
                return;
            }

            using var byter = new MessageAsBytes();
            byter.ShowBytes(CurrentMessage);
        }

        private void FontGridBox_CheckedChanged(object? sender, EventArgs e)
        {
            pictureBox2.Refresh();
            pictureBox3.Refresh();
        }

        private void PictureBox1_MouseWheel(object? sender, MouseEventArgs e)
        {
            if (e.Delta > 1)
            {
                ScrollTextPreviewUp();
            }
            else if (e.Delta < 1)
            {
                ScrollTextPreviewDown();
            }
        }

        private void DownButton_Click(object? sender, EventArgs e)
        {
            ScrollTextPreviewDown();
        }

        private void ScrollTextPreviewDown()
        {
            if (shownLines < textLine - 2)
            {
                shownLines++;
            }

            pictureBox1.Refresh();
        }

        private void UpButton_Click(object? sender, EventArgs e)
        {
            ScrollTextPreviewUp();
        }

        private void ScrollTextPreviewUp()
        {
            if (shownLines > 0)
            {
                shownLines--;
            }

            pictureBox1.Refresh();
        }

        private void TextBox1_Leave(object? sender, EventArgs e)
        {
            if (!NeedRefresh)
            {
                return;
            }
            textListbox.BeginUpdate();
            textListbox.DataSource = null;
            textListbox.DataSource = DisplayedMessages;
            textListbox.EndUpdate();
            NeedRefresh = false;
        }

        private void textwrapButton_CheckStateChanged(object? sender, EventArgs e)
        {
            if (textwrapButton.Checked)
            {
                textListbox.DrawMode = DrawMode.OwnerDrawVariable;
            }
            else
            {
                textListbox.DrawMode = DrawMode.Normal;
            }

        }

        [GeneratedRegex(@"\[[123V]\]")]
        private static partial Regex LineCommandRegex();
        [GeneratedRegex(@"[\r\n]")]
        private static partial Regex NewLineRegex();
    }
}