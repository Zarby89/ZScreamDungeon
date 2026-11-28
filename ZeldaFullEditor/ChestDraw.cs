namespace ZeldaFullEditor
{
    class ChestDraw
    {
        public int X { get; set; }
        public int Y { get; set; }

        public bool MX { get; set; }
        public bool MY { get; set; }

        public ChestDraw(int x, int y, bool mx = false, bool my = false)
        {
            X = x;
            Y = y;
            MX = mx;
            MY = my;
        }
    }
}
