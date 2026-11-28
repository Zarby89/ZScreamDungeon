using System;
using System.ComponentModel;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace ZeldaFullEditor.Gui.ExtraForms
{
    public class Hexbox : TextBox
    {
        private int hexValue;
        private int minValue;
        private int maxValue;
        private bool _decimal = false;

        private const string Format0 = "X";
        private const string Format1 = "X1";
        private const string Format2 = "X2";
        private const string Format3 = "X3";
        private const string Format4 = "X4";
        private const string Format5 = "X5";
        private const string Format6 = "X6";
        private bool enforcepad = false;

        public bool errorValue = false;

        // Just turn that on when updating the Hexvalue so the textchanged event is not called.
        private bool disableTextChanged = false;

        // value = max possible value with X digits
        public enum HexDigits
        {
            One = 15,
            Two = 255,
            Three = 4095,
            Four = 65535,
            Five = 1048575,
            Six = 16777215,
        };

        public bool Decimal
        {
            get => _decimal;
            set
            {
                _decimal = value;
                UpdateText();
            }
        }

        private HexDigits digits;

        [Description("HexValue"), Category("Data")]
        public int HexValue
        {
            get => hexValue;
            set
            {
                hexValue = value;

                EnforceRange();
                UpdateText();
            }
        }

        [Description("MaxValue"), Category("Data")]
        public int MaxValue
        {
            get => maxValue;
            set
            {
                maxValue = value;

                //this.EnforceRange();
                //this.UpdateText();
            }
        }

        [Description("MinValue"), Category("Data")]
        public int MinValue
        {
            get => minValue;
            set
            {
                minValue = value;

                //this.EnforceRange();
                //this.UpdateText();
            }
        }

        [Description("Digits"), Category("Data")]
        public HexDigits Digits
        {
            get => digits;
            set
            {
                digits = value;

                switch (Digits)
                {
                    case HexDigits.One:
                        MaxLength = 1;
                        break;
                    case HexDigits.Two:
                        MaxLength = 2;
                        break;
                    case HexDigits.Three:
                        MaxLength = 3;
                        break;
                    case HexDigits.Four:
                        MaxLength = 4;
                        break;
                    case HexDigits.Five:
                        MaxLength = 5;
                        break;
                    case HexDigits.Six:
                        MaxLength = 6;
                        break;
                }

                //this.EnforceRange();
                //this.UpdateText();
            }
        }

        

        public Hexbox()
            : base()
        {
            //TODO: move these
            /*this.digits = HexDigits.Two;
            this.maxValue = 0xFF;
            this.minValue = 0x00;
            this.hexValue = 0x00;*/

            // Removed as its not necessary, can be set in the properties tab under text align.
            //this.TextAlign = HorizontalAlignment.Right;
            CharacterCasing = CharacterCasing.Upper;
        }

        protected override void InitLayout()
        {
            EnforceRange();
            UpdateText();

            base.InitLayout();
        }

        private void UpdateText()
        {
            if (!_decimal)
            {
                bool pad = enforcepad | !Focused;
                switch (Digits)
                {
                    case HexDigits.One:
                        Text = hexValue.ToString(pad ? Format1 : Format0);
                        break;
                    case HexDigits.Two:
                        Text = hexValue.ToString(pad ? Format2 : Format0);
                        break;
                    case HexDigits.Three:
                        Text = hexValue.ToString(pad ? Format3 : Format0);
                        break;
                    case HexDigits.Four:
                        Text = hexValue.ToString(pad ? Format4 : Format0);
                        break;
                    case HexDigits.Five:
                        Text = hexValue.ToString(pad ? Format5 : Format0);
                        break;
                    case HexDigits.Six:
                        Text = hexValue.ToString(pad ? Format6 : Format0);
                        break;
                }
            }
            else
            {
                Text = hexValue.ToString();
            }
        }

        private void EnforceRange()
        {
            if (minValue > (int)digits)
            {
                minValue = 0;
            }

            if (maxValue > (int)digits)
            {
                maxValue = (int)digits;
            }

            if (minValue > maxValue)
            {
                int t = minValue;
                minValue = maxValue;
                maxValue = t;
            }

            if (hexValue < minValue)
            {
                hexValue = minValue;
            }
            else if (hexValue > MaxValue)
            {
                hexValue = maxValue;
            }
        }

        private static readonly Regex ReplaceHex = new Regex(@"[^a-fA-F0-9]", RegexOptions.Compiled);
        private static readonly Regex ReplaceDec = new Regex(@"[^0-9]", RegexOptions.Compiled);

        protected override void OnTextChanged(EventArgs e)
        {
            if (!Decimal)
            {
                Text = ReplaceHex.Replace(Text, string.Empty);

                if (int.TryParse(Text, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.CurrentCulture, out int r))
                {
                    hexValue = r;
                }
                else
                {
                    hexValue = minValue;
                }
            }
            else
            {
                Text = ReplaceDec.Replace(Text, string.Empty);

                    hexValue = int.Parse(Text);
            }
            //EnforceRange();
            //UpdateText();

            if (!disableTextChanged)
            {
                base.OnTextChanged(e);
                disableTextChanged = false;
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (e.Delta > 0)
            {
                hexValue++;
            }
            else
            {
                hexValue--;
            }

            EnforceRange();
            enforcepad = true;
            UpdateText();
            enforcepad = false;
            base.OnMouseWheel(e);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            if (!Decimal)
            {
                Text = ReplaceHex.Replace(Text, "0");

                if (int.TryParse(Text, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.CurrentCulture, out int r))
                {
                    hexValue = r;
                }
                else
                {
                    hexValue = minValue;
                }

                EnforceRange();
                enforcepad = true;
                UpdateText();
                enforcepad = false;
            }
            else
            {
                Text = ReplaceDec.Replace(Text, "0");
                hexValue = int.Parse(Text);
                EnforceRange();
                enforcepad = true;
                UpdateText();
                enforcepad = false;
            }

            base.OnLostFocus(e);
        }

        private void InitializeComponent()
        {
            SuspendLayout();

            // Hexbox
            KeyPress += new KeyPressEventHandler(Hexbox_KeyPress);
            KeyUp += new KeyEventHandler(Hexbox_KeyUp);
            Leave += new EventHandler(Hexbox_Leave);
            PreviewKeyDown += new PreviewKeyDownEventHandler(Hexbox_PreviewKeyDown);
            ResumeLayout(false);
        }

        private void Hexbox_KeyUp(object? sender, KeyEventArgs e)
        {
            OnKeyUp(e);
        }

        private void Hexbox_Leave(object? sender, EventArgs e)
        {
            /*
            if (errorValue)
			{
				hexValue = minValue;
			}
            */
            if (!Decimal)
            {
                Text = ReplaceHex.Replace(Text, "0");

                if (int.TryParse(Text, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.CurrentCulture, out int r))
                {
                    hexValue = r;
                }
                else
                {
                    hexValue = minValue;
                }

                EnforceRange();
                enforcepad = true;
                UpdateText();
                enforcepad = false;
            }
            else
            {
                Text = ReplaceDec.Replace(Text, "0");
                hexValue = int.Parse(Text);
                EnforceRange();
                enforcepad = true;
                UpdateText();
                enforcepad = false;
            }
            OnLeave(e);
        }

        private void Hexbox_KeyPress(object? sender, KeyPressEventArgs e)
        {
            if (!Decimal)
            {
                Text = ReplaceHex.Replace(Text, "0");

                if (int.TryParse(Text, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.CurrentCulture, out int r))
                {
                    hexValue = r;
                }
                else
                {
                    hexValue = minValue;
                }

                EnforceRange();
                UpdateText();
            }
            else
            {
                Text = ReplaceDec.Replace(Text, "0");
                hexValue = int.Parse(Text);
                EnforceRange();
                UpdateText();
            }
            OnKeyPress(e);
        }

        private void Hexbox_PreviewKeyDown(object? sender, PreviewKeyDownEventArgs e)
        {

        }
    }
}
