using System.Text.RegularExpressions;

namespace ZeldaFullEditor
{
    public partial class TextEditor
    {

        private static readonly TextElement DictionaryElement = new TextElement(0x80, DictionaryToken, true, "Dictionary");

        private static readonly Dictionary<int, TextElement> TextCommands = new () {
            [0x6B] = new TextElement(0x6B, "W", true, "Window border"),
            [0x6D] = new TextElement(0x6D, "P", true, "Window position"),
            [0x6E] = new TextElement(0x6E, "SPD", true, "Scroll speed"),
            [0x7A] = new TextElement(0x7A, "S", true, "Text draw speed"),
            [0x77] = new TextElement(0x77, "C", true, "Text color"),
            [0x6A] = new TextElement(0x6A, "L", false, "Player name"),
            [0x74] = new TextElement(0x74, "1", false, "Line 1"),
            [0x75] = new TextElement(0x75, "2", false, "Line 2"),
            [0x76] = new TextElement(0x76, "3", false, "Line 3"),
            [0x7B] = new TextElement(0x7B, "K", false, "Wait for key"),
            [0x73] = new TextElement(0x73, "V", false, "Scroll text"),
            [0x78] = new TextElement(0x78, "WT", true, "Delay X"),
            [0x6C] = new TextElement(0x6C, "N", true, "BCD number"),
            [0x79] = new TextElement(0x79, "SFX", true, "Sound effect"),
            [0x71] = new TextElement(0x71, "CH3", false, "Choose 3"),
            [0x72] = new TextElement(0x72, "CH2", false, "Choose 2 high"),
            [0x6F] = new TextElement(0x6F, "CH2L", false, "Choose 2 low"),
            [0x68] = new TextElement(0x68, "CH2I", false, "Choose 2 indented"),
            [0x69] = new TextElement(0x69, "CHI", false, "Choose item"),
            [0x67] = new TextElement(0x67, "IMG", false, "Next attract image"),
            [BankingId] = new TextElement(BankingId, BankSwapToken, false, "Bank marker (automatic)"),
            [0x70] = new TextElement(0x70, "NONO", false, "Crash"),
        };

        private static readonly Dictionary<int, TextElement> SpecialChars = new () {
            [0x43] = new TextElement(0x43, "...", false, "Ellipsis …"),
            [0x4D] = new TextElement(0x4D, "UP", false, "Arrow ↑"),
            [0x4E] = new TextElement(0x4E, "DOWN", false, "Arrow ↓"),
            [0x4F] = new TextElement(0x4F, "LEFT", false, "Arrow ←"),
            [0x50] = new TextElement(0x50, "RIGHT", false, "Arrow →"),
            [0x5B] = new TextElement(0x5B, "A", false, "Button Ⓐ"),
            [0x5C] = new TextElement(0x5C, "B", false, "Button Ⓑ"),
            [0x5D] = new TextElement(0x5D, "X", false, "Button ⓧ"),
            [0x5E] = new TextElement(0x5E, "Y", false, "Button ⓨ"),
            [0x52] = new TextElement(0x52, "HP1L", false, "1 HP left" ),
            [0x53] = new TextElement(0x53, "HP1R", false, "1 HP right" ),
            [0x54] = new TextElement(0x54, "HP2L", false, "2 HP left" ),
            [0x55] = new TextElement(0x55, "HP3L", false, "3 HP left" ),
            [0x56] = new TextElement(0x56, "HP3R", false, "3 HP right" ),
            [0x57] = new TextElement(0x57, "HP4L", false, "4 HP left" ),
            [0x58] = new TextElement(0x58, "HP4R", false, "4 HP right" ),
            [0x47] = new TextElement(0x47, "HY0", false, "Hieroglyph ☥"),
            [0x48] = new TextElement(0x48, "HY1", false, "Hieroglyph 𓈗"),
            [0x49] = new TextElement(0x49, "HY2", false, "Hieroglyph Ƨ"),
            [0x4A] = new TextElement(0x4A, "LFL", false, "Link face left"),
            [0x4B] = new TextElement(0x4B, "LFR", false, "Link face right"),
        };

        private static readonly Dictionary<byte, char> CharEncoder = new Dictionary<byte, char> {
                { 0x00, 'A' },
                { 0x01, 'B' },
                { 0x02, 'C' },
                { 0x03, 'D' },
                { 0x04, 'E' },
                { 0x05, 'F' },
                { 0x06, 'G' },
                { 0x07, 'H' },
                { 0x08, 'I' },
                { 0x09, 'J' },
                { 0x0A, 'K' },
                { 0x0B, 'L' },
                { 0x0C, 'M' },
                { 0x0D, 'N' },
                { 0x0E, 'O' },
                { 0x0F, 'P' },
                { 0x10, 'Q' },
                { 0x11, 'R' },
                { 0x12, 'S' },
                { 0x13, 'T' },
                { 0x14, 'U' },
                { 0x15, 'V' },
                { 0x16, 'W' },
                { 0x17, 'X' },
                { 0x18, 'Y' },
                { 0x19, 'Z' },
                { 0x1A, 'a' },
                { 0x1B, 'b' },
                { 0x1C, 'c' },
                { 0x1D, 'd' },
                { 0x1E, 'e' },
                { 0x1F, 'f' },
                { 0x20, 'g' },
                { 0x21, 'h' },
                { 0x22, 'i' },
                { 0x23, 'j' },
                { 0x24, 'k' },
                { 0x25, 'l' },
                { 0x26, 'm' },
                { 0x27, 'n' },
                { 0x28, 'o' },
                { 0x29, 'p' },
                { 0x2A, 'q' },
                { 0x2B, 'r' },
                { 0x2C, 's' },
                { 0x2D, 't' },
                { 0x2E, 'u' },
                { 0x2F, 'v' },
                { 0x30, 'w' },
                { 0x31, 'x' },
                { 0x32, 'y' },
                { 0x33, 'z' },
                { 0x34, '0' },
                { 0x35, '1' },
                { 0x36, '2' },
                { 0x37, '3' },
                { 0x38, '4' },
                { 0x39, '5' },
                { 0x3A, '6' },
                { 0x3B, '7' },
                { 0x3C, '8' },
                { 0x3D, '9' },
                { 0x3E, '!' },
                { 0x3F, '?' },
                { 0x40, '-' },
                { 0x41, '.' },
                { 0x42, ',' },
                { 0x44, '>' },
                { 0x45, '(' },
                { 0x46, ')' },
                { 0x4C, '"' },
                { 0x51, '\'' },
                { 0x59, ' ' },
                { 0x5A, '<' },
                { 0x5F, '¡' },
                { 0x60, '¡' },
                { 0x61, '¡' },
                { 0x62, ' ' },
                { 0x63, ' ' },
                { 0x64, ' ' },
                { 0x65, ' ' },
                { 0x66, '_' },
        };

        public class TextElement
        {
            public string Token { get; }
            public string Pattern { get; }
            public string StrictPattern { get; }
            public string Description { get; }
            public bool HasArgument { get; }
            public byte ID { get; }
            public string GenericToken { get; }

            // TODO cache and optimize the regex
            public TextElement(byte a, string t, bool arg, string d)
            {
                Token = t;
                HasArgument = arg;

                Pattern = string.Format(
                    arg ? "\\[{0}:?([0-9A-F]{{1,2}})\\]" : "\\[{0}\\]",
                    Regex.Escape(Token)); // need to escape to prevent bad with [...]

                StrictPattern = string.Format("^{0}$", Pattern);

                GenericToken = string.Format(
                         arg ? "[{0}:##]" : "[{0}]",
                         Token);

                Description = d;
                ID = a;
            }

            private const string TokenWithParam = "[{0}:{1:X2}]";
            private const string TokenWithoutParam = "[{0}]";

            public string GetParameterizedToken(byte b = 0)
            {
                if (HasArgument)
                {
                    return string.Format(TokenWithParam, Token, b);
                }
                else
                {
                    return string.Format(TokenWithoutParam, Token);
                }
            }

            public override string ToString()
            {
                return $"{GenericToken} {Description}";
            }

            public Match MatchMe(string dfrag)
            {
                return Regex.Match(dfrag, StrictPattern);
            }
        }

        public class ParsedElement
        {
            public TextElement ElementType { get; }
            public byte Value { get; }

            public ParsedElement(TextElement t, byte v)
            {
                ElementType = t;
                Value = v;
            }
        }

        public class DictionaryEntry
        {
            public byte ID { get; }
            public int RealID => ID + DictionaryBase;
            public string Contents { get; }
            public byte[] Data { get; }
            public int Length { get; }

            public string Token { get; }

            public DictionaryEntry(byte i, string s)
            {
                Contents = s;
                ID = i;
                Length = s.Length;
                Token = $"[{DictionaryToken}:{ID:X2}]";
                Data = ParseMessageToData(Contents);
            }

            public bool ContainedInString(string s)
            {
                return s.Contains(Contents, StringComparison.CurrentCulture);
            }

            public string ReplaceInstancesOfIn(string s)
            {
                return s.Replace(Contents, Token);
            }
            public string ToPrettyString()
            {
                return $"{ID:X2} [{ID + DictionaryBase:X2}] - {Contents.Replace(" ", "[Space]")}";
            }

            public static int Compare(DictionaryEntry a, DictionaryEntry b)
            {
                int cmp = a.Length.CompareTo(b.Length);

                if (cmp is 0)
                {
                    return a.Contents.CompareTo(b.Contents);
                }

                return cmp;
            }

            public static int CompareDescending(DictionaryEntry a, DictionaryEntry b)
            {
                return Compare(b, a);
            }
        }
    }
}