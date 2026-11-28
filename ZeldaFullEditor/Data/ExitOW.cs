using System;
using System.Windows.Forms;
using static ZeldaFullEditor.OverworldMap;

namespace ZeldaFullEditor
{
    /// <summary>
    ///     A data class containing all the info for oveworld exits.
    /// </summary>
    [Serializable]
    public class ExitOW
    {
        /// <summary>
        ///     Gets or sets the map ID for the exit.
        /// </summary>
        public byte MapID { get; set; }

        /// <summary>
        ///     Gets or sets the Y scroll mod for the exit.
        /// </summary>
        public byte ScrollModY { get; set; }

        /// <summary>
        ///     Gets or sets the X scroll mod for the exit.
        /// </summary>
        public byte ScrollModX { get; set; }

        /// <summary>
        ///     Gets or sets the editor X door position for the exit.
        /// </summary>
        public byte DoorXEditor { get; set; }

        /// <summary>
        ///     Gets or sets the editor Y door position for the exit.
        /// </summary>
        public byte DoorYEditor { get; set; }

        /// <summary>
        ///     Gets or sets the X area for the exit.
        /// </summary>
        public byte AreaX { get; set; }

        /// <summary>
        ///     Gets or sets the Y area for the exit.
        /// </summary>
        public byte AreaY { get; set; }

        /// <summary>
        ///     Gets or sets the VRAM location for the exit.
        /// </summary>
        public ushort VRAMLocation { get; set; }

        /// <summary>
        ///     Gets or sets the X scroll for the exit.
        /// </summary>
        public ushort XScroll { get; set; }

        /// <summary>
        ///     Gets or sets the Y scroll for the exit.
        /// </summary>
        public ushort YScroll { get; set; }

        /// <summary>
        ///     Gets or sets the camera X position for the exit.
        /// </summary>
        public ushort CameraX { get; set; }

        /// <summary>
        ///     Gets or sets the camera Y position for the exit.
        /// </summary>
        public ushort CameraY { get; set; }

        /// <summary>
        ///     Gets or sets the 1st door type for the exit.
        /// </summary>
        public ushort DoorType1 { get; set; }

        /// <summary>
        ///     Gets or sets the 2nd door type for the exit.
        /// </summary>
        public ushort DoorType2 { get; set; }

        /// <summary>
        ///     Gets or sets the room ID for the exit.
        /// </summary>
        public ushort RoomID { get; set; }

        /// <summary>
        ///     Gets or sets the player X position for the exit.
        /// </summary>
        public ushort PlayerX { get; set; }

        /// <summary>
        ///     Gets or sets the player Y position for the exit.
        /// </summary>
        public ushort PlayerY { get; set; }

        /// <summary>
        ///     Gets or sets a value indicating whether the exit values are automatically calculated or not.
        /// </summary>
        public bool IsAutomatic { get; set; } = true;

        /// <summary>
        ///     Gets or sets a value indicating whether the exit is deleted or not.
        /// </summary>
        public bool Deleted { get; set; } = false;

        /// <summary>
        ///     Gets or sets the unique ID for the exit.
        /// </summary>
        public int UniqueID { get; set; } = 0;

        /// <summary>
        ///     Initializes a new instance of the <see cref="ExitOW"/> class.
        /// </summary>
        /// <param name="roomID"> The room ID. </param>
        /// <param name="mapID"> The map ID. </param>
        /// <param name="vramLocation"> The VRAM location. </param>
        /// <param name="yScroll"> The Y scroll. </param>
        /// <param name="xScroll"> The X scroll. </param>
        /// <param name="playerY"> The player Y position. </param>
        /// <param name="playerX"> The player X position. </param>
        /// <param name="cameraY"> The camera Y position. </param>
        /// <param name="cameraX"> The camera X position. </param>
        /// <param name="scrollModY"> The Y scroll mod. </param>
        /// <param name="scrollModX"> The X scroll mod. </param>
        /// <param name="doorType1"> The 1st door type. </param>
        /// <param name="doorType2"> The 2nd door type. </param>
        public ExitOW(ushort roomID, byte mapID, ushort vramLocation, ushort yScroll, ushort xScroll, ushort playerY, ushort playerX, ushort cameraY, ushort cameraX, byte scrollModY, byte scrollModX, ushort doorType1, ushort doorType2)
        {
            RoomID = roomID;
            MapID = mapID;
            VRAMLocation = vramLocation;
            XScroll = xScroll;
            YScroll = yScroll;
            PlayerX = playerX;
            PlayerY = playerY;
            CameraX = cameraX;
            CameraY = cameraY;
            ScrollModY = scrollModY;
            ScrollModX = scrollModX;
            DoorType1 = doorType1;
            DoorType2 = doorType2;

            if (doorType1 != 0)
            {
                int p = (doorType1 & 0x7FFF) >> 1;
                DoorXEditor = (byte)(p % 64);
                DoorYEditor = (byte)(p >> 6);
            }

            if (doorType2 != 0)
            {
                int p = (doorType2 & 0x7FFF) >> 1;
                DoorXEditor = (byte)(p % 64);
                DoorYEditor = (byte)(p >> 6);
            }

            int mapX = mapID - ((mapID / 8) * 8);
            int mapY = mapID / 8;

            AreaX = (byte)(Math.Abs(playerX - (mapX * 512)) / 16);
            AreaY = (byte)(Math.Abs(playerY - (mapY * 512)) / 16);

            UniqueID = ROM.uniqueExitID;
            ROM.uniqueExitID += 1;
        }

        /// <summary>
        ///     This function makes a copy of this exit and returns it as a new one.
        /// </summary>
        /// <returns> A new copy of this exit. </returns>
        public ExitOW Copy()
        {
            return new ExitOW(
            RoomID,
            MapID,
            VRAMLocation,
            XScroll,
            YScroll,
            PlayerX,
            PlayerY,
            CameraX,
            CameraY,
            ScrollModY,
            ScrollModX,
            DoorType1,
            DoorType2);
        }

        public void SpecialUpdatePosition(Overworld overworld)
        {
            PlayerX = (ushort)((PlayerX / 8) * 8).Clamp(0, 4088);
            PlayerY = (ushort)((PlayerY / 8) * 8).Clamp(0, 4088);

            UpdateMapStuff(MapID, overworld);

            YScroll = (ushort)(YScroll - 2);
        }

        /// <summary>
        ///     Updates certain exit properties based on the given area map ID.
        /// </summary>
        /// <param name="mapID"> The ID of the area map. </param>
        /// <param name="overworld"> The current Overworld. </param>
        public void UpdateMapStuff(byte mapID, Overworld overworld)
        {
            MapID = mapID;

            AreaSizeEnum areaSize = overworld.AllMaps[mapID].AreaSize;
            int areaSizeX = areaSize == AreaSizeEnum.LargeArea || areaSize == AreaSizeEnum.WideArea ? 768 : 256;
            int areaSizeY = areaSize == AreaSizeEnum.LargeArea || areaSize == AreaSizeEnum.TallArea ? 768 : 256;

            mapID %= 0x40;

            int mapX = mapID - ((mapID / 8) * 8);
            int mapY = mapID / 8;

            AreaX = (byte)(Math.Abs(PlayerX - (mapX * 512)) / 16);
            AreaY = (byte)(Math.Abs(PlayerY - (mapY * 512)) / 16);

            AreaX = AreaX.Clamp(0, 63);
            AreaY = AreaY.Clamp(0, 63);

            // If we are on a small area, reduce the area sizes.
            if (areaSizeX == 256)
            {
                AreaX = AreaX.Clamp(0, 31);
            }

            if (areaSizeY == 256)
            {
                AreaY = AreaY.Clamp(0, 31);
            }

            // mapx, mapy = "super map" position on the grid *512.
            int mapx = (mapID & 7) << 9;
            int mapy = (mapID & 56) << 6;
            if (IsAutomatic)
            {
                /*
				Zarby:
				vanilla values of link's house are ->
				ScrollY: 0A9A
				ScrollX: 0832

				PY: 0AE8
				PX: 08B8

				if you subtract these you get -134 and -78.

				Jared_Brain_: further testing by zarby revealed that these values are different for every entrance.
				completly centered is -120 and -80.
				*/

                XScroll = (ushort)(PlayerX - 120);
                YScroll = (ushort)(PlayerY - 80);
                if (XScroll > 0xFF80)
                {
                    XScroll = (ushort)mapx;
                }

                if (XScroll < mapx)
                {
                    XScroll = (ushort)mapx;
                }

                if (YScroll > 0xFF80)
                {
                    YScroll = (ushort)mapy;
                }

                if (YScroll < mapy)
                {
                    YScroll = (ushort)mapy;
                }

                if (XScroll > mapx + areaSizeX)
                {
                    XScroll = (ushort)(mapx + areaSizeX);
                }

                if (YScroll > mapy + areaSizeY + 32)
                {
                    YScroll = (ushort)(mapy + areaSizeY + 32);
                }

                CameraX = (ushort)(PlayerX + 0x07);
                CameraY = (ushort)(PlayerY + 0x1F);

                if (CameraX < mapx + 127)
                {
                    CameraX = (ushort)(mapx + 127);
                }

                if (CameraY < mapy + 111)
                {
                    CameraY = (ushort)(mapy + 111);
                }

                if (CameraX > mapx + 127 + areaSizeX)
                {
                    CameraX = (ushort)(mapx + 127 + areaSizeX);
                }

                if (CameraY > mapy + 143 + areaSizeY)
                {
                    CameraY = (ushort)(mapy + 143 + areaSizeY);
                }
            }

            short vramXScroll = (short)(XScroll - mapx);
            short vramYScroll = (short)(YScroll - mapy);

            VRAMLocation = (ushort)(((vramYScroll & 0xFFF0) << 3) | ((vramXScroll & 0xFFF0) >> 3));

            Console.WriteLine("Exit:      0x" + RoomID.ToString("X2") + " MapId: 0x" + mapID.ToString("X2") + " X: " + AreaX + " Y: " + AreaY + " CameraX: " + CameraX + " CameraY: " + CameraY + " XScroll: " + XScroll + " YScroll: " + YScroll + " PlayerX: " + PlayerX + " PlayerY: " + PlayerY);
        }
    }
}
