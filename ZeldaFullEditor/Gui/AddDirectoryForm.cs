namespace ZeldaFullEditor.Gui
{
    public partial class AddDirectoryForm : Form
    {

        public string DirName = "";
        public AddDirectoryForm()
        {
            InitializeComponent();
        }

        private void AcceptButton_Click(object? sender, EventArgs e)
        {
            DirName = directoryTextbox.Text;
            Close();
        }

        private void button1_Click(object? sender, EventArgs e)
        {
            Close();
        }
    }
}
