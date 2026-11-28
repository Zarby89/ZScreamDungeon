using System;
using static ZeldaFullEditor.OverworldMap;

namespace ZeldaFullEditor
{
    public class TransportOW
    {
        public ushort
            vramLocation,
            xScroll,
            yScroll,
            playerX,
            playerY,
            cameraX,
            cameraY,
            MapID,
            whirlpoolPos;

        public byte
            unk1,
            unk2,
            AreaX,
            AreaY;

        public bool isAutomatic = true;

        public int ID = 0;

        public TransportOW(byte mapID, ushort vramLocation, ushort yScroll, ushort xScroll, ushort playerY, ushort playerX, ushort cameraY, ushort cameraX, byte unk1, byte unk2, ushort whirlpoolPos)
        {
            MapID = mapID;
            this.vramLocation = vramLocation;
            this.xScroll = xScroll;
            this.yScroll = yScroll;
            this.playerX = playerX.Clamp(0, 4088);
            this.playerY = playerY.Clamp(0, 4088);
            this.cameraX = cameraX;
            this.cameraY = cameraY;
            this.unk1 = unk1;
            this.unk2 = unk2;
            this.whirlpoolPos = whirlpoolPos;

            int mapX = mapID - ((mapID / 8) * 8);
            int mapY = mapID / 8;

            AreaX = (byte)(Math.Abs(playerX - (mapX * 512)) / 16);
            AreaY = (byte)(Math.Abs(playerY - (mapY * 512)) / 16);

            ID = ROM.uniqueTransportID++;
        }

        public void updateMapStuff(byte mapID, Overworld ow)
        {
            AreaSizeEnum areaSize = ow.AllMaps[mapID].AreaSize;
            int areaSizeX = 256;
            int areaSizeY = 256;

            areaSizeX = areaSize == AreaSizeEnum.LargeArea || areaSize == AreaSizeEnum.WideArea ? 768 : 256;
            areaSizeY = areaSize == AreaSizeEnum.LargeArea || areaSize == AreaSizeEnum.TallArea ? 768 : 256;

            MapID = mapID;
            var mapx = (mapID & 7) << 9;
            var mapy = (mapID & 0x38) << 6;
            xScroll = (ushort)(playerX - 134);
            yScroll = (ushort)(playerY - 78);

            if (xScroll < mapx)
            {
                xScroll = (ushort)mapx;
            }

            if (yScroll < mapy)
            {
                yScroll = (ushort)mapy;
            }

            if (xScroll > mapx + areaSizeX)
            {
                xScroll = (ushort)(mapx + areaSizeX);
            }

            if (yScroll > mapy + areaSizeY + 30)
            {
                yScroll = (ushort)(mapy + areaSizeY + 30);
            }

            cameraX = playerX;
            cameraY = (ushort)(playerY + 19);

            if (cameraX < mapx + 127)
            {
                cameraX = (ushort)(mapx + 127);
            }
            else if (cameraX > mapx + 127 + areaSizeX)
            {
                cameraX = (ushort)(mapx + 127 + areaSizeX);
            }

            if (cameraY < mapy + 111)
            {
                cameraY = (ushort)(mapy + 111);
            }
            else if (cameraY > mapy + 143 + areaSizeY)
            {
                cameraY = (ushort)(mapy + 143 + areaSizeY);
            }

            var vramXScroll = (ushort)(xScroll - mapx);
            var vramYScroll = (ushort)(yScroll - mapy);

            vramLocation = (ushort)((vramYScroll & 0xFFF0) << 3 | (vramXScroll & 0xFFF0) >> 3);

            Console.WriteLine("Transport: " + ID.ToString("X2") + " MapID: " + mapID.ToString("X2") + " X: " + playerX + " Y: " + playerY);
        }
    }
}
