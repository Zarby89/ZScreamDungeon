using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Lidgren.Network;
using ZeldaFullEditor.Gui.ExtraForms;
using ZeldaFullEditor.Properties;
using static ZeldaFullEditor.OverworldMap;

namespace ZeldaFullEditor.Gui
{
    public partial class OverworldEditor : UserControl
    {
        public Overworld overworld;
        public SceneOW scene;
        public bool propertiesChangedFromForm = false;
        public DungeonMain mainForm;
        public Bitmap tmpPreviewBitmap = new Bitmap(256, 256);
        public Bitmap scratchPadBitmap = new Bitmap(256, 3600);
        public ushort[,] scratchPadTiles = new ushort[16, 225];

        public int gridDisplay = 0;
        private bool mouse_down = false;

        private bool selecting = false;
        private int globalmouseTileDownX = 0;
        private int globalmouseTileDownY = 0;
        private int mouseX_Real = 0;
        private int mouseY_Real = 0;
        private int lastTileHoverX = 0;
        private int lastTileHoverY = 0;

        private byte palSelected = 0;
        private int tile8selected = 0;

        private readonly ColorDialog cd = new ColorDialog();

        public static bool UseAreaSpecificBgColor = true;
        public static bool scratchPadGrid = false;
        public bool showUnusedTile16 = false;
        public bool showUsedTile32 = false;

        bool fromForm = false;

        Pen selectionPen = new Pen(Color.LimeGreen, 2);
        Brush unusedTile = new SolidBrush(Color.FromArgb(80, 255, 0, 0));
        Brush highlightedTile = new SolidBrush(Color.FromArgb(80, 150, 0, 210));

        public OverworldEditor()
        {
            InitializeComponent();
        }

        public void InitOpen(DungeonMain mainForm)
        {
            overworld = new Overworld();
            scene = new SceneOW(this, overworld, mainForm);
            scene.Location = Constants.Point_0_0;
            scene.Size = Constants.Size4096x4096;
            splitContainer1.Panel2.Controls.Clear();
            splitContainer1.Panel2.Controls.Add(scene);
            this.mainForm = mainForm;
            scene.CreateScene();
            scene.initialized = true;
            scene.Refresh();
            penModeButton.Tag = ObjectMode.Tile;
            fillModeButton.Tag = ObjectMode.FillTile;
            entranceModeButton.Tag = ObjectMode.Entrances;
            exitModeButton.Tag = ObjectMode.Exits;
            itemModeButton.Tag = ObjectMode.Itemmode;
            spriteModeButton.Tag = ObjectMode.Spritemode;
            transportModeButton.Tag = ObjectMode.Flute;
            overlayButton.Tag = ObjectMode.Overlay;
            gravestoneButton.Tag = ObjectMode.Gravestone;
            noteMode.Tag = ObjectMode.Notemode;
            overlayAnimationButton.Tag = ObjectMode.OverlayAnimation;
            stateCombobox.SelectedIndex = 1;
            scratchPicturebox.Image = scratchPadBitmap;

            music1Box.Items.AddRange(Constants.musicNamesOW);
            music2Box.Items.AddRange(Constants.musicNamesOW);
            music3Box.Items.AddRange(Constants.musicNamesOW);
            music4Box.Items.AddRange(Constants.musicNamesOW);

            ambient1Box.Items.AddRange(Constants.ambientNamesOW);
            ambient2Box.Items.AddRange(Constants.ambientNamesOW);
            ambient3Box.Items.AddRange(Constants.ambientNamesOW);
            ambient4Box.Items.AddRange(Constants.ambientNamesOW);

            for (int i = 0; i < overworld.AllEntrances.Length; i++)
            {
                string tname = "OW[" + i.ToString("X2") + "] -> UW";
                if (overworld.AllEntrances[i].Deleted)
                {
                    tname = "OW[" + i.ToString("X2") + "] DELETED";
                    owentrancesListbox.Items.Add(tname);

                    continue;
                }

                foreach (DataRoom dataRoom in ROMStructure.dungeonsRoomList)
                {
                    if (dataRoom.ID == DungeonsData.Entrances[overworld.AllEntrances[i].EntranceID].Room)
                    {
                        tname += "[" + overworld.AllEntrances[i].EntranceID.ToString("X2") + "]" + dataRoom.Name;

                        break;
                    }
                }

                owentrancesListbox.Items.Add(tname);
            }

            for (int i = 0; i < overworld.AllExits.Length; i++)
            {
                string tname = "0x" + i.ToString("X2") + ": Area 0x" + overworld.AllExits[i].MapID.ToString("X2") + " Room 0x" + overworld.AllExits[i].RoomID.ToString("X4");
                
                if (overworld.AllExits[i].PlayerX == 0xFFFF)
                {
                    tname += " DELETED";
                }
                else if (overworld.AllExits[i].RoomID == 0x0180 || overworld.AllExits[i].RoomID == 0x0181 || overworld.AllExits[i].RoomID == 0x0182)
                {
                    tname += " SW Exit";
                }
                else if (overworld.AllExits[i].RoomID >= 0x0140)
                {
                    tname += " Ending Cutscene";
                }

                overworldexitsListbox.Items.Add(tname);
            }

            owentrancesListbox.SelectedIndex = 0;
            overworldexitsListbox.SelectedIndex = 0;

            //setTilesGfx();
            bool fromFile = false;
            byte[] file = new byte[(225 * 16) * 2];

            if (File.Exists("ScratchPad.dat"))
            {
                using (FileStream fs = new FileStream("ScratchPad.dat", FileMode.Open, FileAccess.Read))
                {
                    fs.Read(file, 0, (int)fs.Length);
                    fs.Close();
                    fromFile = true;
                }
            }

            int t = 0;
            for (ushort x = 0; x < 225; x++)
            {
                for (ushort y = 0; y < 16; y++, t += 2)
                {
                    scratchPadTiles[y, x] = fromFile ? (ushort)((file[t] << 8) + file[t + 1]) : (ushort)0;
                }
            }

            GFX.editort16Bitmap.Palette = scene.ow.AllMaps[scene.selectedMap].GFXBitmap.Palette;
            UpdateTiles();
            pictureBox1.Refresh();
        }

        public void saveScratchPad()
        {
            byte[] file = new byte[(225 * 16) * 2];

            int t = 0;
            for (ushort x = 0; x < 225; x++)
            {
                for (ushort y = 0; y < 16; y++)
                {
                    file[t++] = (byte)((scratchPadTiles[y, x] >> 8) & 0xFF);
                    file[t++] = (byte)(scratchPadTiles[y, x] & 0xFF);
                }
            }

            using (FileStream fs = new FileStream("ScratchPad.dat", FileMode.OpenOrCreate, FileAccess.Write))
            {
                fs.Write(file, 0, (int)fs.Length);
                fs.Close();
            }
        }

        /// <summary>
        ///     Updates GUI texts and states of the overworld properites.
        /// </summary>
        /// <param name="map"> The current overworld map. </param>
        /// <param name="gamestate"> The game state. </param>
        public void UpdateGUIProperties(OverworldMap map, int gamestate = 0)
        {
            propertiesChangedFromForm = true;
            OWProperty_BGGFX.HexValue = map.GFX;
            OWProperty_AuxPalette.HexValue = map.AuxPalette;
            OWProperty_SPRGFX.HexValue = map.SpriteGFX[gamestate];
            OWProperty_SPRPalette.HexValue = map.SpritePalette[gamestate];
            OWProperty_TileGFX0.HexValue = map.TileGFX0;
            OWProperty_TileGFX1.HexValue = map.TileGFX1;
            OWProperty_TileGFX2.HexValue = map.TileGFX2;
            OWProperty_TileGFX3.HexValue = map.TileGFX3;
            OWProperty_TileGFX4.HexValue = map.TileGFX4;
            OWProperty_TileGFX5.HexValue = map.TileGFX5;
            OWProperty_TileGFX6.HexValue = map.TileGFX6;
            OWProperty_TileGFX7.HexValue = map.TileGFX7;
            OWProperty_AniGFX.HexValue = map.AnimatedGFX;
            OWProperty_MainPalette.HexValue = map.MainPalette;
            OWProperty_SubscreenOverlay.HexValue = map.SubscreenOverlay;

            AreaSizeComboBox.SelectedIndex = (int)map.Size;
            leftmosaicCheckbox.Checked = map.Mosaic.Left;
            rightmosaicCheckbox.Checked = map.Mosaic.Right;
            topmosaicCheckbox.Checked = map.Mosaic.Up;
            bottommosaicCheckbox.Checked = map.Mosaic.Down;
            propertiesChangedFromForm = false;

            fromForm = true;
            music1Box.SelectedIndex = scene.ow.AllMaps[scene.selectedMapParent].Music[0] & 0x0F;
            music2Box.SelectedIndex = scene.ow.AllMaps[scene.selectedMapParent].Music[1] & 0x0F;
            music3Box.SelectedIndex = scene.ow.AllMaps[scene.selectedMapParent].Music[2] & 0x0F;
            music4Box.SelectedIndex = scene.ow.AllMaps[scene.selectedMapParent].Music[3] & 0x0F;

            ambient1Box.SelectedIndex = ((scene.ow.AllMaps[scene.selectedMapParent].Music[0] & 0xF0) >> 4);
            ambient2Box.SelectedIndex = ((scene.ow.AllMaps[scene.selectedMapParent].Music[1] & 0xF0) >> 4);
            ambient3Box.SelectedIndex = ((scene.ow.AllMaps[scene.selectedMapParent].Music[2] & 0xF0) >> 4);
            ambient4Box.SelectedIndex = ((scene.ow.AllMaps[scene.selectedMapParent].Music[3] & 0xF0) >> 4);
            fromForm = false;

            if (scene.selectedMap >= 0x40)
            {
                music2Box.Enabled = false;
                music3Box.Enabled = false;
                music4Box.Enabled = false;
                ambient2Box.Enabled = false;
                ambient3Box.Enabled = false;
                ambient4Box.Enabled = false;
            }
            else
            {
                music2Box.Enabled = true;
                music3Box.Enabled = true;
                music4Box.Enabled = true;
                ambient2Box.Enabled = true;
                ambient3Box.Enabled = true;
                ambient4Box.Enabled = true;
            }
        }

        private void ModeButton_Click(object? sender, EventArgs e)
        {
            for (int i = 0; i < owToolStrip.Items.Count; i++) // Uncheck all the other modes.
            {
                if (owToolStrip.Items[i] is ToolStripButton tt)
                {
                    tt.Checked = false;
                }
            }

            (sender as ToolStripButton).Checked = true;
            scene.selectedMode = (ObjectMode)(sender as ToolStripButton).Tag;
        }

        private void stateCombobox_SelectedIndexChanged(object? sender, EventArgs e)
        {
            overworld.GameState = (byte)stateCombobox.SelectedIndex;
        }

        private void saveButton_Click(object? sender, EventArgs e)
        {
            mainForm.SaveToolStripMenuItem_Click(sender, e);
        }

        private void OverworldPropertyTextbox_TextChanged(object? sender, EventArgs e)
        {
            if (!propertiesChangedFromForm)
            {
                OverworldMap mapParent = scene.ow.AllMaps[scene.ow.AllMaps[scene.selectedMap].ParentID];
                UpdateMapProperties(mapParent);
                SendMapProperties(mapParent);
                if (ispalPreview)
                {
                    OWProperty_MainPalette_MouseEnter(sender, null);

                    return;
                }

                if (sender == OWProperty_SPRGFX)
                {
                    OWProperty_SPRGFX_MouseEnter(sender, null);
                }
                else
                {
                    OWProperty_TileGFX0_MouseEnter(sender, null);
                }
            }
        }

        /// <summary>
        ///     Updates the map's properties based on the values on the overworld GUI.
        /// </summary>
        /// <param name="mapParent"> The map parent. </param>
        public void UpdateMapProperties(OverworldMap mapParent)
        {
            if (scene.ow.AllMaps[scene.selectedMap].ParentID == 255)
            {
                mapParent = scene.ow.AllMaps[scene.selectedMap];
            }

            mapParent.AuxPalette = (byte)OWProperty_AuxPalette.HexValue;
            mapParent.GFX = (byte)OWProperty_BGGFX.HexValue;
            mapParent.MessageID = (short)OWProperty_MessageID.HexValue;

            if (mapParent.Index >= 0x40)
            {
                mapParent.SpriteGFX[0] = (byte)OWProperty_SPRGFX.HexValue;
                mapParent.SpritePalette[0] = (byte)OWProperty_SPRPalette.HexValue;
            }
            else
            {
                scene.ow.AllMaps[mapParent.Index].SpriteGFX[scene.ow.GameState] = (byte)OWProperty_SPRGFX.HexValue;
                mapParent.SpritePalette[scene.ow.GameState] = (byte)OWProperty_SPRPalette.HexValue;
            }

            mapParent.MainPalette = (byte)OWProperty_MainPalette.HexValue;

            mapParent.TileGFX0 = (byte)OWProperty_TileGFX0.HexValue;
            mapParent.TileGFX1 = (byte)OWProperty_TileGFX1.HexValue;
            mapParent.TileGFX2 = (byte)OWProperty_TileGFX2.HexValue;
            mapParent.TileGFX3 = (byte)OWProperty_TileGFX3.HexValue;
            mapParent.TileGFX4 = (byte)OWProperty_TileGFX4.HexValue;
            mapParent.TileGFX5 = (byte)OWProperty_TileGFX5.HexValue;
            mapParent.TileGFX6 = (byte)OWProperty_TileGFX6.HexValue;
            mapParent.TileGFX7 = (byte)OWProperty_TileGFX7.HexValue;
            mapParent.AnimatedGFX = (byte)OWProperty_AniGFX.HexValue;

            mapParent.SubscreenOverlay = (ushort)OWProperty_SubscreenOverlay.HexValue;

            mapParent.BuildMap();

            if (mapParent.Size == ScreenSize.Wide || mapParent.Size == ScreenSize.Large)
            {
                scene.ow.AllMaps[mapParent.Index + 1].GFX = mapParent.GFX;
                scene.ow.AllMaps[mapParent.Index + 1].TileGFX0 = mapParent.TileGFX0;
                scene.ow.AllMaps[mapParent.Index + 1].TileGFX1 = mapParent.TileGFX1;
                scene.ow.AllMaps[mapParent.Index + 1].TileGFX2 = mapParent.TileGFX2;
                scene.ow.AllMaps[mapParent.Index + 1].TileGFX3 = mapParent.TileGFX3;
                scene.ow.AllMaps[mapParent.Index + 1].TileGFX4 = mapParent.TileGFX4;
                scene.ow.AllMaps[mapParent.Index + 1].TileGFX5 = mapParent.TileGFX5;
                scene.ow.AllMaps[mapParent.Index + 1].TileGFX6 = mapParent.TileGFX6;
                scene.ow.AllMaps[mapParent.Index + 1].TileGFX7 = mapParent.TileGFX7;
                scene.ow.AllMaps[mapParent.Index + 1].AnimatedGFX = mapParent.AnimatedGFX;
                scene.ow.AllMaps[mapParent.Index + 1].SubscreenOverlay = mapParent.SubscreenOverlay;
                scene.ow.AllMaps[mapParent.Index + 1].SpriteGFX = mapParent.SpriteGFX;
                scene.ow.AllMaps[mapParent.Index + 1].AuxPalette = mapParent.AuxPalette;
                scene.ow.AllMaps[mapParent.Index + 1].SpritePalette = mapParent.SpritePalette;

                scene.ow.AllMaps[mapParent.Index + 1].BuildMap();
            }

            if (mapParent.Size == ScreenSize.Tall || mapParent.Size == ScreenSize.Large)
            {
                scene.ow.AllMaps[mapParent.Index + 8].GFX = mapParent.GFX;
                scene.ow.AllMaps[mapParent.Index + 8].TileGFX0 = mapParent.TileGFX0;
                scene.ow.AllMaps[mapParent.Index + 8].TileGFX1 = mapParent.TileGFX1;
                scene.ow.AllMaps[mapParent.Index + 8].TileGFX2 = mapParent.TileGFX2;
                scene.ow.AllMaps[mapParent.Index + 8].TileGFX3 = mapParent.TileGFX3;
                scene.ow.AllMaps[mapParent.Index + 8].TileGFX4 = mapParent.TileGFX4;
                scene.ow.AllMaps[mapParent.Index + 8].TileGFX5 = mapParent.TileGFX5;
                scene.ow.AllMaps[mapParent.Index + 8].TileGFX6 = mapParent.TileGFX6;
                scene.ow.AllMaps[mapParent.Index + 8].TileGFX7 = mapParent.TileGFX7;
                scene.ow.AllMaps[mapParent.Index + 8].AnimatedGFX = mapParent.AnimatedGFX;
                scene.ow.AllMaps[mapParent.Index + 8].SubscreenOverlay = mapParent.SubscreenOverlay;
                scene.ow.AllMaps[mapParent.Index + 8].SpriteGFX = mapParent.SpriteGFX;
                scene.ow.AllMaps[mapParent.Index + 8].AuxPalette = mapParent.AuxPalette;
                scene.ow.AllMaps[mapParent.Index + 8].SpritePalette = mapParent.SpritePalette;

                scene.ow.AllMaps[mapParent.Index + 8].BuildMap();
            }

            if (mapParent.Size == ScreenSize.Large)
            {
                scene.ow.AllMaps[mapParent.Index + 9].GFX = mapParent.GFX;
                scene.ow.AllMaps[mapParent.Index + 9].TileGFX0 = mapParent.TileGFX0;
                scene.ow.AllMaps[mapParent.Index + 9].TileGFX1 = mapParent.TileGFX1;
                scene.ow.AllMaps[mapParent.Index + 9].TileGFX2 = mapParent.TileGFX2;
                scene.ow.AllMaps[mapParent.Index + 9].TileGFX3 = mapParent.TileGFX3;
                scene.ow.AllMaps[mapParent.Index + 9].TileGFX4 = mapParent.TileGFX4;
                scene.ow.AllMaps[mapParent.Index + 9].TileGFX5 = mapParent.TileGFX5;
                scene.ow.AllMaps[mapParent.Index + 9].TileGFX6 = mapParent.TileGFX6;
                scene.ow.AllMaps[mapParent.Index + 9].TileGFX7 = mapParent.TileGFX7;
                scene.ow.AllMaps[mapParent.Index + 9].AnimatedGFX = mapParent.AnimatedGFX;
                scene.ow.AllMaps[mapParent.Index + 9].SubscreenOverlay = mapParent.SubscreenOverlay;
                scene.ow.AllMaps[mapParent.Index + 9].SpriteGFX = mapParent.SpriteGFX;
                scene.ow.AllMaps[mapParent.Index + 9].AuxPalette = mapParent.AuxPalette;
                scene.ow.AllMaps[mapParent.Index + 9].SpritePalette = mapParent.SpritePalette;

                scene.ow.AllMaps[mapParent.Index + 9].BuildMap();
            }

            // scene.updateMapGfx();
            scene.Invalidate();
            // scene.Refresh();
        }

        private void tilePictureBox_Paint(object? sender, PaintEventArgs e)
        {
            if (GFX.mapblockset16Bitmap == null)
            {
                return;
            }

            e.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
            e.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
            e.Graphics.CompositingMode = CompositingMode.SourceCopy; // why was it over that's much slower than copy
            e.Graphics.DrawImage(
                GFX.mapblockset16Bitmap,
                new Rectangle(0, 0, 256, 16384),
                new Rectangle(0, 0, 128, 8192),
                GraphicsUnit.Pixel);

            if (scene.selectedTile.Length > 0)
            {
                int x = (scene.selectedTile[0] % 8) * 32;
                int y = (scene.selectedTile[0] / 8) * 32;

                e.Graphics.DrawRectangle(selectionPen, new Rectangle(x, y, 32, 32));
                //selectedTileLabel.Text = $"Selected tile: {scene.selectedTile[0]:X4}"; // do not put set label in paint wtf
            }

            if (showUnusedTile16)
            {
                e.Graphics.CompositingMode = CompositingMode.SourceOver; // why was it over that's much slower than copy
                for (int i = 0; i < 4096; i++)
                {
                    if (!overworld.usedTiles16[i])
                    {
                        e.Graphics.FillRectangle(unusedTile, new Rectangle((i % 8) * 32, (i / 8) * 32, 32, 32));
                    }
                }
            }

            if (highlightedTile16)
            {
                e.Graphics.CompositingMode = CompositingMode.SourceOver;
                e.Graphics.FillRectangle(highlightedTile, new Rectangle((scene.selectedTile[0] % 8) * 32, (scene.selectedTile[0] / 8) * 32, 32, 32));
            }

            //e.Graphics.FillRectangle(Brushes.Black, new RectangleF(128, 3408, 128, 688));
        }

        public void AdjustTile16BoxScrollBar()
        {
            int y = (scene.selectedTile[0] / 8) * 32;

            if (y + tile16Tab.Size.Height > tilePictureBox.Size.Height)
            {
                y = tilePictureBox.Size.Height - tile16Tab.Size.Height;
            }

            // TODO: Fix this garbage, it doesn't update all of the time for some reason but works better without the if. -Jared_Brian_
            //if (y < tabPage1.VerticalScroll.Value || y > tabPage1.VerticalScroll.Value + tabPage1.Size.Height)
            //{
            tile16Tab.VerticalScroll.Value = y;
            tilePictureBox.Refresh();
            tile16Tab.Update();
            tile16Tab.Refresh();
            //}
        }

        public bool highlightedTile16 = false;

        private void tilePictureBox_MouseDown(object? sender, MouseEventArgs e)
        {
            scene.selectedTileSizeX = 1;
            scene.selectedTile = new ushort[1] { (ushort)((e.X / 32) + ((e.Y / 32) * 8)) };
            if (scene.selectedMode == ObjectMode.Tile || scene.selectedMode == ObjectMode.FillTile)
            {
                objectGroupbox.Text = "Selected Tile: " + scene.selectedTile[0].ToString("X4") + "   Selected Map " + scene.ow.AllMaps[scene.selectedMap].ParentID.ToString("X2");
                SelectedObjectID.Text = scene.selectedTile[0].ToString("X4");
            }

            if (e.Button == MouseButtons.Right)
            {
                highlightedTile16 = true;

                scene.Refresh();
            }

            tilePictureBox.Refresh();
        }

        private void tilePictureBox_MouseUp(object? sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right)
            {
                highlightedTile16 = false;

                scene.Refresh();
            }

            tilePictureBox.Refresh();
        }

        /// <summary>
        /// Called when the LW button on the overworld editor form is clicked.
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void lwButton_Click(object? sender, EventArgs e)
        {
            SelectMapOffset(0);
        }

        /// <summary>
        /// Called when the DW button on the overworld editor form is clicked.
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void dwButton_Click(object? sender, EventArgs e)
        {
            SelectMapOffset(0x40);
        }

        /// <summary>
        /// Called when the SW button on the overworld editor form is clicked.
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void spButton_Click(object? sender, EventArgs e)
        {
            SelectMapOffset(0x80);
        }

        private void SelectMapOffset(int o)
        {
            scene.selectedMap = o;
            scene.selectedMapParent = scene.ow.AllMaps[o].ParentID;
            scene.ow.WorldOffset = o;
            scene.updateMapGfx();

            scene.Refresh();
        }

        private void runtestButton_Click(object? sender, EventArgs e)
        {
            mainForm.runtestButton_Click(sender, e);
        }

        private void tilePictureBox_DoubleClick(object? sender, EventArgs e)
        {
            Tile16Editor ted = new Tile16Editor(scene);

            if (ted.ShowDialog() == DialogResult.OK)
            {
                new Thread(() =>
                {
                    Thread.CurrentThread.IsBackground = true;
                    for (int i = 0; i < 159; i++)
                    {
                        if (scene.ow.AllMaps[i].NeedRefresh)
                        {
                            scene.ow.AllMaps[i].BuildMap();
                            scene.ow.AllMaps[i].NeedRefresh = false;
                        }
                    }
                }).Start();
            }
        }

        private void undoButton_Click(object? sender, EventArgs e)
        {
            scene.mainForm.undoButton_Click(sender, e);
        }

        private void redoButton_Click(object? sender, EventArgs e)
        {
            scene.mainForm.redoButton_Click(sender, e);
        }

        private void refreshToolStrip_Click(object? sender, EventArgs e)
        {
            new Thread(() =>
            {
                Thread.CurrentThread.IsBackground = true;
                for (int i = 0; i < 159; i++)
                {
                    if (mainForm.overworldEditor.scene.ow.AllMaps[i].NeedRefresh)
                    {
                        mainForm.overworldEditor.scene.ow.AllMaps[i].BuildMap();
                        mainForm.overworldEditor.scene.ow.AllMaps[i].NeedRefresh = false;
                    }
                }
            }).Start();
        }

        private void musicButton_Click(object? sender, EventArgs e)
        {
            var owmf = new OWMusicForm();
            owmf.mapIndex = (byte)scene.selectedMapParent;
            owmf.musics[0] = scene.ow.AllMaps[scene.selectedMapParent].Music[0];
            owmf.musics[1] = scene.ow.AllMaps[scene.selectedMapParent].Music[1];
            owmf.musics[2] = scene.ow.AllMaps[scene.selectedMapParent].Music[2];
            owmf.musics[3] = scene.ow.AllMaps[scene.selectedMapParent].Music[3];

            if (owmf.ShowDialog() == DialogResult.OK)
            {
                scene.ow.AllMaps[scene.selectedMapParent].Music[0] = owmf.musics[0];
                scene.ow.AllMaps[scene.selectedMapParent].Music[1] = owmf.musics[1];
                scene.ow.AllMaps[scene.selectedMapParent].Music[2] = owmf.musics[2];
                scene.ow.AllMaps[scene.selectedMapParent].Music[3] = owmf.musics[3];
            }
        }

        private void button1_Click(object? sender, EventArgs e)
        {
            mainForm.textEditor.SelectMessageID(OWProperty_MessageID.HexValue);

            mainForm.editorsTabControl.SelectTab(3);
            mainForm.textEditor.Refresh();
        }

        private void previewTextPicturebox_Paint(object? sender, PaintEventArgs e)
        {
            e.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
            ColorPalette colorPalette = GFX.currentfontgfx16Bitmap.Palette;
            int defaultColor = 6;

            for (int i = 0; i < 4; i++)
            {
                if (i == 0)
                {
                    colorPalette.Entries[i] = Color.Transparent;
                }
                else
                {
                    colorPalette.Entries[i] = GFX.roomBg1Bitmap.Palette.Entries[(defaultColor * 4) + i];
                }
            }

            GFX.currentfontgfx16Bitmap.Palette = colorPalette;

            // TODO: Make new brushes.
            e.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
            e.Graphics.DrawImage(GFX.currentfontgfx16Bitmap, Constants.Rect_0_0_340_102, Constants.Rect_0_0_170_51, GraphicsUnit.Pixel);
            e.Graphics.FillRectangle(Constants.HalfRed, Constants.Rect_336_0_4_102);
        }

        private void textidTextbox_Click(object? sender, EventArgs e)
        {
            mainForm.textEditor.SelectMessageID(OWProperty_MessageID.HexValue);
            mainForm.textEditor.Refresh();
            previewTextPicturebox.Size = Constants.Size340x102;
            previewTextPicturebox.Visible = true;
            previewTextPicturebox.Refresh();
        }

        private void textidTextbox_Leave(object? sender, EventArgs e)
        {
            previewTextPicturebox.Visible = false;
        }

        private void scratchPicturebox_MouseDown(object? sender, MouseEventArgs e)
        {
            globalmouseTileDownX = e.X / 16;
            globalmouseTileDownY = e.Y / 16;

            if (scene.needRedraw)
            {
                scene.needRedraw = false;
                return;
            }

            mouse_down = true;

            if (e.Button == MouseButtons.Left)
            {
                if (scene.selectedTile.Length >= 1)
                {
                    int y = 0;
                    int x = 0;
                    //ushort[] undotiles = new ushort[scene.selectedTile.Length];

                    for (int i = 0; i < scene.selectedTile.Length; i++)
                    {
                        if (globalmouseTileDownX + x <= 15)
                        {
                            scratchPadTiles[globalmouseTileDownX + x, globalmouseTileDownY + y] = scene.selectedTile[i];
                        }

                        x++;

                        if (x >= scene.selectedTileSizeX)
                        {
                            y++;
                            x = 0;
                        }
                    }
                }
                else
                {
                    scratchPadTiles[globalmouseTileDownX, globalmouseTileDownY] = scene.selectedTile[0];
                }
            }
            else if (e.Button == MouseButtons.Right)
            {
                selecting = true;
            }

            BuildScratchTilesGfx();
            scratchPicturebox.Refresh();
        }

        private void scratchPicturebox_MouseUp(object? sender, MouseEventArgs e)
        {
            if (mouse_down)
            {
                int tileX = e.X / 16;
                int tileY = e.Y / 16;

                if (e.Button == MouseButtons.Right)
                {
                    if (tileX == globalmouseTileDownX && tileY == globalmouseTileDownY)
                    {
                        scene.selectedTile = new ushort[1] { scratchPadTiles[globalmouseTileDownX, globalmouseTileDownY] };
                        scene.selectedTileSizeX = 1;
                    }
                    else
                    {
                        bool reverseX = false;
                        bool reverseY = false;
                        int sizeX = (tileX - globalmouseTileDownX) + 1;
                        int sizeY = (tileY - globalmouseTileDownY) + 1;

                        if (tileX < globalmouseTileDownX)
                        {
                            sizeX = (globalmouseTileDownX - tileX) + 1;
                            reverseX = true;
                        }

                        if (tileY < globalmouseTileDownY)
                        {
                            sizeY = (globalmouseTileDownY - tileY) + 1;
                            reverseY = true;
                        }

                        int pX = reverseX ? tileX : globalmouseTileDownX;
                        int pY = reverseY ? tileY : globalmouseTileDownY;

                        if (pX < 0)
                        {
                            pX = 0;
                        }

                        if (pY < 0)
                        {
                            pY = 0;
                        }

                        int rows = scratchPadTiles.GetLength(0);
                        int columns = scratchPadTiles.GetLength(1);
                        if (sizeX + pX >= rows)
                        {
                            sizeX = rows - pX;
                        }

                        if (sizeY + pY >= columns)
                        {
                            sizeY = columns - pY;
                        }

                        scene.selectedTileSizeX = sizeX;
                        scene.selectedTile = new ushort[sizeX * sizeY];

                        for (int y = 0; y < sizeY; y++)
                        {
                            for (int x = 0; x < sizeX; x++)
                            {
                                scene.selectedTile[x + (y * sizeX)] = scratchPadTiles[pX + x, pY + y];
                            }
                        }
                    }
                }
            }

            selecting = false;
            mouse_down = false;
            scratchPicturebox.Refresh();
        }

        private void scratchPicturebox_MouseMove(object? sender, MouseEventArgs e)
        {
            if (scene.initialized)
            {
                mouseX_Real = e.X;
                mouseY_Real = e.Y;
                int mouseTileX = e.X / 16;
                int mouseTileY = e.Y / 16;

                if (lastTileHoverX != mouseTileX || lastTileHoverY != mouseTileY)
                {
                    if (mouse_down)
                    {
                        if (e.Button == MouseButtons.Left)
                        {
                            int tileX = e.X / 16;
                            int tileY = e.Y / 16;
                            if (tileX <= 0)
                            {
                                tileX = 0;
                            }

                            if (tileY <= 0)
                            {
                                tileY = 0;
                            }

                            if (tileX > 16)
                            {
                                tileX = 16;
                            }

                            if (tileY > 225)
                            {
                                tileY = 225;
                            }

                            globalmouseTileDownX = tileX;
                            globalmouseTileDownY = tileY;

                            if (scene.selectedTile.Length >= 1)
                            {
                                int y = 0;
                                int x = 0;
                                for (int i = 0; i < scene.selectedTile.Length; i++)
                                {
                                    if (globalmouseTileDownX + x < 16 && globalmouseTileDownY + y < 225)
                                    {
                                        scratchPadTiles[globalmouseTileDownX + x, globalmouseTileDownY + y] = scene.selectedTile[i];
                                    }

                                    x++;

                                    if (x >= scene.selectedTileSizeX)
                                    {
                                        y++;
                                        x = 0;
                                    }
                                }
                            }
                        }

                        BuildScratchTilesGfx();
                    }

                    scratchPicturebox.Refresh();
                    lastTileHoverX = mouseTileX;
                    lastTileHoverY = mouseTileY;
                }
            }
        }

        private void scratchPicturebox_Paint(object? sender, PaintEventArgs e)
        {
            if (GFX.mapblockset16Bitmap == null)
            {
                return;
            }

            // USE mapblockset16 to draw tiles on this !! :GRIMACING:
            //public static IntPtr mapblockset16 = Marshal.AllocHGlobal(1048576);
            //public static Bitmap mapblockset16Bitmap;
            //base.OnPaint(e);
            Graphics g = e.Graphics;
            ColorMatrix cm = new ColorMatrix();
            ImageAttributes ia = new ImageAttributes();
            cm.Matrix33 = 0.50f;
            cm.Matrix22 = 2f;
            ia.SetColorMatrix(cm);
            g.CompositingMode = CompositingMode.SourceCopy;
            g.CompositingQuality = CompositingQuality.HighSpeed;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;

            g.DrawImage(GFX.scratchblockset16Bitmap, 0, 0);

            // DRAW ALL THE TILES 16x225
            g.CompositingMode = CompositingMode.SourceOver;

            if (scratchPadGrid)
            {
                int gridsizeX = 256;
                int gridsizeY = 3600;

                for (int gx = 0; gx < (gridsizeX / 32); gx++)
                {
                    g.DrawLine(
                        Constants.ThirdWhitePen1,
                        new Point(gx * 32, 0),
                        new Point(gx * 32, gridsizeY));
                }

                for (int gy = 0; gy < ((gridsizeY / 32) + 1); gy++)
                {
                    g.DrawLine(
                        Constants.ThirdWhitePen1,
                        new Point(0, gy * 32),
                        new Point(gridsizeX, gy * 32));
                }
            }

            if (selecting)
            {
                g.DrawRectangle(Pens.White, new Rectangle((globalmouseTileDownX * 16), (globalmouseTileDownY * 16), (((mouseX_Real / 16) - globalmouseTileDownX) * 16) + 16, (((mouseY_Real / 16) - globalmouseTileDownY) * 16) + 16));
            }

            g.DrawImage(scene.tilesgfxBitmap, new Rectangle((mouseX_Real / 16) * 16, (mouseY_Real / 16) * 16, scene.selectedTileSizeX * 16, (scene.selectedTile.Length / scene.selectedTileSizeX) * 16), 0, 0, scene.selectedTileSizeX * 16, (scene.selectedTile.Length / scene.selectedTileSizeX) * 16, GraphicsUnit.Pixel, ia);

            g.DrawRectangle(Pens.LightGreen, new Rectangle((mouseX_Real / 16) * 16, (mouseY_Real / 16) * 16, scene.selectedTileSizeX * 16, (scene.selectedTile.Length / scene.selectedTileSizeX) * 16));

            g.DrawImage(scene.tilesgfxBitmap, new Rectangle((mouseX_Real / 16) * 16, (mouseY_Real / 16) * 16, scene.selectedTileSizeX * 16, (scene.selectedTile.Length / scene.selectedTileSizeX) * 16), 0, 0, scene.selectedTileSizeX * 16, (scene.selectedTile.Length / scene.selectedTileSizeX) * 16, GraphicsUnit.Pixel, ia);

            g.DrawRectangle(Pens.LightGreen, new Rectangle((mouseX_Real / 16) * 16, (mouseY_Real / 16) * 16, scene.selectedTileSizeX * 16, (scene.selectedTile.Length / scene.selectedTileSizeX) * 16));

            g.CompositingMode = CompositingMode.SourceCopy;
            //hideText = false;
        }

        public unsafe void BuildScratchTilesGfx()
        {
            GFX.scratchblockset16Bitmap.Palette = GFX.mapblockset16Bitmap.Palette;
            var gfx16Data = (byte*)GFX.mapblockset16.ToPointer(); // (byte*)allgfx8Ptr.ToPointer();
            var gfx16DataScratch = (byte*)GFX.scratchblockset16.ToPointer(); // (byte*)allgfx16Ptr.ToPointer();
            int ytile = 0;
            int xtile = 0;

            for (var i = 0; i < 3600; i++) // Number of tiles16 3748?
            {
                ushort srcTile = scratchPadTiles[xtile, ytile];
                // Console.WriteLine(srcTile);
                int srcTileY = srcTile / 8;
                int srcTileX = srcTile - (srcTileY * 8);
                int tPos = (xtile * 16) + (ytile * 4096);
                int srctPos = (srcTileX * 16) + (srcTileY * 2048);

                for (int y = 0; y < 16; y++)
                {
                    for (int x = 0; x < 16; x++)
                    {
                        gfx16DataScratch[tPos + (x + (y * 256))] = gfx16Data[srctPos + (x + (y * 128))];
                    }
                }

                xtile++;
                if (xtile >= 16)
                {
                    xtile = 0;
                    ytile++;
                }
            }
        }

        private void pictureBox1_Paint(object? sender, PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.None;
            e.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
            //e.Graphics.DrawImage(GFX.currentOWgfx16Bitmap,new Rectangle(0,0,512,1024), new Rectangle(0,0,256,512),GraphicsUnit.Pixel);

            e.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
            e.Graphics.CompositingQuality = CompositingQuality.HighSpeed;
            e.Graphics.DrawImage(GFX.editort16Bitmap, Constants.Rect_0_0_256_1024);

            int y = tile8selected / 16;
            int x = tile8selected - (y * 16);

            e.Graphics.DrawRectangle(Pens.GreenYellow, new Rectangle(x * 16, y * 16, 16, 16));
        }

        private void tabControl1_SelectedIndexChanged(object? sender, EventArgs e)
        {
            // TODO: Copy.
            if (tabControl1.SelectedTab.Name == "Tiles8")
            {
                /*
                int sx = 0;
                int sy = 0;
                int c = 0;

                int nx = 0;
                int ny = 0;
                for (int i = 0; i < 64; i++)
                {
                    for (int y = 0; y < 64; y += 2)
                    {
                        for (int x = 0; x < 64; x += 2)
                        {
                            //Console.WriteLine(overworld.tiles16[overworld.allmapsTilesLW[nx + (sx * 32), ny + (sy * 32)]].tile0.id);

                            overworld.tempTiles8_LW[x + (sx * 64), y + (sy * 64)] = overworld.tiles16[overworld.allmapsTilesLW[nx + (sx * 32), ny + (sy * 32)]].tile0;
                            overworld.tempTiles8_LW[x + (sx * 64) + 1, y + (sy * 64)] = overworld.tiles16[overworld.allmapsTilesLW[nx + (sx * 32), ny + (sy * 32)]].tile1;
                            overworld.tempTiles8_LW[x + (sx * 64), y + (sy * 64) + 1] = overworld.tiles16[overworld.allmapsTilesLW[nx + (sx * 32), ny + (sy * 32)]].tile2;
                            overworld.tempTiles8_LW[x + (sx * 64) + 1, y + (sy * 64) + 1] = overworld.tiles16[overworld.allmapsTilesLW[nx + (sx * 32), ny + (sy * 32)]].tile3;

                            overworld.tempTiles8_DW[x + (sx * 64), y + (sy * 64)] = overworld.tiles16[overworld.allmapsTilesDW[nx + (sx * 32), ny + (sy * 32)]].tile0;
                            overworld.tempTiles8_DW[x + (sx * 64) + 1, y + (sy * 64)] = overworld.tiles16[overworld.allmapsTilesDW[nx + (sx * 32), ny + (sy * 32)]].tile1;
                            overworld.tempTiles8_DW[x + (sx * 64), y + (sy * 64) + 1] = overworld.tiles16[overworld.allmapsTilesDW[nx + (sx * 32), ny + (sy * 32)]].tile2;
                            overworld.tempTiles8_DW[x + (sx * 64) + 1, y + (sy * 64) + 1] = overworld.tiles16[overworld.allmapsTilesDW[nx + (sx * 32), ny + (sy * 32)]].tile3;

                            if (i < 32)
                            {
                                overworld.tempTiles8_SP[x + (sx * 64), y + (sy * 64)] = overworld.tiles16[overworld.allmapsTilesSP[nx + (sx * 32), ny + (sy * 32)]].tile0;
                                overworld.tempTiles8_SP[x + (sx * 64) + 1, y + (sy * 64)] = overworld.tiles16[overworld.allmapsTilesSP[nx + (sx * 32), ny + (sy * 32)]].tile1;
                                overworld.tempTiles8_SP[x + (sx * 64), y + (sy * 64) + 1] = overworld.tiles16[overworld.allmapsTilesSP[nx + (sx * 32), ny + (sy * 32)]].tile2;
                                overworld.tempTiles8_SP[x + (sx * 64) + 1, y + (sy * 64) + 1] = overworld.tiles16[overworld.allmapsTilesSP[nx + (sx * 32), ny + (sy * 32)]].tile3;
                            }

                            nx++;
                        }

                        nx = 0;
                        ny++;
                    }

                    sx++;
                    if (sx >= 8)
                    {
                        sy++;
                        sx = 0;
                    }

                    c++;
                    if (c >= 64)
                    {
                        sx = 0;
                        sy = 0;
                        c = 0;
                    }

                    nx = 0;
                    ny = 0;
                }
                */
            }
            else
            {
                //overworld.createMap16Tilesmap();
                //Convert them back in tiles16
            }
        }

        public unsafe void updateSelectedTile16()
        {
            byte p = palSelected;
            tile8selected = 0;
            byte* destPtr = (byte*)GFX.editingtile16.ToPointer();
            byte* srcPtr = (byte*)GFX.currentOWgfx16Ptr.ToPointer();
            Tile16 t = overworld.Tile16List[scene.selectedTile[0]];

            for (var y = 0; y < 8; y++)
            {
                for (var x = 0; x < 4; x++)
                {
                    CopyTile(x, y, 0, 0, t.Tile0.id, p, destPtr, srcPtr, 16);
                }
            }

            for (var y = 0; y < 8; y++)
            {
                for (var x = 0; x < 4; x++)
                {
                    CopyTile(x, y, 8, 0, t.Tile1.id, p, destPtr, srcPtr, 16);
                }
            }

            for (var y = 0; y < 8; y++)
            {
                for (var x = 0; x < 4; x++)
                {
                    CopyTile(x, y, 0, 8, t.Tile2.id, p, destPtr, srcPtr, 16);
                }
            }

            for (var y = 0; y < 8; y++)
            {
                for (var x = 0; x < 4; x++)
                {
                    CopyTile(x, y, 8, 8, t.Tile3.id, p, destPtr, srcPtr, 16);
                }
            }

            // Bitmap b = new Bitmap(128, 512, 64, System.Drawing.Imaging.PixelFormat.Format4bppIndexed, GFX.currentOWgfx16Ptr);
            GFX.editort16Bitmap.Palette = scene.ow.AllMaps[scene.selectedMap].GFXBitmap.Palette;
        }

        public unsafe void UpdateTiles()
        {
            byte p = palSelected;

            tile8selected = 0;
            byte* destPtr = (byte*)GFX.editort16Ptr.ToPointer();
            byte* srcPtr = (byte*)GFX.currentOWgfx16Ptr.ToPointer();
            int xx = 0;
            int yy = 0;
            for (int i = 0; i < 1024; i++)
            {
                for (var y = 0; y < 8; y++)
                {
                    for (var x = 0; x < 4; x++)
                    {
                        CopyTile(x, y, xx, yy, i, p, destPtr, srcPtr);
                    }
                }

                xx += 8;
                if (xx >= 128)
                {
                    yy += 1024;
                    xx = 0;
                }
            }

            // Bitmap b = new Bitmap(128, 512, 64, System.Drawing.Imaging.PixelFormat.Format4bppIndexed, GFX.currentOWgfx16Ptr);
            GFX.editort16Bitmap.Palette = scene.ow.AllMaps[scene.selectedMap].GFXBitmap.Palette;
            pictureBox1.Refresh();
            palette8Box.Refresh();
        }

        private unsafe void CopyTile(int x, int y, int xx, int yy, TileInfo tile, int offset, byte* gfx16Pointer, byte* gfx8Pointer)
        {
            int mx = x;
            int my = y;
            byte r = 0;

            if (tile.H)
            {
                mx = 3 - x;
                r = 1;
            }

            if (tile.V)
            {
                my = 7 - y;
            }

            int tx = ((tile.id / 16) * 512) + ((tile.id - ((tile.id / 16) * 16)) * 4);
            int index = xx + yy + offset + (mx * 2) + (my * 16);
            int pixel = gfx8Pointer[tx + (y * 64) + x];

            gfx16Pointer[index + r ^ 1] = (byte)((pixel & 0x0F) + (tile.palette * 16));
            gfx16Pointer[index + r] = (byte)(((pixel >> 4) & 0x0F) + (tile.palette * 16));
        }

        private unsafe void CopyTile(int x, int y, int xx, int yy, int id, byte p, byte* gfx16Pointer, byte* gfx8Pointer, int destwidth = 128)
        {
            int mx = x;
            int my = y;
            byte r = 0;

            if (mirrorXCheckbox.Checked)
            {
                mx = 3 - x;
                r = 1;
            }

            if (mirrorYCheckbox.Checked)
            {
                my = 7 - y;
            }

            int tx = ((id / 16) * 512) + ((id - ((id / 16) * 16)) * 4);
            int index = xx + yy + (mx * 2) + (my * destwidth);
            int pixel = gfx8Pointer[tx + (y * 64) + x];

            gfx16Pointer[index + r ^ 1] = (byte)((pixel & 0x0F) + p * 16);
            gfx16Pointer[index + r] = (byte)(((pixel >> 4) & 0x0F) + p * 16);
        }

        private void mirrorXCheckbox_CheckedChanged(object? sender, EventArgs e)
        {
            UpdateTiles();
        }

        private void palette8Box_Paint(object? sender, PaintEventArgs e)
        {
            for (int i = 0; i < 128; i++)
            {
                Color c = scene.ow.AllMaps[scene.selectedMap].GFXBitmap.Palette.Entries[i];
                e.Graphics.FillRectangle(new SolidBrush(c), new Rectangle((i % 16) * 16, (i / 16) * 16, 16, 16));
            }

            e.Graphics.DrawRectangle(Pens.GreenYellow, new Rectangle(0, palSelected * 16, 256, 16));
        }

        private void palette8Box_MouseDown(object? sender, MouseEventArgs e)
        {
            palSelected = (byte)(e.Y / 16);
            UpdateTiles();
        }

        private void searchtilesButton_Click(object? sender, EventArgs e)
        {
            Dictionary<ushort, ushort> alltilesIndexed = new Dictionary<ushort, ushort>();
            int sx = 0;
            int sy = 0;

            for (ushort i = 0; i < 3752; i++)
            {
                alltilesIndexed.Add(i, 0);
            }

            for (int i = 0; i < 64; i++)
            {
                for (int y = 0; y < 32; y += 1)
                {
                    for (int x = 0; x < 32; x += 1)
                    {
                        ushort LWTile = overworld.AllMapTile32LW[x + (sx * 32), y + (sy * 32)];
                        alltilesIndexed[LWTile]++;
                        ushort DWTile = overworld.AllMapTile32DW[x + (sx * 32), y + (sy * 32)];
                        alltilesIndexed[DWTile]++;

                        if (i < 32)
                        {
                            alltilesIndexed[overworld.AllMapTile32SW[x + (sx * 32), y + (sy * 32)]]++;
                        }
                    }
                }

                foreach (TilePos t in overworld.AllOverlays[i].TileDataList)
                {
                    alltilesIndexed[t.tileId]++;
                }

                foreach (TilePos t in overworld.AllOverlays[i + 64].TileDataList)
                {
                    alltilesIndexed[t.tileId]++;
                }

                sx++;
                if (sx >= 8)
                {
                    sy++;
                    sx = 0;
                }
            }

            StringBuilder sb = new StringBuilder();
            foreach (KeyValuePair<ushort, ushort> tiles in alltilesIndexed.OrderBy(key => key.Value))
            {
                // TODO: copy
                sb.AppendLine($"Tile - {tiles.Key:X4}: {tiles:X4}");
            }

            SearchTilesForm stf = new SearchTilesForm();
            stf.textBox1.Text = sb.ToString();
            stf.ShowDialog();
        }

        private void textidTextbox_TextChanged(object? sender, EventArgs e)
        {
            if (!propertiesChangedFromForm)
            {
                OverworldMap mapParent = scene.ow.AllMaps[scene.ow.AllMaps[scene.selectedMap].ParentID];

                if (scene.ow.AllMaps[scene.selectedMap].ParentID == 255)
                {
                    mapParent = scene.ow.AllMaps[scene.selectedMap];
                }

                mapParent.MessageID = (short)OWProperty_MessageID.HexValue;

                mainForm.textEditor.SelectMessageID(OWProperty_MessageID.HexValue);
                mainForm.textEditor.Refresh();
                previewTextPicturebox.Size = new Size(340, 102);
                previewTextPicturebox.Visible = true;
                previewTextPicturebox.Refresh();
            }
        }

        private void toolStripButton1_Click_1(object? sender, EventArgs e)
        {
            for (int y = 0; y < 32; y++)
            {
                for (int x = 0; x < 32; x++)
                {
                    overworld.AllMaps[scene.selectedMap].TilesUsed[x, y] = 0052;

                    //overworld.allmapsTilesLW[x, y] = 0052;
                }
            }

            scene.Refresh();
        }

        private void tilePictureBox_MouseEnter(object? sender, EventArgs e)
        {
            scene.ow.AllMaps[scene.selectedMap].BuildMap();
            tilePictureBox.Refresh();
        }

        private void pictureBox1_MouseDown(object? sender, MouseEventArgs e)
        {
            tile8selected = (e.X / 16) + ((e.Y / 16) * 16);
            pictureBox1.Refresh();
        }

        private void currentTile8Box_Paint(object? sender, PaintEventArgs e)
        {
            e.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
            e.Graphics.CompositingMode = CompositingMode.SourceOver;
            updateSelectedTile16();
            e.Graphics.DrawImage(GFX.editingtile16Bitmap, Constants.Rect_0_0_64_64);
        }

        /// <summary>
        ///     Called when the largemap combo box has its value changed. Upataes the world layout and then updates all of the sprites within that area.
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void AreaSizeComboBox_SelectedIndexChanged(object? sender, EventArgs e)
        {
            if (propertiesChangedFromForm)
            {
                return;
            }

            int parentID = scene.ow.AllMaps[scene.selectedMap].ParentID;
            bool success = UpdateAreaSize(parentID, (ScreenSize)AreaSizeComboBox.SelectedIndex, scene.ow.AllMaps[parentID].Size);
            if (success)
            {
                SendLargeMapChanged(parentID, (ScreenSize)AreaSizeComboBox.SelectedIndex);
            }
        }

        public bool UpdateAreaSize(int mapID, ScreenSize newAreaSize, ScreenSize oldAreaSize)
        {
            if (newAreaSize == oldAreaSize)
            {
                AreaSizeComboBox.SelectedIndex = (int)oldAreaSize;

                return false;
            }

            List<int> areasToCheck = new List<int>();
            switch (newAreaSize)
            {
                case ScreenSize.Large:
                    areasToCheck.Add(1);
                    areasToCheck.Add(8);
                    areasToCheck.Add(9);

                    break;

                case ScreenSize.Wide:
                    areasToCheck.Add(1);

                    break;

                case ScreenSize.Tall:
                    areasToCheck.Add(8);

                    break;
            }

            // Check if we are able to change the area size. If we will end up overlapping another large area, then we cannot change the size.
            int badCount = 0;
            string badAreaString = string.Empty;

            foreach (int area in areasToCheck)
            {
                OverworldMap currentArea = scene.ow.AllMaps[mapID + area];
                if (currentArea.Size != ScreenSize.Small)
                {
                    if (currentArea.ParentID != scene.ow.AllMaps[mapID].ParentID)
                    {
                        badAreaString += (mapID + area).ToString("X2") + ", ";
                        badCount++;
                    }
                }
            }

            if (badCount > 0)
            {
                badAreaString = badAreaString.Remove(badAreaString.Length - 2);
                if (badCount == 1)
                {
                    MessageBox.Show("Cannot make overlapping large area. Area: " + badAreaString + " is already part of a large area.", "Bad Error", MessageBoxButtons.OK);
                }
                else if (badCount == 2)
                {
                    badAreaString = badAreaString.Remove(2, 1);
                    badAreaString = badAreaString.Insert(badAreaString.Length - 2, "and ");
                    MessageBox.Show("Cannot make overlapping large area. Areas: " + badAreaString + " are already part of a large area.", "Bad Error", MessageBoxButtons.OK);
                }
                else
                {
                    badAreaString = badAreaString.Insert(badAreaString.Length - 2, "and ");
                    MessageBox.Show("Cannot make overlapping large area. Areas: " + badAreaString + " are already part of a large area.", "Bad Error", MessageBoxButtons.OK);
                }

                AreaSizeComboBox.SelectedIndex = (int)oldAreaSize;

                return false;
            }

            List<int> areasToReset = new List<int>();
            switch (oldAreaSize)
            {
                case ScreenSize.Large:
                    areasToReset.Add(1);
                    areasToReset.Add(8);
                    areasToReset.Add(9);

                    break;

                case ScreenSize.Wide:
                    areasToReset.Add(1);

                    break;

                case ScreenSize.Tall:
                    areasToReset.Add(8);

                    break;
            }

            // Set the parent and old children area sizes to small just in case.
            foreach (int area in areasToReset)
            {
                scene.ow.AllMaps[mapID + area].SetAreaSize(ScreenSize.Small);
            }

            // Setup the areas that need to be added to the new parent area.
            List<(int offset, ScreenQuadrant parentOffset)> areasToAdd = new List<(int, ScreenQuadrant)>();
            switch (newAreaSize)
            {
                case ScreenSize.Small:
                    areasToAdd.Add((0, ScreenQuadrant.TopLeft));

                    break;

                case ScreenSize.Large:
                    areasToAdd.Add((0, ScreenQuadrant.TopLeft));
                    areasToAdd.Add((1, ScreenQuadrant.TopRight));
                    areasToAdd.Add((8, ScreenQuadrant.BottomLeft));
                    areasToAdd.Add((9, ScreenQuadrant.BottomRight));

                    break;

                case ScreenSize.Wide:
                    areasToAdd.Add((0, ScreenQuadrant.TopLeft));
                    areasToAdd.Add((1, ScreenQuadrant.TopRight));

                    break;

                case ScreenSize.Tall:
                    areasToAdd.Add((0, ScreenQuadrant.TopLeft));
                    areasToAdd.Add((8, ScreenQuadrant.BottomLeft));

                    break;
            }

            // Set the parent and new children area sizes to the new size.
            foreach ((int offset, ScreenQuadrant parentOffset) area in areasToAdd)
            {
                scene.ow.AllMaps[mapID + area.offset].SetAreaSize(newAreaSize, (byte)mapID, area.parentOffset);
            }

            // TODO: I don't think this is needed but double check.
            //this.scene.ow.AllMaps = this.scene.ow.AssignLargeMaps(this.scene.ow.AllMaps);

            Console.WriteLine("Updating object locations…");

            // Move all of the overworld objects to their non parent areas.
            if (oldAreaSize != ScreenSize.Small)
            {
                // If the area was a small one, there will not be any objects to move back.

                int movedObjectCount = 0;
                foreach (EntranceOW entrance in scene.ow.AllEntrances.Where(x => x.MapID == mapID))
                {
                    // If the AreaX is >= 32 we need to add 1.
                    int pos = entrance.AreaX >= 32 ? 1 : 0;

                    // If the AreaY is >= 32 we need to add 8.
                    pos += entrance.AreaY >= 32 ? 8 : 0;

                    entrance.UpdateMapStuff(scene.ow.AllMaps[mapID + pos].Index, newAreaSize);

                    movedObjectCount++;
                }

                Console.WriteLine("Total entrances moved: " + movedObjectCount);

                movedObjectCount = 0;
                foreach (EntranceOW hole in scene.ow.AllHoles.Where(x => x.MapID == mapID))
                {
                    // If the AreaX is >= 32 we need to add 1.
                    int pos = hole.AreaX >= 32 ? 1 : 0;

                    // If the AreaY is >= 32 we need to add 8.
                    pos += hole.AreaY >= 32 ? 8 : 0;

                    hole.UpdateMapStuff(scene.ow.AllMaps[mapID + pos].Index, newAreaSize);

                    movedObjectCount++;
                }

                Console.WriteLine("Total holes moved: " + movedObjectCount);

                movedObjectCount = 0;
                foreach (TransportOW bird in scene.ow.AllBirds.Where(x => x.MapID == mapID))
                {
                    // If the AreaX is >= 32 we need to add 1.
                    int pos = bird.AreaX >= 32 ? 1 : 0;

                    // If the AreaY is >= 32 we need to add 8.
                    pos += bird.AreaY >= 32 ? 8 : 0;

                    bird.updateMapStuff(scene.ow.AllMaps[mapID + pos].Index, scene.ow);

                    movedObjectCount++;
                }

                Console.WriteLine("Total brids moved: " + movedObjectCount);

                movedObjectCount = 0;
                foreach (TransportOW whirlpool in scene.ow.AllWhirlpools.Where(x => x.MapID == mapID))
                {
                    // If the AreaX is >= 32 we need to add 1.
                    int pos = whirlpool.AreaX >= 32 ? 1 : 0;

                    // If the AreaY is >= 32 we need to add 8.
                    pos += whirlpool.AreaY >= 32 ? 8 : 0;

                    whirlpool.updateMapStuff(scene.ow.AllMaps[mapID + pos].Index, scene.ow);

                    movedObjectCount++;
                }

                Console.WriteLine("Total whirlpools moved: " + movedObjectCount);

                movedObjectCount = 0;
                foreach (ExitOW exit in scene.ow.AllExits.Where(x => x.MapID == mapID))
                {
                    // If the AreaX is >= 32 we need to add 1.
                    int pos = exit.AreaX >= 32 ? 1 : 0;

                    // If the AreaY is >= 32 we need to add 8.
                    pos += exit.AreaY >= 32 ? 8 : 0;

                    exit.UpdateMapStuff(scene.ow.AllMaps[mapID + pos].Index, scene.ow);

                    movedObjectCount++;
                }

                Console.WriteLine("Total exits moved: " + movedObjectCount);

                movedObjectCount = 0;
                foreach (RoomPotSaveEditor item in scene.ow.AllItems.Where(x => x.RoomMapID == mapID))
                {
                    // If the GameX is >= 32 we need to add 1.
                    int pos = item.GameX >= 32 ? 1 : 0;

                    // If the GameY is >= 32 we need to add 8.
                    pos += item.GameY >= 32 ? 8 : 0;

                    item.UpdateMapStuff(scene.ow.AllMaps[mapID + pos].Index, newAreaSize);

                    movedObjectCount++;
                }

                Console.WriteLine("Total items moved: " + movedObjectCount);

                movedObjectCount = 0;
                foreach (Sprite sprite0 in scene.ow.AllSprites[0].Where(x => x.MapID == mapID))
                {
                    // If the x is >= 32 we need to add 1.
                    int pos = sprite0.x >= 32 ? 1 : 0;

                    // If the y is >= 32 we need to add 8.
                    pos += sprite0.y >= 32 ? 8 : 0;

                    sprite0.updateMapStuff(scene.ow.AllMaps[mapID + pos].Index, newAreaSize);

                    movedObjectCount++;
                }

                Console.WriteLine("Total sprites (0,1) moved: " + movedObjectCount);

                movedObjectCount = 0;
                foreach (Sprite sprite1 in scene.ow.AllSprites[1].Where(x => x.MapID == mapID))
                {
                    // If the x is >= 32 we need to add 1.
                    int pos = sprite1.x >= 32 ? 1 : 0;

                    // If the y is >= 32 we need to add 8.
                    pos += sprite1.y >= 32 ? 8 : 0;

                    sprite1.updateMapStuff(scene.ow.AllMaps[mapID + pos].Index, newAreaSize);

                    movedObjectCount++;
                }

                Console.WriteLine("Total sprites (2) moved: " + movedObjectCount);

                movedObjectCount = 0;
                foreach (Sprite sprite2 in scene.ow.AllSprites[2].Where(x => x.MapID == mapID))
                {
                    // If the x is >= 32 we need to add 1.
                    int pos = sprite2.x >= 32 ? 1 : 0;

                    // If the y is >= 32 we need to add 8.
                    pos += sprite2.y >= 32 ? 8 : 0;

                    sprite2.updateMapStuff(scene.ow.AllMaps[mapID + pos].Index, newAreaSize);

                    movedObjectCount++;
                }

                Console.WriteLine("Total sprites (3) moved: " + movedObjectCount);
            }

            // Move all of the overworld objects to into the new parent area.
            foreach (int offset in areasToAdd.Select(x => x.offset).ToList())
            {
                int currentArea = mapID + offset;

                foreach (EntranceOW entrance in scene.ow.AllEntrances.Where(x => x.MapID == currentArea))
                {
                    entrance.UpdateMapStuff(scene.ow.AllMaps[currentArea].ParentID, newAreaSize);
                }

                foreach (EntranceOW hole in scene.ow.AllHoles.Where(x => x.MapID == currentArea))
                {
                    hole.UpdateMapStuff(scene.ow.AllMaps[currentArea].ParentID, newAreaSize);
                }

                foreach (TransportOW transport in scene.ow.AllBirds.Where(x => x.MapID == currentArea))
                {
                    transport.updateMapStuff(scene.ow.AllMaps[currentArea].ParentID, scene.ow);
                }

                foreach (TransportOW transport in scene.ow.AllWhirlpools.Where(x => x.MapID == currentArea))
                {
                    transport.updateMapStuff(scene.ow.AllMaps[currentArea].ParentID, scene.ow);
                }

                foreach (ExitOW exit in scene.ow.AllExits.Where(x => x.MapID == currentArea))
                {
                    exit.UpdateMapStuff(scene.ow.AllMaps[currentArea].ParentID, scene.ow);
                }

                foreach (RoomPotSaveEditor item in scene.ow.AllItems.Where(x => x.RoomMapID == currentArea))
                {
                    item.UpdateMapStuff(scene.ow.AllMaps[currentArea].ParentID, newAreaSize);
                }

                foreach (Sprite sprite in scene.ow.AllSprites[0].Where(x => x.MapID == currentArea))
                {
                    sprite.updateMapStuff(scene.ow.AllMaps[currentArea].ParentID, newAreaSize);
                }

                foreach (Sprite sprite in scene.ow.AllSprites[1].Where(x => x.MapID == currentArea))
                {
                    sprite.updateMapStuff(scene.ow.AllMaps[currentArea].ParentID, newAreaSize);
                }

                foreach (Sprite sprite in scene.ow.AllSprites[2].Where(x => x.MapID == currentArea))
                {
                    sprite.updateMapStuff(scene.ow.AllMaps[currentArea].ParentID, newAreaSize);
                }
            }

            Console.WriteLine("Done updating object locations ");

            return true;
        }

        /// <summary>
        /// Clears all overworld sprites of the selected stage (beginning, 1st, and 2nd phase)
        /// </summary>
        /// <param name="phase"></param>
        public void clearOverworldSprites(int phase)
        {
            overworld.AllSprites[phase].Clear();
        }

        /// <summary>
        /// Clears all overworld items
        /// </summary>
        public void clearOverworldItems()
        {
            overworld.AllItems.Clear();
        }

        /// <summary>
        /// Clears all overworld entrances
        /// </summary>
        public void clearOverworldEntrances()
        {
            for (int i = 0; i < overworld.AllEntrances.Length; i++)
            {
                var entrance = overworld.AllEntrances[i];

                entrance.X = 0xFFFF;
                entrance.Y = 0xFFFF;
                entrance.MapID = 0;
                entrance.MapPos = 0xFFFF;
                entrance.EntranceID = 0;
                entrance.Deleted = true;

                //Console.WriteLine(Room_Name.room_name[i] + " X:" + entrance.x + " Y:" + entrance.y + " MapID:" + entrance.mapId + " MapPos:" + entrance.mapPos + " EntranceID:" + entrance.entranceId + " Deleted:" + entrance.deleted);
            }
        }

        /// <summary>
        /// Clears all overworld entrances
        /// </summary>
        public void clearOverworldHoles()
        {
            for (int i = 0; i < overworld.AllHoles.Length; i++)
            {
                var entrance = overworld.AllHoles[i];

                entrance.X = 0xFFFF;
                entrance.Y = 0xFFFF;
                entrance.MapID = 0;
                entrance.MapPos = 0xFFFF;
                entrance.EntranceID = 0;
                entrance.Deleted = true;
            }
        }

        /// <summary>
        /// Clears all overworld exits
        /// </summary>
        public void clearOverworldExits()
        {
            int i = 0;
            foreach (var exit in overworld.AllExits)
            {
                exit.PlayerX = 0xFFFF;
                exit.PlayerY = 0xFFFF;
                exit.MapID = 0;
                exit.RoomID = 0;
                exit.Deleted = true;

                string tname = "Exit [" + i.ToString("X2") + "] -> From room " + overworld.AllExits[i].RoomID.ToString("X4") + " DELETED";
                overworldexitsListbox.Items[i] = tname;

                i++;
            }
        }

        /// <summary>
        /// Clears all of the overworld overlays
        /// </summary>
        public void clearOverworldOverlays()
        {
            foreach (var overlay in overworld.AllOverlays)
            {
                overlay.TileDataList.Clear();
            }
        }

        /// <summary>
        /// Clears all overworld sprites of the selected stage (beginning, 1st, and 2nd phase)
        /// </summary>
        /// <param name="phase"></param>
        public void clearAreaSprites(int phase)
        {
            overworld.AllSprites[phase].RemoveAll(o => o.MapID == scene.selectedMapParent);
        }

        /// <summary>
        /// Clears all of the selected area's items
        /// </summary>
        public void clearAreaItems()
        {
            overworld.AllItems.RemoveAll(o => o.RoomMapID == scene.selectedMapParent);
        }

        /// <summary>
        /// Clears all the selected area's entrances
        /// </summary>
        public void clearAreaEntrances()
        {
            foreach (EntranceOW entrance in overworld.AllEntrances)
            {
                if (entrance.MapID == scene.selectedMapParent)
                {
                    entrance.X = 0xFFFF;
                    entrance.Y = 0xFFFF;
                    entrance.MapID = 0;
                    entrance.MapPos = 0xFFFF;
                    entrance.EntranceID = 0;
                    entrance.Deleted = true;
                }
            }
        }

        /// <summary>
        /// Clears all the slected area's entrances
        /// </summary>
        public void clearAreaHoles()
        {
            foreach (var hole in overworld.AllHoles)
            {
                if (hole.MapID == scene.selectedMapParent)
                {
                    hole.X = 0xFFFF;
                    hole.Y = 0xFFFF;
                    hole.MapID = 0;
                    hole.MapPos = 0xFFFF;
                    hole.EntranceID = 0;
                    hole.Deleted = true;
                }
            }
        }

        /// <summary>
        /// Clears all of the selected area's exits
        /// </summary>
        public void clearAreaExits()
        {
            foreach (var exit in overworld.AllExits)
            {
                if (exit.MapID == scene.selectedMapParent)
                {
                    exit.PlayerX = 0xFFFF;
                    exit.PlayerY = 0xFFFF;
                    exit.MapID = 0;
                    exit.RoomID = 0;
                    exit.Deleted = true;
                }
            }
        }

        /// <summary>
        ///     Clears all of the selected area's overlays
        /// </summary>
        public void clearAreaOverlays()
        {
            overworld.AllOverlays[scene.selectedMapParent].TileDataList.Clear();
            scene.Refresh();
        }

        /// <summary>
        ///     Called when the area background color box is double cliked, brings up color editor.
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void AreaBGColorPicturebox_MouseDoubleClick(object? sender, EventArgs e)
        {
            int selectedParent = scene.ow.AllMaps[scene.selectedMap].ParentID;

            cd.Color = Palettes.OverworldBackgroundPalette[selectedParent];
            if (cd.ShowDialog() == DialogResult.OK)
            {
                Palettes.OverworldBackgroundPalette[selectedParent] = cd.Color;
                areaBGColorPictureBox.Refresh();
            }

            mainForm.overworldEditor.overworld.AllMaps[selectedParent].LoadPalette();
        }

        /// <summary>
        ///     Paints the Area Background color box
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void AreaBGColorPicturebox_Paint(object? sender, PaintEventArgs e)
        {
            int selectedParent = scene.ow.AllMaps[scene.selectedMap].ParentID;

            if (selectedParent < Palettes.OverworldBackgroundPalette.Length)
            {
                e.Graphics.FillRectangle(new SolidBrush(Palettes.OverworldBackgroundPalette[selectedParent]), Constants.Rect_0_0_24_24);
            }
            else
            {
                e.Graphics.FillRectangle(new SolidBrush(Color.Black), Constants.Rect_0_0_24_24);
            }
        }

        public void SetSelectedObjectLabels(int id, int x, int y)
        {
            SelectedObjectID.Text = id.ToString("X4");
            SelectedObjectX.Text = x.ToString("X2");
            SelectedObjectY.Text = y.ToString("X2");
        }

        public void SetSelectedObjectLabels(string id, string x, string y)
        {
            SelectedObjectID.Text = id;
            SelectedObjectX.Text = x;
            SelectedObjectY.Text = y;
        }

        private void exportPNGToolStripButton_Click(object? sender, EventArgs e)
        {
            Directory.CreateDirectory(Constants.PNGFolderName);

            Bitmap temp = new Bitmap(4096, 4096);
            Graphics g = Graphics.FromImage(temp);

            if (UseAreaSpecificBgColor)
            {
                for (int i = 0; i < 0x40; i++)
                {
                    int x = (i % 8) * 512;
                    int y = (i / 8) * 512;

                    int k = overworld.AllMaps[i].ParentID;
                    g.FillRectangle(new SolidBrush(Palettes.OverworldBackgroundPalette[k]), new Rectangle(x, y, 512, 512));
                }
            }
            else
            {
                g.FillRectangle(new SolidBrush(Palettes.OverworldGrassPalettes[0]), new Rectangle(0, 0, 4096, 4096));
            }

            for (int i = 0; i < 64; i++)
            {
                int x = (i % 8) * 512;
                int y = (i / 8) * 512;

                g.DrawImage(overworld.AllMaps[i].GFXBitmap, x, y, new Rectangle(0, 0, 512, 512), GraphicsUnit.Pixel);
            }

            /*foreach (T32UniqueCounter t32 in mainForm.tilesToDraw)
            {
                // LW
                if (t32.x < 4096)
                {
                    byte alpha = (byte)(40 + t32.count);
                    if (alpha >= 160)
                    {
                        alpha = 160;
                    }
                    if (t32.count == 1)
                    {
                        g.FillRectangle(new SolidBrush(Color.FromArgb(150, 55, 255, 0)), new Rectangle(t32.x, t32.y, 32, 32));
                    }
                    else if (t32.count <= 5)
                    {
                        g.FillRectangle(new SolidBrush(Color.FromArgb(150, 255, 255, 0)), new Rectangle(t32.x, t32.y, 32, 32));
                    }
                    else
                    {
                        g.FillRectangle(new SolidBrush(Color.FromArgb(alpha, 255, 0, 0)), new Rectangle(t32.x, t32.y, 32, 32));
                    }

                }
            }
            */

            temp.Save(Constants.PNGFolderName + Constants.OWLWPNGName);

            temp = new Bitmap(4096, 4096);
            g = Graphics.FromImage(temp);

            if (UseAreaSpecificBgColor)
            {
                for (int i = 0; i < 0x40; i++)
                {
                    int x = (i % 8) * 512;
                    int y = (i / 8) * 512;

                    int k = overworld.AllMaps[i + 0x40].ParentID;
                    g.FillRectangle(new SolidBrush(Palettes.OverworldBackgroundPalette[k]), new Rectangle(x, y, 512, 512));
                }
            }
            else
            {
                g.FillRectangle(new SolidBrush(Palettes.OverworldGrassPalettes[1]), new Rectangle(0, 0, 4096, 4096));
            }

            for (int i = 0; i < 0x40; i++)
            {
                int x = (i % 8) * 512;
                int y = (i / 8) * 512;

                g.DrawImage(overworld.AllMaps[i + 0x40].GFXBitmap, x, y, new Rectangle(0, 0, 512, 512), GraphicsUnit.Pixel);
            }

            temp.Save(Constants.PNGFolderName + Constants.OWDWPNGName);

            temp = new Bitmap(4096, 4096);
            g = Graphics.FromImage(temp);

            if (UseAreaSpecificBgColor)
            {
                for (int i = 0; i < 0x20; i++)
                {
                    int x = (i % 8) * 512;
                    int y = (i / 8) * 512;

                    int k = overworld.AllMaps[i + 0x80].ParentID;
                    SolidBrush tempBrush = new SolidBrush(Palettes.OverworldBackgroundPalette[k]);
                    g.FillRectangle(tempBrush, new Rectangle(x, y, 512, 512));
                }
            }
            else
            {
                g.FillRectangle(new SolidBrush(Palettes.OverworldGrassPalettes[1]), new Rectangle(0, 0, 4096, 4096));
            }

            for (int i = 0; i < 0x20; i++)
            {
                int x = (i % 8) * 512;
                int y = (i / 8) * 512;

                g.DrawImage(overworld.AllMaps[i + 0x80].GFXBitmap, x, y, new Rectangle(0, 0, 512, 512), GraphicsUnit.Pixel);
            }

            temp.Save(Constants.PNGFolderName + Constants.OWSWPNGName);
        }

        public void UpdateBGColorVisibility(bool x)
        {
            label7.Visible = x;
            areaBGColorPictureBox.Visible = x;
        }

        private void leftmosaicCheckbox_Click(object? sender, EventArgs e)
        {
            int parentID = scene.ow.AllMaps[scene.selectedMap].ParentID;
            (bool Up, bool Down, bool Left, bool Right) tempMosaic = scene.ow.AllMaps[parentID].Mosaic;
            tempMosaic.Left = leftmosaicCheckbox.Checked;
            scene.ow.AllMaps[parentID].Mosaic = tempMosaic;
        }

        private void topmosaicCheckbox_Click(object? sender, EventArgs e)
        {
            int parentID = scene.ow.AllMaps[scene.selectedMap].ParentID;
            (bool Up, bool Down, bool Left, bool Right) tempMosaic = scene.ow.AllMaps[parentID].Mosaic;
            tempMosaic.Up = topmosaicCheckbox.Checked;
            scene.ow.AllMaps[parentID].Mosaic = tempMosaic;
        }

        private void rightmosaicCheckbox_Click(object? sender, EventArgs e)
        {
            int parentID = scene.ow.AllMaps[scene.selectedMap].ParentID;
            (bool Up, bool Down, bool Left, bool Right) tempMosaic = scene.ow.AllMaps[parentID].Mosaic;
            tempMosaic.Right = rightmosaicCheckbox.Checked;
            scene.ow.AllMaps[parentID].Mosaic = tempMosaic;
        }

        private void bottommosaicCheckbox_Click(object? sender, EventArgs e)
        {
            int parentID = scene.ow.AllMaps[scene.selectedMap].ParentID;
            (bool Up, bool Down, bool Left, bool Right) tempMosaic = scene.ow.AllMaps[parentID].Mosaic;
            tempMosaic.Down = bottommosaicCheckbox.Checked;
            scene.ow.AllMaps[parentID].Mosaic = tempMosaic;
        }

        public void SendLargeMapChanged(int m, ScreenSize areaSize)
        {
            if (!NetZS.connected)
            {
                return;
            }

            NetZSBuffer buffer = new NetZSBuffer(8);
            buffer.Write((byte)12); // sprite data
            buffer.Write((byte)NetZS.userID); // user ID
            buffer.Write((int)m);
            buffer.Write((byte)areaSize); // is checked
            NetOutgoingMessage msg = NetZS.client.CreateMessage();
            msg.Write(buffer.buffer);
            NetZS.client.SendMessage(msg, NetDeliveryMethod.ReliableOrdered);
            NetZS.client.FlushSendQueue();
        }

        public void SendMapProperties(OverworldMap map)
        {
            if (!NetZS.connected)
            {
                return;
            }

            NetZSBuffer buffer = new NetZSBuffer(16);
            buffer.Write((byte)13); // map properties
            buffer.Write((byte)NetZS.userID); // user ID
            buffer.Write((byte)map.Index);
            buffer.Write((byte)map.AuxPalette);
            buffer.Write((byte)map.GFX);
            buffer.Write((short)map.MessageID);

            if (map.Index >= 0x40)
            {
                buffer.Write((byte)0);
                buffer.Write((byte)map.SpriteGFX[0]);
                buffer.Write((byte)map.SpritePalette[0]);
            }
            else
            {
                buffer.Write((byte)scene.ow.GameState);
                buffer.Write((byte)map.SpriteGFX[scene.ow.GameState]);
                buffer.Write((byte)map.SpritePalette[scene.ow.GameState]);
            }

            NetOutgoingMessage msg = NetZS.client.CreateMessage();
            msg.Write(buffer.buffer);
            NetZS.client.SendMessage(msg, NetDeliveryMethod.ReliableOrdered);
            NetZS.client.FlushSendQueue();
        }

        private void music1Box_SelectedIndexChanged(object? sender, EventArgs e)
        {
            if (!fromForm)
            {
                scene.ow.AllMaps[scene.selectedMapParent].Music[0] = (byte)((ambient1Box.SelectedIndex << 4) + music1Box.SelectedIndex);
                scene.ow.AllMaps[scene.selectedMapParent].Music[1] = (byte)((ambient2Box.SelectedIndex << 4) + music2Box.SelectedIndex);
                scene.ow.AllMaps[scene.selectedMapParent].Music[2] = (byte)((ambient3Box.SelectedIndex << 4) + music3Box.SelectedIndex);
                scene.ow.AllMaps[scene.selectedMapParent].Music[3] = (byte)((ambient4Box.SelectedIndex << 4) + music4Box.SelectedIndex);
            }
        }

        byte[] previewSheets = new byte[1];
        byte globalPalPreview = 8;
        bool ispalPreview = false;

        private void OWProperty_SPRGFX_MouseEnter(object? sender, EventArgs e)
        {
            ispalPreview = false;
            previewsheetPicturebox.Location = new Point(0, (sender as Hexbox).Location.Y + 48);

            previewSheets = new byte[4];
            for (int i = 0; i < 4; i++)
            {
                previewSheets[i] = (byte)(ROM.DATA[Constants.sprite_blockset_pointer + (OWProperty_SPRGFX.HexValue * 4) + i] + 115);
            }

            previewsheetPicturebox.Height = (64 * 4);
            previewsheetPicturebox.Visible = true;
            previewsheetPicturebox.Refresh();
        }

        private void OWProperty_SPRGFX_MouseLeave(object? sender, EventArgs e)
        {
            previewsheetPicturebox.Visible = false;
        }

        private void previewsheetPicturebox_Paint(object? sender, PaintEventArgs e)
        {
            if (ispalPreview)
            {
                for (int i = 0; i < 256; i++)
                {
                    e.Graphics.FillRectangle(new SolidBrush(scene.ow.AllMaps[scene.selectedMapParent].GFXBitmap.Palette.Entries[i]), new Rectangle((i % 16) * 16, (i / 16) * 16, 16, 16));
                }
            }
            else
            {
                for (int i = 0; i < previewSheets.Length; i++)
                {
                    if (previewSheets[i] >= 0xDE)
                    {
                        previewSheets[i] = 0x00;
                    }
                }

                ColorPalette colorPalette = GFX.allgfxBitmap.Palette;
                byte paloffset = 0;
                if (previewSheets.Length > 1)
                {
                    paloffset = 8;
                }

                for (int i = 0; i < 16; i++)
                {
                    colorPalette.Entries[i] = scene.ow.AllMaps[scene.selectedMapParent].GFXBitmap.Palette.Entries[i + ((globalPalPreview + paloffset) * 16)];
                }

                GFX.allgfxBitmap.Palette = colorPalette;

                e.Graphics.CompositingMode = CompositingMode.SourceCopy;
                e.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
                e.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
                for (int i = 0; i < previewSheets.Length; i++)
                {
                    e.Graphics.DrawImage(GFX.allgfxBitmap, new Rectangle(0, i * 64, 256, 64), new Rectangle(0, previewSheets[i] * 32, 128, 32), GraphicsUnit.Pixel);
                }
            }
        }

        private void paletteCyclingTimer_Tick(object? sender, EventArgs e)
        {
            globalPalPreview++;
            if (globalPalPreview >= 8)
            {
                globalPalPreview = 0;
            }

            previewsheetPicturebox.Refresh();
        }

        private void OWProperty_TileGFX0_MouseLeave(object? sender, EventArgs e)
        {
            previewsheetPicturebox.Visible = false;
        }

        private void OWProperty_TileGFX0_MouseEnter(object? sender, EventArgs e)
        {
            ispalPreview = false;
            previewsheetPicturebox.Location = new Point(0, (sender as Hexbox).Location.Y + 48);
            //if ((sender as Hexbox).HexValue )
            previewSheets = new byte[1];
            previewSheets[0] = (byte)((sender as Hexbox).HexValue);

            previewsheetPicturebox.Height = 64;
            previewsheetPicturebox.Visible = true;
            previewsheetPicturebox.Refresh();
        }

        private void OWProperty_MainPalette_MouseEnter(object? sender, EventArgs e)
        {
            ispalPreview = true;

            previewsheetPicturebox.Location = new Point(0, (sender as Hexbox).Location.Y + 48);
            previewsheetPicturebox.Visible = true;
            previewsheetPicturebox.Height = 256;
            previewsheetPicturebox.Refresh();
        }

        private void OWProperty_MainPalette_MouseLeave(object? sender, EventArgs e)
        {
            ispalPreview = false;
            previewsheetPicturebox.Visible = false;
        }

        private void lwmodeButton_Click(object? sender, EventArgs e)
        {
            SelectMapOffset(0);
        }

        private void owentrancesListbox_DoubleClick(object? sender, EventArgs e)
        {
            entranceModeButton.PerformClick();

            EntranceOW eow = overworld.AllEntrances[owentrancesListbox.SelectedIndex];

            int xView = (eow.X - (splitContainer1.Panel2.Width / 2));
            xView = xView.Clamp(0, 4096 - splitContainer1.Panel2.Width);

            int yView = (eow.Y - (splitContainer1.Panel2.Height / 2));
            yView = yView.Clamp(0, 4096 - splitContainer1.Panel2.Width);
            splitContainer1.Panel2.AutoScrollPosition = new Point(xView, yView);

            scene.selectedMode = ObjectMode.Entrances;
            scene.entranceMode.selectedEntrance = eow;
            scene.entranceMode.lastselectedEntrance = eow;
            scene.entranceMode.onMouseDown(new MouseEventArgs(MouseButtons.None, 0, 0, 0, 0));

            if (eow.MapID < 0x40)
            {
                SelectMapOffset(0x00);
            }
            else if (eow.MapID >= 0x40)
            {
                SelectMapOffset(0x40);
            }
        }

        public void owentrancesListbox_SelectedIndexChanged(object? sender, EventArgs e)
        {
            fromForm = true;
            if (owentrancesListbox.SelectedIndex != -1)
            {
                EntranceOW eow = overworld.AllEntrances[owentrancesListbox.SelectedIndex];

                scene.entranceMode.selectedEntrance = eow;
                scene.entranceMode.lastselectedEntrance = eow;
                //scene.entranceMode.onMouseDown(new MouseEventArgs(MouseButtons.None, 0, 0, 0, 0));
                scene.entranceMode.ShowRoomPreview();

                owentrance_property_entranceid.HexValue = scene.entranceMode.lastselectedEntrance.EntranceID;
                owentrance_property_ishole.Checked = scene.entranceMode.lastselectedEntrance.IsHole;
                owentrance_property_mapid.HexValue = scene.entranceMode.lastselectedEntrance.MapID;
                owentrance_property_mappos.HexValue = scene.entranceMode.lastselectedEntrance.MapPos;
                owentrance_property_x.HexValue = scene.entranceMode.lastselectedEntrance.X;
                owentrance_property_y.HexValue = scene.entranceMode.lastselectedEntrance.Y;

                string text = "Entrance";

                if (scene.entranceMode.lastselectedEntrance != null)
                {
                    scene.owForm.SetSelectedObjectLabels(
                        scene.entranceMode.lastselectedEntrance.EntranceID,
                        scene.entranceMode.lastselectedEntrance.X,
                        scene.entranceMode.lastselectedEntrance.Y);
                }

                scene.owForm.objectGroupbox.Text = text;
            }

            fromForm = false;
        }

        private void owentrance_property_entranceid_TextChanged(object? sender, EventArgs e)
        {
            if (!scene.entranceMode.lastselectedEntrance.Deleted)
            {
                if (!fromForm)
                {
                    scene.entranceMode.lastselectedEntrance.EntranceID = (byte)owentrance_property_entranceid.HexValue;
                    scene.entranceMode.lastselectedEntrance.IsHole = owentrance_property_ishole.Checked;
                    scene.entranceMode.lastselectedEntrance.MapID = (short)owentrance_property_mapid.HexValue;
                    scene.entranceMode.lastselectedEntrance.MapPos = (ushort)owentrance_property_mappos.HexValue;
                    scene.entranceMode.lastselectedEntrance.X = (ushort)owentrance_property_x.HexValue;
                    scene.entranceMode.lastselectedEntrance.Y = (ushort)owentrance_property_y.HexValue;

                    scene.entranceMode.lastselectedEntrance.UpdateMapStuff(scene.exitmode.lastselectedExit.MapID, scene.ow.AllMaps[scene.entranceMode.lastselectedEntrance.MapID].Size);
                    string tname = "OW[" + owentrancesListbox.SelectedIndex.ToString("X2") + "] -> UW";
                    foreach (DataRoom dataRoom in ROMStructure.dungeonsRoomList)
                    {
                        if (dataRoom.ID == DungeonsData.Entrances[overworld.AllEntrances[owentrancesListbox.SelectedIndex].EntranceID].Room)
                        {
                            tname += "[" + overworld.AllEntrances[owentrancesListbox.SelectedIndex].EntranceID.ToString("X2") + "]" + dataRoom.Name;

                            break;
                        }
                    }

                    owentrancesListbox.Items[owentrancesListbox.SelectedIndex] = tname;
                }
            }
            else
            {
                string tname = "OW[" + owentrancesListbox.SelectedIndex.ToString("X2") + "] -> DELETED";
                owentrancesListbox.Items[owentrancesListbox.SelectedIndex] = tname;
            }
        }

        private void overworldexitsListbox_DoubleClick(object? sender, EventArgs e)
        {
            exitModeButton.PerformClick();

            ExitOW exitOverworld = overworld.AllExits[overworldexitsListbox.SelectedIndex];

            int xView = (exitOverworld.PlayerX - (splitContainer1.Panel2.Width / 2));
            xView = xView.Clamp(0, 4096 - splitContainer1.Panel2.Width);

            int yView = (exitOverworld.PlayerY - (splitContainer1.Panel2.Height / 2));
            yView = yView.Clamp(0, 4096 - splitContainer1.Panel2.Width);
            splitContainer1.Panel2.AutoScrollPosition = new Point(xView, yView);

            scene.selectedMode = ObjectMode.Exits;
            scene.exitmode.selectedExit = exitOverworld;
            scene.exitmode.lastselectedExit = exitOverworld;
            scene.exitmode.onMouseDown(new MouseEventArgs(MouseButtons.None, 0, 0, 0, 0));

            if (exitOverworld.MapID < 0x40)
            {
                SelectMapOffset(0x00);
            }
            else if (exitOverworld.MapID >= 0x40 && exitOverworld.MapID < 0x80)
            {
                SelectMapOffset(0x40);
            }
            else if (exitOverworld.MapID >= 0x80)
            {
                SelectMapOffset(0x80);
            }
        }

        private void roomUpDown_TextChanged(object? sender, EventArgs e)
        {
            if (!fromForm)
            {
                scene.exitmode.lastselectedExit.RoomID = (ushort)owexit_room_property.HexValue;
                scene.exitmode.lastselectedExit.MapID = (byte)owexit_map_property.HexValue;
                scene.exitmode.lastselectedExit.PlayerX = (ushort)owexit_x_property.HexValue;
                scene.exitmode.lastselectedExit.PlayerY = (ushort)owexit_y_property.HexValue;
                scene.exitmode.lastselectedExit.CameraX = (ushort)owexit_xcamera_property.HexValue;
                scene.exitmode.lastselectedExit.CameraY = (ushort)owexit_ycamera_property.HexValue;
                scene.exitmode.lastselectedExit.XScroll = (ushort)owexit_xscroll_property.HexValue;
                scene.exitmode.lastselectedExit.YScroll = (ushort)owexit_yscroll_property.HexValue;
                scene.exitmode.lastselectedExit.DoorXEditor = (byte)owexit_doorx_property.HexValue;
                scene.exitmode.lastselectedExit.DoorXEditor = (byte)owexit_doory_property.HexValue;

                if (wooddoorradioButton.Checked)
                {
                    if (scene.exitmode.lastselectedExit.DoorXEditor == 0 && scene.exitmode.lastselectedExit.DoorYEditor == 0)
                    {
                        scene.exitmode.lastselectedExit.DoorXEditor = 1;
                    }

                    scene.exitmode.lastselectedExit.DoorType1 = (ushort)((scene.exitmode.lastselectedExit.DoorYEditor << 6) | (scene.exitmode.lastselectedExit.DoorXEditor & 0x3F) << 1);
                    scene.exitmode.lastselectedExit.DoorType2 = 0;
                }
                else if (sancdoorButton.Checked)
                {
                    if (scene.exitmode.lastselectedExit.DoorXEditor == 0 && scene.exitmode.lastselectedExit.DoorYEditor == 0)
                    {
                        scene.exitmode.lastselectedExit.DoorXEditor = 1;
                    }

                    scene.exitmode.lastselectedExit.DoorType2 = (ushort)((scene.exitmode.lastselectedExit.DoorYEditor << 6) | (scene.exitmode.lastselectedExit.DoorXEditor & 0x3F) << 1);
                    scene.exitmode.lastselectedExit.DoorType1 = 0;
                }
                else if (bombdoorradioButton.Checked)
                {
                    if (scene.exitmode.lastselectedExit.DoorXEditor == 0 && scene.exitmode.lastselectedExit.DoorYEditor == 0)
                    {
                        scene.exitmode.lastselectedExit.DoorXEditor = 1;
                    }

                    scene.exitmode.lastselectedExit.DoorType1 = (ushort)(((scene.exitmode.lastselectedExit.DoorYEditor << 6) | (scene.exitmode.lastselectedExit.DoorXEditor & 0x3F) << 1) + 0x8000);
                    scene.exitmode.lastselectedExit.DoorType2 = 0;
                }
                else if (castledoorradioButton.Checked)
                {
                    if (scene.exitmode.lastselectedExit.DoorXEditor == 0 && scene.exitmode.lastselectedExit.DoorYEditor == 0)
                    {
                        scene.exitmode.lastselectedExit.DoorXEditor = 1;
                    }

                    scene.exitmode.lastselectedExit.DoorType2 = (ushort)(((scene.exitmode.lastselectedExit.DoorYEditor << 6) | (scene.exitmode.lastselectedExit.DoorXEditor & 0x3F) << 1) + 0x8000);
                    scene.exitmode.lastselectedExit.DoorType1 = 0;
                }
                else
                {
                    scene.exitmode.lastselectedExit.DoorXEditor = 0;
                    scene.exitmode.lastselectedExit.DoorXEditor = 0;
                    scene.exitmode.lastselectedExit.DoorType2 = 0;
                    scene.exitmode.lastselectedExit.DoorType1 = 0;
                }

                scene.exitmode.lastselectedExit.UpdateMapStuff(scene.exitmode.lastselectedExit.MapID, overworld);

                string tname = "Exit [" + overworldexitsListbox.SelectedIndex.ToString("X2") + "] -> From room " + overworld.AllExits[overworldexitsListbox.SelectedIndex].RoomID.ToString("X4");
                if (overworld.AllExits[overworldexitsListbox.SelectedIndex].RoomID >= 320)
                {
                    tname += " Ending Cutscene";
                }

                if (overworld.AllExits[overworldexitsListbox.SelectedIndex].PlayerX == 0xFFFF)
                {
                    tname += " DELETED";
                }

                scene.exitmode.ShowExitPreview();
                overworldexitsListbox.Items[overworldexitsListbox.SelectedIndex] = tname;
                
                thumbnailBox.Refresh();
                scene.Refresh();
            }
        }

        public void overworldexitsListbox_SelectedIndexChanged(object? sender, EventArgs e)
        {
            fromForm = true;
            if (overworldexitsListbox.SelectedIndex != -1)
            {
                ExitOW exitOverworld = overworld.AllExits[overworldexitsListbox.SelectedIndex];

                scene.exitmode.selectedExit = exitOverworld;
                scene.exitmode.lastselectedExit = exitOverworld;
                //scene.exitmode.onMouseDown(new MouseEventArgs(MouseButtons.None, 0, 0, 0, 0));
                scene.exitmode.ShowExitPreview();

                owexit_room_property.HexValue = scene.exitmode.lastselectedExit.RoomID;
                owexit_map_property.HexValue = scene.exitmode.lastselectedExit.MapID;
                owexit_x_property.HexValue = scene.exitmode.lastselectedExit.PlayerX;
                owexit_y_property.HexValue = scene.exitmode.lastselectedExit.PlayerY;
                owexit_xcamera_property.HexValue = scene.exitmode.lastselectedExit.CameraX;
                owexit_ycamera_property.HexValue = scene.exitmode.lastselectedExit.CameraY;
                owexit_xscroll_property.HexValue = scene.exitmode.lastselectedExit.XScroll;
                owexit_yscroll_property.HexValue = scene.exitmode.lastselectedExit.YScroll;
                owexit_doorx_property.HexValue = scene.exitmode.lastselectedExit.DoorXEditor;
                owexit_doory_property.HexValue = scene.exitmode.lastselectedExit.DoorYEditor;
                nodoorradioButton.Checked = true;

                if ((scene.exitmode.lastselectedExit.DoorType1 & 0x8000) != 0)
                {
                    bombdoorradioButton.Checked = true;
                }
                else if (scene.exitmode.lastselectedExit.DoorType1 != 0)
                {
                    wooddoorradioButton.Checked = true;
                }
                else if ((scene.exitmode.lastselectedExit.DoorType2 & 0x8000) != 0)
                {
                    castledoorradioButton.Checked = true;
                }
                else if (scene.exitmode.lastselectedExit.DoorType2 != 0)
                {
                    sancdoorButton.Checked = true;
                }

                string text = "Exit";

                if (scene.exitmode.lastselectedExit != null)
                {
                    scene.owForm.SetSelectedObjectLabels(
                        scene.exitmode.lastselectedExit.MapID,
                        scene.exitmode.lastselectedExit.PlayerX,
                        scene.exitmode.lastselectedExit.PlayerY);
                }

                scene.owForm.objectGroupbox.Text = text;
            }

            fromForm = false;
        }

        private void setPositionButton_Click(object? sender, EventArgs e)
        {
            if (scene.exitmode.lastselectedExit is null)
            {
                return;
            }

            scene.selectedMode = ObjectMode.OWDoor;
            if (scene.exitmode.lastselectedExit.DoorType1 != 0) // Wooden door
            {
                scene.selectedTile = new ushort[2];
                scene.selectedTileSizeX = 2;
                scene.selectedTile[0] = 1865;
                scene.selectedTile[1] = 1866;
            }
            else if ((scene.exitmode.lastselectedExit.DoorType2 & 0x8000) != 0) // Castle door
            {
                scene.selectedTile = new ushort[4];
                scene.selectedTileSizeX = 2;
                scene.selectedTile[0] = 3510;
                scene.selectedTile[1] = 3511;
                scene.selectedTile[2] = 3512;
                scene.selectedTile[3] = 3513;
            }
            else if ((scene.exitmode.lastselectedExit.DoorType2 & 0x7FFF) != 0) // Sanctuary door
            {
                scene.selectedTile = new ushort[2];
                scene.selectedTileSizeX = 2;
                scene.selectedTile[0] = 3502;
                scene.selectedTile[1] = 3503;
            }
        }
    }
}
