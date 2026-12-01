namespace ZeldaFullEditor
{
    public class T32UniqueCounter
    {
        public int X = 0;
        public int Y = 0;
        public int Count = 0;
        public ulong ID = 0;

        public T32UniqueCounter(int x, int y, int count, ulong tileid)
        {
            X = x;
            Y = y;
            Count = count;
            ID = tileid;
        }
    }
}
