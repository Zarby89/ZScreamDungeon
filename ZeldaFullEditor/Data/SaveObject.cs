using System;
using System.IO;

namespace ZeldaFullEditor
{
    /// <summary>
    ///     A data class containing data for individual dungeon sprites, objects, and pot items when saving.
    /// </summary>
    [Serializable]
    public class SaveObject
    {
        /// <summary>
        ///     Gets or sets the Y position of the object.
        /// </summary>
        public byte X { get; set; }

        /// <summary>
        ///     Gets or sets the Y position of the object.
        /// </summary>
        public byte Y { get; set; }

        /// <summary>
        ///     Gets or sets the layer the object is on.
        /// </summary>
        public byte Layer { get; set; }

        /// <summary>
        ///     Gets or sets the sub type of the sprite.
        /// </summary>
        public byte Subtype { get; set; }

        /// <summary>
        ///     Gets or sets the overlord byte of the sprite.
        /// </summary>
        public byte Overlord { get; set; }

        /// <summary>
        ///     Gets or sets the ID of the sprite.
        /// </summary>
        public byte ID { get; set; }

        /// <summary>
        ///     Gets or sets the tile ID of the room object or pot item.
        /// </summary>
        public ushort TileID { get; set; }

        /// <summary>
        ///     Gets or sets the size of the room object.
        /// </summary>
        public byte Size { get; set; }

        /// <summary>
        ///     Gets or sets the room object options.
        /// </summary>
        public ObjectOption Options { get; set; }

        /// <summary>
        ///     Gets or sets the type of object (pot item, room object, or sprite).
        /// </summary>
        public Type Type { get; set; }

        /// <summary>
        ///     Initializes a new instance of the <see cref="SaveObject"/> class as a sprite.
        /// </summary>
        /// <param name="sprite"> The sprite. </param>
        public SaveObject(Sprite sprite) // Sprite Format
        {
            X = sprite.x;
            Y = sprite.y;
            ID = sprite.id;
            Layer = sprite.layer;
            Subtype = sprite.subtype;
            Type = typeof(Sprite);
        }

        /// <summary>
        ///     Initializes a new instance of the <see cref="SaveObject"/> class as a room object.
        /// </summary>
        /// <param name="roomObject"> The room object. </param>
        public SaveObject(Room_Object roomObject) // Room_Object
        {
            X = roomObject.X;
            Y = roomObject.Y;
            TileID = roomObject.id;
            Layer = (byte)roomObject.Layer;
            Size = roomObject.Size;
            Options = roomObject.options;
            Type = typeof(Room_Object);
        }

        /// <summary>
        ///     Initializes a new instance of the <see cref="SaveObject"/> class as a pot item.
        /// </summary>
        /// <param name="potItem"> The pot item. </param>
        public SaveObject(PotItem potItem) // Pot Item
        {
            X = potItem.x;
            Y = potItem.y;
            TileID = potItem.id;
            Layer = (byte)(potItem.bg2 ? 1 : 0);
            Type = typeof(PotItem);
        }

        /// <summary>
        ///     Initializes a new instance of the <see cref="SaveObject"/> class.
        /// </summary>
        /// <param name="br"> The BinaryReader handeling the data from ROM. </param>
        /// <param name="type"> The type of object. </param>
        public SaveObject(BinaryReader br, Type type) // From file
        {
            TileID = (ushort)br.ReadInt16();
            X = br.ReadByte();
            Y = br.ReadByte();
            Layer = br.ReadByte();
            Size = br.ReadByte();
            Options = (ObjectOption)br.ReadByte();
            Type = type;
        }

        /// <summary>
        ///     Saves the object data to ROM.
        /// </summary>
        /// <param name="bw"> A BinaryWriter that handles the writing to ROM. </param>
        public void SaveToFile(BinaryWriter bw)
        {
            if (Type == typeof(Room_Object))
            {
                bw.Write(TileID);
                bw.Write(X);
                bw.Write(Y);
                bw.Write(Layer);
                bw.Write(Size);
                bw.Write((byte)Options);
            }
        }

        #region Unused

        /// <summary>
        ///     Returns all the data from the object as a string.
        /// </summary>
        /// <returns> A string with all the data from the object. </returns>
        public override string ToString()
        {
            string a = "NULLDAT";
            if (Type == typeof(Sprite))
            {
                a += "S";
                a += (char)ID;
                a += (char)X;
                a += (char)Y;
                a += (char)Layer;
                a += (char)Subtype;
                a += "Z";
            }
            else if (Type == typeof(Room_Object))
            {
                a += "O";
                a += (char)(TileID & 0xFF);
                a += (char)(TileID >> 8);
                a += (char)X;
                a += (char)Y;
                a += (char)Layer;
                a += (char)Size;
            }
            else if (Type == typeof(PotItem))
            {
                a += "P";
                a += (char)TileID;
                a += (char)X;
                a += (char)Y;
                a += (char)Layer;
                a += "ZZ";
            }

            return a;
        }

        /// <summary>
        ///     Reads in and applies data from the given string.
        /// </summary>
        /// <param name="s"> The string to get the data from. </param>
        public void FromString(string s)
        {
            if (s[0] == 'S')
            {
                ID = (byte)s[1];
                X = (byte)s[2];
                Y = (byte)s[3];
                Layer = (byte)s[4];
                Subtype = (byte)s[5];
            }

            if (s[0] == 'O')
            {
                ushort tempId = (ushort)((byte)s[2] << 8);
                tempId += (byte)s[1];
                TileID = tempId;
                X = (byte)s[3];
                Y = (byte)s[4];
                Layer = (byte)s[5];
                Size = (byte)s[6];
            }

            if (s[0] == 'P')
            {
                TileID = (byte)s[1];
                X = (byte)s[2];
                Y = (byte)s[3];
                Layer = (byte)s[4];
            }
        }

        #endregion
    }
}
