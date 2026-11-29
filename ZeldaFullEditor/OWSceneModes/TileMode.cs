using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.Windows.Forms;
using Lidgren.Network;
using ZeldaFullEditor.Properties;

namespace ZeldaFullEditor.OWSceneModes
{
    public class TileMode
    {
        SceneOW scene;
        List<TileUndo> undoList = new List<TileUndo>();
        List<TileUndo> redoList = new List<TileUndo>();

        int globalmouseTileDownXLOCK = 0;
        int globalmouseTileDownYLOCK = 0;

        byte lockedDirection = 0x00;
        Stopwatch sw = new Stopwatch();

        public TileMode(SceneOW scene)
        {
            this.scene = scene;
        }

        public void Undo()
        {
            if (undoList.Count > 0)
            {
                undoList[undoList.Count - 1].Restore(scene);
                TileUndo tundo = (TileUndo)undoList[undoList.Count - 1].Clone();
                tundo.usedTiles = undoList[undoList.Count - 1].usedTiles;
                redoList.Add(tundo);
                undoList.RemoveAt(undoList.Count - 1);
            }
        }

        public void Redo()
        {
            if (redoList.Count > 0)
            {
                redoList[redoList.Count - 1].RestoreRedo(scene);
                TileUndo tundo = (TileUndo)redoList[redoList.Count - 1].Clone();
                tundo.usedTiles = redoList[redoList.Count - 1].usedTiles;
                undoList.Add(tundo);
                redoList.RemoveAt(redoList.Count - 1);
            }
        }

        public void Copy()
        {
            Clipboard.Clear();
            //TileData td = new TileData((ushort[]) scene.selectedTile.Clone(), scene.selectedTileSizeX);
            //Clipboard.SetData("owtiles", td);
            string c = "ZSTD";
            c += scene.selectedTileSizeX.ToString("X4");

            for (int i = 0; i < scene.SelectedTiles.Length; i++)
            {
                c += scene.SelectedTiles[i].ToString("X4");
            }

            Clipboard.SetText(c);
        }

        public void Paste()
        {
            string c = Clipboard.GetText();
            if (c.Length < 5)
            {
                return;
            }
            if (c.Substring(0, 4) == "ZSTD")
            {
                int p = 8;
                scene.selectedTileSizeX = int.Parse(c.Substring(4, 4), NumberStyles.HexNumber);
                scene.SelectedTiles = new ushort[((c.Length - 8) / 4)];
                for (int i = 0; i < ((c.Length - 8) / 4); i++)
                {
                    scene.SelectedTiles[i] = ushort.Parse(c.Substring(p, 4), NumberStyles.HexNumber);
                    p += 4;
                }
            }

        }

        public void OnMouseDown(MouseEventArgs e)
        {
            //Buildtileset();
            //BuildTiles16Gfx();

            if (!scene.mouse_down)
            {
                int tileX = (e.X / 16);
                int tileY = (e.Y / 16);
                int superX = (tileX / 32);
                int superY = (tileY / 32);
                int mapId = (superY * 8) + superX;
                scene.globalmouseTileDownX = tileX;
                scene.globalmouseTileDownY = tileY;
                globalmouseTileDownXLOCK = tileX;
                globalmouseTileDownYLOCK = tileY;

                scene.selectedMap = mapId + scene.ow.WorldOffset;
                scene.selectedMapParent = scene.ow.AllMaps[scene.selectedMap].ParentID;
                //scene.ow.allmaps[scene.mapHover + scene.ow.worldOffset].BuildMap();

                scene.tileBitmapPtr = GFX.mapblockset16Bitmap.Pointer;
                scene.tileBitmap = new Bitmap(128, 8192, 128, PixelFormat.Format8bppIndexed, scene.tileBitmapPtr);
                scene.tileBitmap.Palette = scene.ow.AllMaps[scene.ow.AllMaps[mapId].ParentID].GFXBitmap.Palette;

                if (scene.selectedMap >= Constants.NumberOfOWMaps)
                {
                    return;
                }

                if (scene.needRedraw)
                {
                    scene.needRedraw = false;
                    return;
                }

                scene.mouse_down = true;

                if (e.Button == MouseButtons.Left)
                {
                    WriteSelectedTilesToMouse(tileX, tileY, e);
                }
                else if (e.Button == MouseButtons.Right)
                {
                    scene.selecting = true;
                    scene.owForm.selectedTileLabel.Text = $"Selected Tile : {scene.SelectedTiles[0]:X4}";
                }
            }
        }


        public void OnMouseDownFill(MouseEventArgs e)
        {
            //Buildtileset();
            //BuildTiles16Gfx();

            if (!scene.mouse_down)
            {
                int tileX = (e.X / 16);
                int tileY = (e.Y / 16);
                int superX = (tileX / 32);
                int superY = (tileY / 32);
                int mapId = (superY * 8) + superX;
                scene.globalmouseTileDownX = tileX;
                scene.globalmouseTileDownY = tileY;
                globalmouseTileDownXLOCK = tileX;
                globalmouseTileDownYLOCK = tileY;

                scene.selectedMap = mapId + scene.ow.WorldOffset;
                scene.selectedMapParent = scene.ow.AllMaps[scene.selectedMap].ParentID;
                //scene.ow.allmaps[scene.mapHover + scene.ow.worldOffset].BuildMap();

                scene.tileBitmapPtr = GFX.mapblockset16Bitmap.Pointer;
                scene.tileBitmap.Palette = scene.ow.AllMaps[scene.ow.AllMaps[mapId].ParentID].GFXBitmap.Palette;

                if (scene.selectedMap >= Constants.NumberOfOWMaps)
                {
                    return;
                }

                if (scene.needRedraw)
                {
                    scene.needRedraw = false;
                    return;
                }

                if (e.Button == MouseButtons.Left)
                {
                    WriteSelectedTilesToMouse(tileX, tileY, e);
                }
                else if (e.Button == MouseButtons.Right)
                {
                    scene.selecting = true;
                    scene.owForm.selectedTileLabel.Text = $"Selected Tile : {scene.SelectedTiles[0]:X4}";
                }
            }
        }


        public void OnMouseUp(MouseEventArgs e)
        {
            if (scene.mouse_down)
            {
                int tileX = (e.X / 16);
                int tileY = (e.Y / 16);
                int superX = (tileX / 32);
                int superY = (tileY / 32);
                int mapId = (superY * 8) + superX + scene.ow.WorldOffset;
                lockedDirection = 0x00;

                if (e.Button == MouseButtons.Right)
                {
                    if (tileX == scene.globalmouseTileDownX && tileY == scene.globalmouseTileDownY)
                    {
                        scene.SelectedTiles = [scene.ow.AllMaps[mapId].TilesUsed[scene.globalmouseTileDownX, scene.globalmouseTileDownY]];
                        scene.selectedTileSizeX = 1;
                    }
                    else
                    {
                        bool reverseX = false;
                        bool reverseY = false;
                        int sizeX = (tileX - scene.globalmouseTileDownX) + 1;
                        int sizeY = (tileY - scene.globalmouseTileDownY) + 1;

                        if (tileX < scene.globalmouseTileDownX)
                        {
                            sizeX = (scene.globalmouseTileDownX - tileX) + 1;
                            reverseX = true;
                        }

                        if (tileY < scene.globalmouseTileDownY)
                        {
                            sizeY = (scene.globalmouseTileDownY - tileY) + 1;
                            reverseY = true;
                        }

                        scene.selectedTileSizeX = sizeX;
                        scene.SelectedTiles = new ushort[(sizeX) * (sizeY)];
                        for (int y = 0; y < sizeY; y++)
                        {
                            for (int x = 0; x < sizeX; x++)
                            {
                                int pX = scene.globalmouseTileDownX;
                                int pY = scene.globalmouseTileDownY;

                                if (reverseX) { pX = tileX; }
                                if (reverseY) { pY = tileY; }
                                scene.SelectedTiles[x + (y * sizeX)] =
                                    scene.ow.AllMaps[mapId].TilesUsed[(pX) + x, (pY) + y];
                            }
                        }
                    }

                    if (scene.SelectedTiles.Length > 0)
                    {
                        int scrollpos = ((scene.SelectedTiles[0] / 8) * 16);
                        if (scrollpos >= scene.owForm.splitContainer1.Panel1.VerticalScroll.Maximum)
                        {
                            scene.owForm.splitContainer1.Panel1.VerticalScroll.Value = scene.owForm.splitContainer1.Panel1.VerticalScroll.Maximum;
                        }
                        else
                        {
                            scene.owForm.splitContainer1.Panel1.VerticalScroll.Value = scrollpos;
                        }
                    }

                    scene.owForm.AdjustTile16BoxScrollBar();
                }
            }

            scene.selecting = false;
            scene.mouse_down = false;

            //scene.Refresh();
            //scene.mainForm.pictureboxOWTiles.Refresh();
            //scene.mainForm.pictureGroupTiles.Refresh();
        }

        private void WriteSelectedTilesToMouse(int tileX, int tileY, MouseEventArgs e)
        {
            int superX = (tileX / 32);
            int superY = (tileY / 32);
            int mapId = (superY * 8) + superX;

            ushort[] undotiles = new ushort[scene.SelectedTiles.Length];
            Span<ushort> undos = undotiles;

            if (Control.ModifierKeys is not Keys.Control)
            {
                if (scene.SelectedTiles.Length >= 1)
                {
                    undoList.Add(new TileUndo(scene.globalmouseTileDownX, scene.globalmouseTileDownY, scene.selectedTileSizeX, undotiles, [.. scene.SelectedTiles], ref scene.ow.AllMaps[mapId].TilesUsed));
                    redoList.Clear();
                }
                else
                {
                    undoList.Add(new TileUndo(scene.globalmouseTileDownX, scene.globalmouseTileDownY, 1, [scene.ow.AllMaps[mapId].TilesUsed[scene.globalmouseTileDownX, scene.globalmouseTileDownY]], [.. scene.SelectedTiles], ref scene.ow.AllMaps[mapId].TilesUsed));
                    redoList.Clear();
                }
            }


            if (scene.SelectedTiles.Length >= 1)
            {
                int y = 0;
                int x = 0;

                foreach (ushort s in scene.SelectedTiles)
                {
                    superX = ((tileX + x) / 32);
                    superY = ((tileY + y) / 32);
                    mapId = (superY * 8) + superX + scene.ow.WorldOffset;

                    ref ushort atile = ref scene.ow.AllMaps[mapId].TilesUsed[scene.globalmouseTileDownX + x, scene.globalmouseTileDownY + y];
                    if (atile == 52)
                    {
                        atile = s;
                        undos[0] = s;
                        undos = undos[1..];
#error fix this
                        //scene.ow.AllMaps[mapId].CopyTile8bpp16(((tileX + x) * 16) - (superX * 512), ((tileY + y) * 16) - (superY * 512), scene.SelectedTiles[i], scene.ow.AllMaps[mapId].GFXPointer, GFX.mapblockset16Bitmap.Pointer);

                    }

                    if (++x >= scene.selectedTileSizeX)
                    {
                        y++;
                        x = 0;
                    }
                }
            }
            else
            {
                ref ushort atile = ref scene.ow.AllMaps[mapId].TilesUsed[scene.globalmouseTileDownX, scene.globalmouseTileDownY];

                if (atile == 52)
                {
                    undos[0] = atile = scene.SelectedTiles[0];
#error fix this
                    //scene.ow.AllMaps[mapId].CopyTile8bpp16(((tileX + x) * 16) - (superX * 512), ((tileY + y) * 16) - (superY * 512), scene.SelectedTiles[i], scene.ow.AllMaps[mapId].GFXPointer, GFX.mapblockset16Bitmap.Pointer);

                }
            }
        }


        public void OnMouseMove(MouseEventArgs e)
        {
            if (!scene.initialized)
            {
                return;
            }

            scene.mouseX_Real = e.X;
            scene.mouseY_Real = e.Y;
            int mouseTileX = e.X.Clamp(0, 4080) / 16;
            int mouseTileY = e.Y.Clamp(0, 4080) / 16;
            int mapX = (mouseTileX / 32);
            int mapY = (mouseTileY / 32);

            scene.mapHover = mapX + (mapY * 8);

            if (scene.mapHover + scene.ow.WorldOffset >= Constants.NumberOfOWMaps)
            {
                return;
            }

            if (scene.lastHover != scene.mapHover)
            {
                scene.ow.AllMaps[scene.mapHover + scene.ow.WorldOffset].BuildMap();
                scene.lastHover = scene.mapHover;
            }

            if (scene.lastTileHoverX == mouseTileX && scene.lastTileHoverY == mouseTileY)
            {
                return;
            }

            if (scene.mouse_down)
            {
                if (e.Button == MouseButtons.Left)
                {
                    int tileX = int.Clamp(e.X / 16, 0, 255);
                    int tileY = int.Clamp(e.Y / 16, 0, 255);

                    scene.globalmouseTileDownX = tileX;
                    scene.globalmouseTileDownY = tileY;

                    if (Control.ModifierKeys == Keys.Shift)
                    {
                        if (lockedDirection == 0x00)
                        {
                            if (scene.lastTileHoverX != mouseTileX)
                            {
                                lockedDirection = 0x01;
                            }
                            if (scene.lastTileHoverY != mouseTileY)
                            {
                                lockedDirection = 0x02;
                            }
                        }
                    }

                    if (lockedDirection == 0x01)
                    {
                        scene.globalmouseTileDownY = tileY = globalmouseTileDownYLOCK;
                    }

                    if (lockedDirection == 0x02)
                    {
                        scene.globalmouseTileDownX = tileX = globalmouseTileDownXLOCK;
                    }

                    WriteSelectedTilesToMouse(tileX, tileY, e);
                }
            }

#error fix this is it required? can it be put into the above???
            // Refresh the tile preview
            if (scene.SelectedTiles.Length >= 1)
            {
                int sX = mouseTileX / 32;
                int sY = mouseTileY / 32;
                int y = 0;
                int x = 0;
                int mapId = 0 + scene.ow.WorldOffset;

                for (int i = 0; i < scene.SelectedTiles.Length; i++)
                {
                    if (scene.globalmouseTileDownX + x < 255 && scene.globalmouseTileDownY + y < 255)
                    {
                        sX = (mouseTileX + x) / 32;
                        sY = (mouseTileY + y) / 32;
                        mapId = (sY * 8) + sX + scene.ow.WorldOffset;

                        if (mapId >= 0x40 + scene.ow.WorldOffset)
                        {
                            break;
                        }

                        if (mapId < Constants.NumberOfOWMaps)
                        {
                            scene.ow.AllMaps[mapId].CopyTile8bpp16(x * 16, y * 16, scene.SelectedTiles[i], scene.temptilesgfxPtr, GFX.mapblockset16Bitmap.Pointer);
                        }
                    }

                    x++;
                    if (x >= scene.selectedTileSizeX)
                    {

                        y++;
                        x = 0;
                    }
                }

                if (mapId >= 0x40 + scene.ow.WorldOffset)
                {
                    return;
                }

                if (mapId < Constants.NumberOfOWMaps)
                {
                    scene.tilesgfxBitmap.Palette = scene.ow.AllMaps[mapId].GFXBitmap.Palette;
                }

                scene.lastTileHoverX = mouseTileX;
                scene.lastTileHoverY = mouseTileY;
            }
        }
    }
}
