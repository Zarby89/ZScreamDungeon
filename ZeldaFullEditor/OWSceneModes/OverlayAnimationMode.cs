using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using Lidgren.Network;
using ZeldaFullEditor.Properties;

namespace ZeldaFullEditor.OWSceneModes
{
    public class OverlayAnimationMode
    {
        SceneOW _scene;
        public byte selectedFrame = 0;

        public OverlayAnimationMode(SceneOW scene)
        {
            _scene = scene;
        }

        public void OnMouseDown(MouseEventArgs e)
        {
            if (!_scene.mouse_down)
            {
                int tileX = (e.X / 16);
                int tileY = (e.Y / 16);
                int superX = (tileX / 32);
                int superY = (tileY / 32);
                int mapId = (superY * 8) + superX;
                _scene.globalmouseTileDownX = tileX;
                _scene.globalmouseTileDownY = tileY;

                _scene.selectedMap = mapId + _scene.ow.WorldOffset;
                _scene.selectedMapParent = _scene.ow.AllMaps[_scene.selectedMap].ParentID;

                int mid = _scene.ow.AllMaps[_scene.selectedMap].ParentID;
                int superMX = (mid % 8) * 32;
                int superMY = (mid / 8) * 32;

                _scene.tileBitmapPtr = GFX.mapblockset16Bitmap.Pointer;
                _scene.tileBitmap = new Bitmap(128, 8192, 128, PixelFormat.Format8bppIndexed, _scene.tileBitmapPtr);
                _scene.tileBitmap.Palette = _scene.ow.AllMaps[_scene.ow.AllMaps[mapId].ParentID].GFXBitmap.Palette;

                if (_scene.needRedraw)
                {
                    _scene.needRedraw = false;
                    return;
                }

                _scene.mouse_down = true;

                if (e.Button == MouseButtons.Left)
                {
                    if (_scene.SelectedTiles.Length >= 1)
                    {
                        int y = 0;
                        int x = 0;
                        ushort[] undotiles = new ushort[_scene.SelectedTiles.Length];

                        for (int i = 0; i < _scene.SelectedTiles.Length; i++)
                        {
                            superX = ((tileX + x) / 32);
                            superY = ((tileY + y) / 32);
                            mapId = (superY * 8) + superX + _scene.ow.WorldOffset;

                            /*
                            undotiles[i] = scene.ow.allmaps[mapId].tilesUsed[scene.globalmouseTileDownX + x, scene.globalmouseTileDownY + y];
                            scene.ow.allmaps[mapId].tilesUsed[scene.globalmouseTileDownX + x, scene.globalmouseTileDownY + y] = scene.selectedTile[i];
                            scene.ow.allmaps[mapId].CopyTile8bpp16(((tileX + x) * 16) - (superX * 512), ((tileY + y) * 16) - (superY * 512), scene.selectedTile[i], scene.ow.allmaps[mapId].gfxPtr, scene.ow.allmaps[mapId].blockset16);
                            */

                            TilePos tp = new TilePos((byte)((_scene.globalmouseTileDownX + x) - superMX), (byte)((_scene.globalmouseTileDownY + y) - superMY), _scene.SelectedTiles[i]);
                            TilePos tf = _scene.compareTilePosT(tp, _scene.ow.AllAnimationOverlays[mid].FramesList[selectedFrame].ToArray());

                            if (Control.ModifierKeys == Keys.Control)
                            {
                                _scene.ow.AllAnimationOverlays[mid].FramesList[selectedFrame].Remove(tf);
                                x++;
                                if (x >= _scene.selectedTileSizeX)
                                {
                                    y++;
                                    x = 0;
                                }

                                continue;
                            }

                            if (tf == null)
                            {
                                _scene.ow.AllAnimationOverlays[mid].FramesList[selectedFrame].Add(tp);
                            }
                            else
                            {
                                _scene.ow.AllAnimationOverlays[mid].FramesList[selectedFrame].Remove(tf);
                                _scene.ow.AllAnimationOverlays[mid].FramesList[selectedFrame].Add(tp);
                            }

                            x++;
                            if (x >= _scene.selectedTileSizeX)
                            {
                                y++;
                                x = 0;
                            }
                        }
                    }

                }
                else if (e.Button == MouseButtons.Right)
                {
                    _scene.selecting = true;
                }
            }
        }

        public void OnMouseUp(MouseEventArgs e)
        {
            if (_scene.mouse_down)
            {
                int tileX = e.X / 16;
                int tileY = e.Y / 16;
                int superX = tileX / 32;
                int superY = tileY / 32;

                // TODO: Why are we calculating the mapId and then right after using what could be the previous one? is there a reason for this? Needs more investigation.
                int mapId = (superY * 8) + superX + _scene.ow.WorldOffset;
                int mid = _scene.ow.AllMaps[_scene.selectedMap].ParentID;
                int superMX = (mid % 8) * 32;
                int superMY = (mid / 8) * 32;

                if (e.Button == MouseButtons.Right)
                {
                    if (tileX == _scene.globalmouseTileDownX && tileY == _scene.globalmouseTileDownY)
                    {
                        TilePos tp = new TilePos((byte)(tileX - superMX), (byte)(tileY - superMY), 0);
                        TilePos tf = _scene.compareTilePosT(tp, _scene.ow.AllAnimationOverlays[mid].FramesList[selectedFrame].ToArray());

                        if (tf == null)
                        {
                            if (tileX == _scene.globalmouseTileDownX && tileY == _scene.globalmouseTileDownY)
                            {
                                _scene.SelectedTiles = new ushort[1] { _scene.ow.AllMaps[mapId].TilesUsed[_scene.globalmouseTileDownX, _scene.globalmouseTileDownY] };
                                _scene.selectedTileSizeX = 1;
                            }
                        }
                        else
                        {
                            _scene.SelectedTiles = new ushort[1] { tf.tileId };
                            _scene.selectedTileSizeX = 1;
                        }
                    }
                    else
                    {
                        bool reverseX = false;
                        bool reverseY = false;
                        int sizeX = (tileX - _scene.globalmouseTileDownX) + 1;
                        int sizeY = (tileY - _scene.globalmouseTileDownY) + 1;

                        if (tileX < _scene.globalmouseTileDownX)
                        {
                            sizeX = (_scene.globalmouseTileDownX - tileX) + 1;
                            reverseX = true;
                        }

                        if (tileY < _scene.globalmouseTileDownY)
                        {
                            sizeY = (_scene.globalmouseTileDownY - tileY) + 1;
                            reverseY = true;
                        }

                        _scene.selectedTileSizeX = sizeX;
                        _scene.SelectedTiles = new ushort[(sizeX) * (sizeY)];
                        for (int y = 0; y < sizeY; y++)
                        {
                            for (int x = 0; x < sizeX; x++)
                            {
                                int pX = _scene.globalmouseTileDownX;
                                int pY = _scene.globalmouseTileDownY;

                                if (reverseX) { pX = tileX; }
                                if (reverseY) { pY = tileY; }

                                _scene.SelectedTiles[x + (y * sizeX)] = _scene.ow.AllMaps[mapId].TilesUsed[(pX) + x, (pY) + y];
                            }
                        }
                    }

                    if (_scene.SelectedTiles.Length > 0)
                    {
                        int scrollpos = (_scene.SelectedTiles[0] / 8) * 16;
                        if (scrollpos >= _scene.owForm.splitContainer1.Panel1.VerticalScroll.Maximum)
                        {
                            _scene.owForm.splitContainer1.Panel1.VerticalScroll.Value = _scene.owForm.splitContainer1.Panel1.VerticalScroll.Maximum;
                        }
                        else
                        {
                            _scene.owForm.splitContainer1.Panel1.VerticalScroll.Value = scrollpos;
                        }

                        _scene.owForm.tilePictureBox.Refresh();
                    }
                }
            }

            _scene.selecting = false;
            _scene.mouse_down = false;

            //scene.Refresh();
            //scene.mainForm.pictureboxOWTiles.Refresh();
            //scene.mainForm.pictureGroupTiles.Refresh();
        }

        public void OnMouseMove(MouseEventArgs e)
        {
            if (!_scene.initialized)
            {
                return;
            }

            _scene.mouseX_Real = e.X;
            _scene.mouseY_Real = e.Y;
            int mouseTileX = e.X.Clamp(0, 4080) / 16;
            int mouseTileY = e.Y.Clamp(0, 4080) / 16;
            int mapX = (mouseTileX / 32);
            int mapY = (mouseTileY / 32);

            _scene.mapHover = mapX + (mapY * 8);

            if (_scene.lastTileHoverX != mouseTileX || _scene.lastTileHoverY != mouseTileY)
            {
                if (_scene.mouse_down)
                {
                    if (e.Button == MouseButtons.Left)
                    {
                        int tileX = (e.X / 16);
                        int tileY = (e.Y / 16);
                        if (tileX < 0) { tileX = 0; }
                        if (tileY < 0) { tileY = 0; }
                        if (tileX > 255) { tileX = 255; }
                        if (tileY > 255) { tileY = 255; }
                        int superX = (tileX / 32);
                        int superY = (tileY / 32);
                        int mapId = (superY * 8) + superX;
                        _scene.globalmouseTileDownX = tileX;
                        _scene.globalmouseTileDownY = tileY;
                        int mid = _scene.ow.AllMaps[_scene.selectedMap].ParentID;
                        int superMX = (mid % 8) * 32;
                        int superMY = (mid / 8) * 32;

                        if (_scene.SelectedTiles.Length >= 1)
                        {
                            ushort[] undotiles = new ushort[_scene.SelectedTiles.Length];
                            int y = 0;
                            int x = 0;

                            for (int i = 0; i < _scene.SelectedTiles.Length; i++)
                            {
                                superX = ((tileX + x) / 32);
                                superY = ((tileY + y) / 32);
                                mapId = (superY * 8) + superX + _scene.ow.WorldOffset;
                                if (_scene.globalmouseTileDownX + x < 255 && _scene.globalmouseTileDownY + y < 255)
                                {
                                    /*
                                    undotiles[i] = scene.ow.allmaps[mapId].tilesUsed[scene.globalmouseTileDownX + x, scene.globalmouseTileDownY + y];
                                    scene.ow.allmaps[mapId].tilesUsed[scene.globalmouseTileDownX + x, scene.globalmouseTileDownY + y] = scene.selectedTile[i];
                                    scene.ow.allmaps[mapId].CopyTile8bpp16(((tileX + x) * 16) - (superX * 512), ((tileY + y) * 16) - (superY * 512), scene.selectedTile[i], scene.ow.allmaps[mapId].gfxPtr, scene.ow.allmaps[mapId].blockset16);
                                    */

                                    TilePos tp = new TilePos((byte)(tileX - (superMX) + x), (byte)(tileY - (superMY) + y), _scene.SelectedTiles[i]);
                                    TilePos tf = _scene.compareTilePosT(tp, _scene.ow.AllAnimationOverlays[mid].FramesList[selectedFrame].ToArray());
                                    if (Control.ModifierKeys == Keys.Control)
                                    {
                                        _scene.ow.AllAnimationOverlays[mid].FramesList[selectedFrame].Remove(tf);
                                        x++;
                                        if (x >= _scene.selectedTileSizeX)
                                        {
                                            y++;
                                            x = 0;
                                        }

                                        continue;
                                    }

                                    if (tf == null)
                                    {
                                        _scene.ow.AllAnimationOverlays[mid].FramesList[selectedFrame].Add(tp);
                                    }
                                    else
                                    {
                                        _scene.ow.AllAnimationOverlays[mid].FramesList[selectedFrame].Remove(tf);
                                        _scene.ow.AllAnimationOverlays[mid].FramesList[selectedFrame].Add(tp);
                                    }
                                }

                                x++;
                                if (x >= _scene.selectedTileSizeX)
                                {
                                    y++;
                                    x = 0;
                                }
                            }
                        }
                    }
                }

                _scene.lastTileHoverX = mouseTileX;
                _scene.lastTileHoverY = mouseTileY;

                // Refresh the tile preview
                if (_scene.SelectedTiles.Length >= 1)
                {
                    int sX = (mouseTileX / 32);
                    int sY = (mouseTileY / 32);
                    int y = 0;
                    int x = 0;
                    int mapId = 0 + _scene.ow.WorldOffset;

                    for (int i = 0; i < _scene.SelectedTiles.Length; i++)
                    {
                        if (_scene.globalmouseTileDownX + x < 255 && _scene.globalmouseTileDownY + y < 255)
                        {
                            sX = ((mouseTileX + x) / 32);
                            sY = ((mouseTileY + y) / 32);
                            mapId = (sY * 8) + sX + _scene.ow.WorldOffset;

                            if (mapId > 63 + _scene.ow.WorldOffset)
                            {
                                break;
                            }

                            if (mapId <= 159)
                            {
                                _scene.ow.AllMaps[mapId].CopyTile8bpp16(x * 16, y * 16, _scene.SelectedTiles[i], _scene.temptilesgfxPtr, GFX.mapblockset16Bitmap.Pointer);
                            }
                        }

                        x++;
                        if (x >= _scene.selectedTileSizeX)
                        {
                            y++;
                            x = 0;
                        }
                    }

                    if (mapId > 63 + _scene.ow.WorldOffset)
                    {
                        return;
                    }

                    if (mapId <= 159)
                    {
                        _scene.tilesgfxBitmap.Palette = _scene.ow.AllMaps[mapId].GFXBitmap.Palette;
                    }

                    //scene.Invalidate(new Rectangle((scene.owForm.splitContainer1.Panel2.HorizontalScroll.Value), (scene.owForm.splitContainer1.Panel2.VerticalScroll.Value), (scene.owForm.splitContainer1.Panel2.Width), (scene.owForm.splitContainer1.Panel2.Height)));
                    //scene.Invalidate(new Rectangle(scene.mainForm.panel5.HorizontalScroll.Value, scene.mainForm.panel5.VerticalScroll.Value, scene.mainForm.panel5.Width, scene.mainForm.panel5.Height));
                    //this.Refresh();
                    //this.Invalidate(new Rectangle((mouseTileX * 16)-16, (mouseTileY * 16)-16, (selectedTileSizeX * 16)+32, (y * 16)+32));
                }
            }
        }
    }
}
