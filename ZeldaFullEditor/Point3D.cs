namespace ZeldaFullEditor
{
    public class Point3D
    {
        public sbyte X, Y, Z = 0;

        public Point3D(sbyte x, sbyte y, sbyte z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public class Face3D
        {
            public sbyte[] Vertice;

            public Face3D(sbyte[] vertex)
            {
                Vertice = vertex;
            }
        }
    }
}
