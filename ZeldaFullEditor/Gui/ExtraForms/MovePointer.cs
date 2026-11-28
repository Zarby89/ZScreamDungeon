using System;
using System.Globalization;
using System.Windows.Forms;

namespace ZeldaFullEditor
{

	// TODO: Add a field for SNES address.
	public partial class MovePointer : Form
    {
        public int address;

        public MovePointer()
        {
            InitializeComponent();

            address = Constants.room_header_expanded_default;
            textBox1.Text = address.ToString("X2");
        }

        private void button1_Click(object? sender, EventArgs e)
        {
            int.TryParse(textBox1.Text, NumberStyles.HexNumber, CultureInfo.CurrentCulture, out address);
            Close();
        }
    }
}
