namespace ZeldaFullEditor.Gui.ExtraForms
{
    public partial class NetworkForm : Form
    {
        public NetworkForm()
        {
            InitializeComponent();
        }
        public string ip = "127.0.0.1";
        public string port = "14242";
        private void button1_Click(object? sender, EventArgs e)
        {
            ip = textBox1.Text;
            port = textBox2.Text;
            Close();
        }
    }
}
