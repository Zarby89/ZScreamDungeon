using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using ZeldaFullEditor.Gui;
using ZeldaFullEditor.OWSceneModes;
using ZeldaFullEditor.Properties;
using static ZeldaFullEditor.OverworldMap;

namespace ZeldaFullEditor
{
    public class SceneOW : Scene
    {
        //public IntPtr allgfx8array = Marshal.AllocHGlobal(32768);

        //int selectedIndex = 0;
        public int selectedMap = 0;
        public int selectedMapParent = 0;
        //public int lockedMap = -1;
        //must load all current map gfx
        public Overworld ow;
        public bool initialized = false;
        public bool needRedraw = true;
        public ushort[] selectedTile = new ushort[1] { 0 };
        public int selectedTileSizeX = 1;
        public int globalmouseTileDownX = 0;
        public int globalmouseTileDownY = 0;
        public int mouseX_Real = 0;
        public int mouseY_Real = 0;
        public int lastTileHoverX = 0;
        public int lastTileHoverY = 0;
        public int mapHover = 0;
        public int lastHover = -1;
        public bool selecting = false;
        public IntPtr overlaygfxPtr = Marshal.AllocHGlobal(1024 * 1024);
        public IntPtr temptilesgfxPtr = Marshal.AllocHGlobal(1024 * 1024);
        public Bitmap tilesgfxBitmap;
        public Bitmap tileBitmap;
        public IntPtr tileBitmapPtr;
        public bool snapToGrid = true;
        public TileMode tilemode;
        public ExitMode exitmode;
        public DoorMode doorMode;
        public EntranceMode entranceMode;
        public SpriteMode spriteMode;
        public ItemMode itemMode;
        public Sprite selectedFormSprite;
        public TransportMode transportMode;
        public OverlayMode overlayMode;
        public OverlayAnimationMode overlayAnimationMode;
        public GravestoneMode gravestoneMode;
        public NoteMode noteMode;
        public bool showEntrances = true;
        public bool showExits = true;
        public bool showFlute = true;
        public bool showItems = true;
        public bool showSprites = true;
        public bool hideText = false;
        public bool showOverlayText = true;
        public bool showGraves = true;
        public OverworldEditor owForm;
        public bool entrancePreview = false;
        private Point startingPoint = Point.Empty;
        private Point scrollingPoint = Point.Empty;
        private Point startpanPoint = Point.Empty;
        public bool showLinkCamera = false;
        bool pan = false;
        //int selectedMode = 0;
        public List<OWNote> owNotesList = new List<OWNote>();

        public bool lowEndMode = false;

        public SceneOW(OverworldEditor f, Overworld ow, DungeonMain mform)
        {
            owForm = f;
            mainForm = mform;
            this.ow = ow;
            //graphics = Graphics.FromImage(scene_bitmap);
            //this.Image = new Bitmap(4096, 4096);
            MouseUp += new MouseEventHandler(onMouseUp);
            MouseMove += new MouseEventHandler(onMouseMove);
            MouseDoubleClick += new MouseEventHandler(onMouseDoubleClick);
            MouseWheel += SceneOW_MouseWheel;
            
            tilesgfxBitmap = new Bitmap(512, 512, 512, PixelFormat.Format8bppIndexed, temptilesgfxPtr);
            tilemode = new TileMode(this);
            exitmode = new ExitMode(this);
            doorMode = new DoorMode(this);
            entranceMode = new EntranceMode(this);
            selectedMode = ObjectMode.Tile;
            itemMode = new ItemMode(this);
            spriteMode = new SpriteMode(this);
            transportMode = new TransportMode(this);
            overlayMode = new OverlayMode(this);
            gravestoneMode = new GravestoneMode(this);
            overlayAnimationMode = new OverlayAnimationMode(this);
            noteMode = new NoteMode(this);
        }

        public void CreateScene()
        {
            //tileBitmapPtr = ow.allmaps[0].blockset16;
            //tileBitmap = new Bitmap(128, 8192, 128, PixelFormat.Format8bppIndexed, tileBitmapPtr);
        }

        private void SceneOW_MouseWheel(object? sender, MouseEventArgs e)
        {
            if (selectedMode == ObjectMode.OverlayAnimation)
            {
                if (e.Delta < 0)
                {
                    if (overlayAnimationMode.selectedFrame > 0)
                    {
                        overlayAnimationMode.selectedFrame -= 1;
                    }
                }
                else
                {
                    if (overlayAnimationMode.selectedFrame < 255)
                    {
                        overlayAnimationMode.selectedFrame += 1;
                    }
                }

                InvalidateHighEnd();
                ((HandledMouseEventArgs)e).Handled = true;

                return;
            }

            ((HandledMouseEventArgs)e).Handled = true;
            int xPos = owForm.splitContainer1.Panel2.HorizontalScroll.Value;
            int yPos = owForm.splitContainer1.Panel2.VerticalScroll.Value;

            if (ModifierKeys == Keys.Shift)
            {
                if (e.Delta < 0)
                {
                    xPos += 128;
                }
                else
                {
                    xPos -= 128;
                }
            }
            else
            {
                if (ModifierKeys == Keys.Control)
                {
                    if (e.Delta < 0)
                    {
                        yPos += 48;
                    }
                    else
                    {
                        yPos -= 48;
                    }
                }
                else
                {
                    if (e.Delta < 0)
                    {
                        yPos += 96;
                    }
                    else
                    {
                        yPos -= 96;
                    }
                }
            }

            owForm.splitContainer1.Panel2.AutoScrollPosition = new Point(xPos, yPos);

            //e.Delta
        }

        public void updateMapGfx()
        {
            if (selectedMap <= 159)
            {
                owForm.propertiesChangedFromForm = true;
                OverworldMap map = ow.AllMaps[selectedMap];
                map.BuildMap();

                owForm.mapGroupbox.Text = string.Format(
                    mainForm.showMapIndexInHexToolStripMenuItem.Checked ? "Selected map: {0}" : "Selected map: {0}",
                    map.ParentID.ToString("X2"));

                owForm.OWProperty_MessageID.HexValue = ow.AllMaps[map.ParentID].MessageID;

                owForm.UpdateGUIProperties(ow.AllMaps[map.ParentID], ow.WorldOffset >= 64 ? 0 : ow.GameState);

                owForm.propertiesChangedFromForm = false;
                owForm.tilePictureBox.Refresh();

                owForm.areaBGColorPictureBox.Refresh();
            }

            owForm.BuildScratchTilesGfx();
            owForm.scratchPicturebox.Refresh();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Middle)
            {
                startingPoint = mainForm.PointToClient(Cursor.Position);
                scrollingPoint = mainForm.PointToClient(Cursor.Position); // use mainform since it doesn't scroll!
                startpanPoint = new Point(owForm.splitContainer1.Panel2.HorizontalScroll.Value, owForm.splitContainer1.Panel2.VerticalScroll.Value);
                pan = true;
            }

            int tileX = e.X / 16;
            int tileY = e.Y / 16;
            int superX = tileX / 32;
            int superY = tileY / 32;
            int mapId = (superY * 8) + superX;

            if (mapId + ow.WorldOffset >= ow.AllMaps.Length)
            {
                Console.WriteLine("Invalid area selected");

                return;
            }

            selectedMap = mapId + ow.WorldOffset;

            globalmouseTileDownX = tileX;
            globalmouseTileDownY = tileY;

            mainForm.anychange = true;

            selectedMapParent = ow.AllMaps[selectedMap].ParentID;

            owForm.previewTextPicturebox.Visible = false;
            updateMapGfx();
            owForm.UpdateTiles();

            switch (selectedMode)
            {
                case ObjectMode.Tile:
                    tilemode.OnMouseDown(e);
                    break;
                case ObjectMode.FillTile:
                    tilemode.OnMouseDownFill(e);
                    break;

                case ObjectMode.Overlay:
                    overlayMode.OnMouseDown(e);
                    break;

                case ObjectMode.OverlayAnimation:
                    overlayAnimationMode.OnMouseDown(e);
                    break;

                case ObjectMode.Exits:
                    exitmode.onMouseDown(e);
                    break;

                case ObjectMode.OWDoor:
                    doorMode.OnMouseDown(e);
                    break;

                case ObjectMode.Entrances:
                    entranceMode.onMouseDown(e);
                    break;

                case ObjectMode.Itemmode:
                    itemMode.onMouseDown(e);
                    break;

                case ObjectMode.Spritemode:
                    spriteMode.onMouseDown(e);
                    break;

                case ObjectMode.Flute:
                    transportMode.onMouseDown(e);
                    break;

                case ObjectMode.Gravestone:
                    gravestoneMode.onMouseDown(e);
                    break;

                case ObjectMode.Notemode:
                    noteMode.onMouseDown(e);
                    break;
            }

            InvalidateHighEnd();

            base.OnMouseDown(e);
        }

        // TODO: Switch statements.
        private unsafe void onMouseUp(object? sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Middle)
            {
                pan = false;
            }

            owForm.objCombobox.Items.Clear();
            owForm.objCombobox.Text = string.Empty;
            owForm.objCombobox.SelectedIndexChanged -= ObjCombobox_SelectedIndexChangedSprite;
            owForm.objCombobox.SelectedIndexChanged -= ObjCombobox_SelectedIndexChangedItem;
            string text = "Selected object: ";

            if (selectedMode == ObjectMode.Tile || selectedMode == ObjectMode.FillTile)
            {
                tilemode.OnMouseUp(e);

                text = "Selected Tile: " + selectedTile[0].ToString("X4") + "   Selected Map " + ow.AllMaps[selectedMap].ParentID.ToString("X2");

                owForm.SetSelectedObjectLabels(
                        selectedTile[0].ToString("X4"),
                        (e.X / 16).ToString("X2"),
                        (e.Y / 16).ToString("X2"));
            }
            else if (selectedMode == ObjectMode.Overlay)
            {
                text += "Overlay";

                owForm.SetSelectedObjectLabels(
                        selectedTile[0].ToString("X4"),
                        (e.X / 16).ToString("X2"),
                        (e.Y / 16).ToString("X2"));

                overlayMode.OnMouseUp(e);
            }
            else if (selectedMode == ObjectMode.OverlayAnimation)
            {
                text += "Overlay Animation";

                owForm.SetSelectedObjectLabels(string.Empty, string.Empty, string.Empty);

                overlayAnimationMode.OnMouseUp(e);
            }
            else if (selectedMode == ObjectMode.Exits)
            {
                text += "Exit";

                exitmode.onMouseUp(e);

                if (exitmode.lastselectedExit != null)
                {
                    owForm.SetSelectedObjectLabels(
                        exitmode.lastselectedExit.MapID,
                        exitmode.lastselectedExit.PlayerX,
                        exitmode.lastselectedExit.PlayerY);
                } 
            }
            else if (selectedMode == ObjectMode.OWDoor)
            {
                text += "Door";

                owForm.SetSelectedObjectLabels(string.Empty, string.Empty, string.Empty);

                //doorMode.onMouseUp(e);
            }
            else if (selectedMode == ObjectMode.Entrances)
            {
                text += "Entrance";

                entranceMode.onMouseUp(e);

                if (entranceMode.lastselectedEntrance != null)
                {
                    owForm.SetSelectedObjectLabels(
                        entranceMode.lastselectedEntrance.EntranceID,
                        entranceMode.lastselectedEntrance.X,
                        entranceMode.lastselectedEntrance.Y);
                }  
            }
            else if (selectedMode == ObjectMode.Itemmode)
            {
                text += "Item";

                itemMode.onMouseUp(e);

                if (itemMode.lastselectedItem != null)
                {
                    owForm.SetSelectedObjectLabels(
                        itemMode.lastselectedItem.ID,
                        itemMode.lastselectedItem.X,
                        itemMode.lastselectedItem.Y);

                    owForm.objCombobox.Items.AddRange(ItemsNames.name);

                    if ((itemMode.lastselectedItem.ID & 0x80) == 0x80)
                    {
                        owForm.objCombobox.SelectedIndex = (23 + ((itemMode.lastselectedItem.ID - 0x80) / 2));
                    }
                    else
                    {
                        owForm.objCombobox.SelectedIndex = itemMode.lastselectedItem.ID;
                    }

                    owForm.objCombobox.SelectedIndexChanged += ObjCombobox_SelectedIndexChangedItem;
                }
            }
            else if (selectedMode == ObjectMode.Spritemode)
            {
                text += "Sprite";

                spriteMode.onMouseUp(e);

                if (spriteMode.lastselectedSprite != null)
                {
                    owForm.SetSelectedObjectLabels(
                        spriteMode.lastselectedSprite.id,
                        spriteMode.lastselectedSprite.x,
                        spriteMode.lastselectedSprite.y);
                    owForm.objCombobox.Items.AddRange(Sprites_Names.name);
                    owForm.objCombobox.SelectedIndex = spriteMode.lastselectedSprite.id;

                    owForm.objCombobox.SelectedIndexChanged += ObjCombobox_SelectedIndexChangedSprite;
                }
            }
            else if (selectedMode == ObjectMode.Flute)
            {
                text += "Transport";

                transportMode.onMouseUp(e);

                if (transportMode.lastselectedTransport != null)
                {
                    owForm.SetSelectedObjectLabels(
                        transportMode.lastselectedTransport.MapID,
                        transportMode.lastselectedTransport.playerX,
                        transportMode.lastselectedTransport.playerY);
                }
            }
            else if (selectedMode == ObjectMode.Gravestone)
            {
                text += "Grave";

                gravestoneMode.OnMouseUp(e);

                if (gravestoneMode.selectedGrave != null)
                {
                    owForm.SetSelectedObjectLabels(
                        gravestoneMode.selectedGrave.UniqueID,
                        gravestoneMode.selectedGrave.XTilePos,
                        gravestoneMode.selectedGrave.YTilePos);
                }
            }
            else if (selectedMode == ObjectMode.Notemode)
            {
                text += "Note";

                noteMode.onMouseUp(e);

                if (noteMode.selectedNote != null)
                {
                    owForm.SetSelectedObjectLabels(
                            noteMode.selectedNote.ID,
                            noteMode.selectedNote.x,
                            noteMode.selectedNote.y);
                }
            }

            owForm.objectGroupbox.Text = text;
            InvalidateHighEnd();
        }

        private void ObjCombobox_SelectedIndexChangedSprite(object? sender, EventArgs e)
        {
            spriteMode.lastselectedSprite.id = (byte)owForm.objCombobox.SelectedIndex;
            spriteMode.lastselectedSprite.name = owForm.objCombobox.Text;

            InvalidateHighEnd();
        }

        private void InvalidateHighEnd()
        {
            if (lowEndMode)
            {
                int x = ow.AllMaps[selectedMap].ParentID % 8;
                int y = ow.AllMaps[selectedMap].ParentID / 8;
                switch (ow.AllMaps[ow.AllMaps[selectedMap].ParentID].AreaSize)
                {
                    case AreaSizeEnum.SmallArea:
                    default:
                        Invalidate(new Rectangle(x * 512, y * 512, 512, 512));
                        break;

                    case AreaSizeEnum.LargeArea:
                        Invalidate(new Rectangle(x * 512, y * 512, 1024, 1024));
                        break;

                    case AreaSizeEnum.WideArea:
                        Invalidate(new Rectangle(x * 512, y * 512, 1024, 512));
                        break;

                    case AreaSizeEnum.TallArea:
                        Invalidate(new Rectangle(x * 512, y * 512, 512, 1024));
                        break;
                }
            }
            else
            {
                Invalidate(
                    new Rectangle(
                        owForm.splitContainer1.Panel2.HorizontalScroll.Value,
                        owForm.splitContainer1.Panel2.VerticalScroll.Value,
                        owForm.splitContainer1.Panel2.Width,
                        owForm.splitContainer1.Panel2.Height)
                );
            }
        }

        private void ObjCombobox_SelectedIndexChangedItem(object? sender, EventArgs e)
        {
            byte id = (byte)owForm.objCombobox.SelectedIndex;
            if (owForm.objCombobox.SelectedIndex >= 23)
            {
                id = (byte)(((owForm.objCombobox.SelectedIndex - 23) * 2) + 0x80);
            }

            itemMode.lastselectedItem.ID = id;
            itemMode.SendItemData(itemMode.lastselectedItem);
            InvalidateHighEnd();
        }

        private void onMouseMove(object? sender, MouseEventArgs e)
        {
            if (pan)
            {
                scrollingPoint = mainForm.PointToClient(Cursor.Position); // use mainform since it doesn't scroll!

                //calculate the difference between scrollingpoint and starting point here
                Point panPoint = new Point((scrollingPoint.X - startingPoint.X), (scrollingPoint.Y - startingPoint.Y));
                //startingPoint = scrollingPoint; // update it every frames because of scrollbar that value will increase expotentially
                HScrollProperties hScroll = mainForm.overworldEditor.splitContainer1.Panel2.HorizontalScroll;
                VScrollProperties vScroll = mainForm.overworldEditor.splitContainer1.Panel2.VerticalScroll;

                if (hScroll.Value >= 0 && hScroll.Value < hScroll.Maximum)
                {
                    int tempValue = startpanPoint.X - (panPoint.X);
                    tempValue = tempValue.Clamp(0, hScroll.Maximum);
                    hScroll.Value = tempValue;
                }

                if (vScroll.Value >= 0 && vScroll.Value < vScroll.Maximum)
                {
                    int tempValue = startpanPoint.Y - (panPoint.Y);
                    tempValue = tempValue.Clamp(0, vScroll.Maximum);
                    vScroll.Value = tempValue;
                }

                //this.InvalidateHighEnd();

                return; // prevent running extra code
            }

            switch (selectedMode)
            {
                case ObjectMode.Tile:
                case ObjectMode.FillTile:
                    tilemode.OnMouseMove(e);
                    break;

                case ObjectMode.Overlay:
                    overlayMode.OnMouseMove(e);
                    break;

                case ObjectMode.OverlayAnimation:
                    overlayAnimationMode.OnMouseMove(e);
                    break;

                case ObjectMode.Exits:
                    exitmode.onMouseMove(e);
                    break;

                case ObjectMode.OWDoor:
                    doorMode.onMouseMove(e);
                    break;

                case ObjectMode.Entrances:
                    entranceMode.onMouseMove(e);
                    break;

                case ObjectMode.Itemmode:
                    itemMode.onMouseMove(e);
                    break;

                case ObjectMode.Spritemode:
                    spriteMode.onMouseMove(e);
                    break;

                case ObjectMode.Flute:
                    transportMode.onMouseMove(e);
                    break;

                case ObjectMode.Gravestone:
                    gravestoneMode.OnMouseMove(e);
                    break;

                case ObjectMode.Notemode:
                    noteMode.onMouseMove(e);
                    break;
            }

            InvalidateHighEnd();
        }

        public void Undo()
        {
            if (!NetZS.connected)
            {
                tilemode.Undo();
                InvalidateHighEnd();
            }
        }

        public void Redo()
        {
            if (!NetZS.connected)
            {
                tilemode.Redo();
                InvalidateHighEnd();
            }
        }

        public override void paste()
        {
            switch (selectedMode)
            {
                case ObjectMode.Tile:
                case ObjectMode.FillTile:
                    tilemode.Paste();
                    break;

                case ObjectMode.Overlay:
                    //this.overlayMode.Paste();
                    break;

                case ObjectMode.Exits:
                    exitmode.Paste();
                    break;

                case ObjectMode.OWDoor:
                    //this.doorMode.Paste();
                    break;

                case ObjectMode.Entrances:
                    entranceMode.Paste();
                    break;

                case ObjectMode.Itemmode:
                    itemMode.Paste();
                    break;

                case ObjectMode.Spritemode:
                    spriteMode.Paste();
                    break;

                case ObjectMode.Flute:
                    //this.transportMode.Paste();
                    break;

                case ObjectMode.Gravestone:
                    //this.gravestoneMode.Paste();
                    break;
            }

            InvalidateHighEnd();
        }

        public override void copy()
        {
            switch (selectedMode)
            {
                case ObjectMode.Tile:
                case ObjectMode.FillTile:
                    tilemode.Copy();
                    break;

                case ObjectMode.Overlay:
                    //this.overlayMode.Copy();
                    break;

                case ObjectMode.Exits:
                    exitmode.Copy();
                    break;

                case ObjectMode.OWDoor:
                    //this.doorMode.Copy();
                    break;

                case ObjectMode.Entrances:
                    entranceMode.Copy();
                    break;

                case ObjectMode.Itemmode:
                    itemMode.Copy();
                    break;

                case ObjectMode.Spritemode:
                    spriteMode.Copy();
                    break;

                case ObjectMode.Flute:
                    //this.transportMode.Copy();
                    break;

                case ObjectMode.Gravestone:
                    //this.gravestoneMode.Copy();
                    break;
            }

            InvalidateHighEnd();
        }

        public override void cut()
        {
            switch (selectedMode)
            {
                case ObjectMode.Tile:
                case ObjectMode.FillTile:
                    //this.tilemode.Cut();
                    break;

                case ObjectMode.Overlay:
                    //this.overlayMode.Cut();
                    break;

                case ObjectMode.Exits:
                    exitmode.Cut();
                    break;

                case ObjectMode.OWDoor:
                    //this.doorMode.Cut();
                    break;

                case ObjectMode.Entrances:
                    entranceMode.Cut();
                    break;

                case ObjectMode.Itemmode:
                    itemMode.Cut();
                    break;

                case ObjectMode.Spritemode:
                    spriteMode.Cut();
                    break;

                case ObjectMode.Flute:
                    //this.transportMode.Cut();
                    break;

                case ObjectMode.Gravestone:
                    //this.gravestoneMode.Cut();
                    break;
            }

            InvalidateHighEnd();
        }

        /// <summary>
        ///     Creates a map32 tile map and saves the overworld tiles in the rom.
        /// </summary>
        /// <returns> True if saving failed. For example if the unique tile32 limit was passed. </returns>
        public bool SaveTiles()
        {
            if (!ow.CreateTile32Tilemap())
            {
                ow.Save32Tiles();
                //this.ow.savemapstorom();
                ow.SaveMap16Tiles();

                return false;
            }

            return true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);

            Graphics g = e.Graphics;

            ColorMatrix cm = new ColorMatrix();
            ImageAttributes ia = new ImageAttributes();
            cm.Matrix33 = 0.50f;
            cm.Matrix22 = 2f;
            ia.SetColorMatrix(cm);
            g.CompositingMode = CompositingMode.SourceCopy;
            g.CompositingQuality = CompositingQuality.HighSpeed;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;

            if (!initialized)
            {
                return;
            }

            int x = 0;
            int y = 0;

            for (int i = ow.WorldOffset; i < 0x40 + ow.WorldOffset; i++)
            {
                if (i <= 0x9F)
                {
                    ushort subscreenOverlay = ow.AllMaps[i].SubscreenOverlay;

                    g.CompositingMode = CompositingMode.SourceCopy; // Why over?

#warning MEMORY LEAK
                    g.FillRectangle(new SolidBrush(Palettes.OverworldBackgroundPalette[ow.AllMaps[i].ParentID]), new RectangleF(x * 512, y * 512, 512, 512));

                    // Draw the base image (either a BG color or tilemap like the pyramid BG).
                    if (mainForm.overworldOverlayVisibleToolStripMenuItem.Checked)
                    {
                        // everything that is not these 3 should be drawn on top.
                        // 0x95 is the sky BG, 0x96 is the pyramid BG, and 0x9C is the lava BG.
                        if (subscreenOverlay == 0x95 || subscreenOverlay == 0x96 || subscreenOverlay == 0x9C)
                        {
                            g.DrawImage(ow.AllMaps[subscreenOverlay].GFXBitmap, new PointF(x * 512, y * 512));
                        }
                    }

                    g.CompositingMode = CompositingMode.SourceOver;
                    // Draw the actual tile maps.
                    g.DrawImage(ow.AllMaps[i].GFXBitmap, new PointF(x * 512, y * 512));

                    // Draw any subscreen overlays that go on top.
                    if (mainForm.overworldOverlayVisibleToolStripMenuItem.Checked)
                    {
                        // everything that is not these 3 should be drawn on top.
                        // 0x95 is the sky BG, 0x96 is the pyramid BG, and 0x9C is the lava BG.
                        // 0x93 is the second triforce room, 0x94 is the second master sword/ bridge area, 0x97 is the first fog, 0x9D is the second fog, 0x9E is the tree canopy, 0x9F is the rain.
                        if (subscreenOverlay != 0x95 && subscreenOverlay != 0x96 && subscreenOverlay != 0x9C && subscreenOverlay < 0xA0)
                        {
                            g.DrawImage(ow.AllMaps[subscreenOverlay].GFXBitmap, new Rectangle(x * 512, y * 512, 512, 512), 0, 0, 512, 512, GraphicsUnit.Pixel, ia);
                        }
                    }
                }

                x++;
                if (x >= 8)
                {
                    x = 0;
                    y++;
                }
            }

            g.CompositingMode = CompositingMode.SourceOver;

            int MouseRealXScaled = (mouseX_Real / 16);
            int MouseRealYScaled = (mouseY_Real / 16);

            if (selecting)
            {
                int leftMost = globalmouseTileDownX <= MouseRealXScaled ? globalmouseTileDownX : MouseRealXScaled;
                int topMost = globalmouseTileDownY <= MouseRealYScaled ? globalmouseTileDownY : MouseRealYScaled;
                g.DrawRectangle(Pens.White, new Rectangle(leftMost * 16, topMost * 16, Math.Abs(((MouseRealXScaled - globalmouseTileDownX) * 16) + 16), Math.Abs(((MouseRealYScaled - globalmouseTileDownY) * 16) + 16)));
            }

            if (selectedMode == ObjectMode.OWDoor || selectedMode == ObjectMode.Tile)
            {
                g.DrawImage(tilesgfxBitmap, new Rectangle(MouseRealXScaled * 16, MouseRealYScaled * 16, selectedTileSizeX * 16, (selectedTile.Length / selectedTileSizeX) * 16), 0, 0, selectedTileSizeX * 16, (selectedTile.Length / selectedTileSizeX) * 16, GraphicsUnit.Pixel, ia);
                g.DrawRectangle(Pens.LightGreen, new Rectangle(MouseRealXScaled * 16, MouseRealYScaled * 16, selectedTileSizeX * 16, (selectedTile.Length / selectedTileSizeX) * 16));
            }

            if (showLinkCamera)
            {
                int my = (ow.AllMaps[mapHover].ParentID) / 8;
                int mx = (ow.AllMaps[mapHover].ParentID) - (my * 8);
                int camX = mouseX_Real - (mx * 512) - 120;
                int camY = mouseY_Real - (my * 512) - 104;

                int maxSizeX = 512;
                int maxSizeY = 512;

                switch (ow.AllMaps[ow.AllMaps[mapHover].ParentID].AreaSize)
                {
                    case AreaSizeEnum.LargeArea:
                        maxSizeX = 1024;
                        maxSizeY = 1024;
                        break;

                    case AreaSizeEnum.WideArea:
                        maxSizeX = 1024;
                        break;

                    case AreaSizeEnum.TallArea:
                        maxSizeY = 1024;
                        break;
                }

                if (camX + 256 >= maxSizeX)
                {
                    camX = maxSizeX - 256;
                }
                if (camX < 0)
                {
                    camX = 0;
                }

                if ((camY + 224) >= maxSizeY)
                {
                    camY = maxSizeY - 224;
                }
                if (camY < 0)
                {
                    camY = 0;
                }

                g.DrawRectangle(Constants.CameraPen, new Rectangle(camX + (mx * 512), camY + (my * 512), 256, 224));
            }

            int offset = 0;
            if (selectedMap >= 0x40 && selectedMap < 0x80)
            {
                offset = 0x40;
            }
            else if (selectedMap >= 0x80)
            {
                offset = 0x80;
            }

            if ((mapHover + offset) < ow.AllMaps.Length)
            {
                int parentID = ow.AllMaps[mapHover + offset].ParentID;
                int my = (parentID - offset) / 8;
                int mx = (parentID - offset) - (my * 8);

                int maxSizeX = 512;
                int maxSizeY = 512;

                switch (ow.AllMaps[parentID].AreaSize)
                {
                    case AreaSizeEnum.LargeArea:
                        maxSizeX = 1024;
                        maxSizeY = 1024;
                        break;

                    case AreaSizeEnum.WideArea:
                        maxSizeX = 1024;
                        break;

                    case AreaSizeEnum.TallArea:
                        maxSizeY = 1024;
                        break;
                }

                // This is what draws the orange overworld area boxes.
                g.DrawRectangle(Pens.Orange, new Rectangle(mx * 512, my * 512, maxSizeX, maxSizeY));
            }

            if (showExits)
            {
                exitmode.Draw(g);
            }

            if (showEntrances)
            {
                entranceMode.Draw(g);
            }

            if (showItems)
            {
                itemMode.Draw(g);
            }

            // TODO: Only draw the graves on the LW for now but this should be changed later.
            if (ow.WorldOffset == 0)
            {
                gravestoneMode.Draw(g);
            }

            if (showSprites)
            {
                spriteMode.Draw(g);
            }

            if (showFlute)
            {
                transportMode.Draw(g);
            }

            if (showOverlayText)
            {
                noteMode.Draw(g);
            }

            if (entrancePreview)
            {
                if (selectedMode == ObjectMode.Entrances)
                {
                    if (entranceMode.selectedEntrance != null)
                    {
                        g.DrawImage(owForm.tmpPreviewBitmap, entranceMode.selectedEntrance.X + 16, entranceMode.selectedEntrance.Y + 16);
                    }
                }
                else if (selectedMode == ObjectMode.Exits)
                {
                    if (exitmode.selectedExit != null)
                    {
                        g.DrawImage(owForm.tmpPreviewBitmap, exitmode.selectedExit.PlayerX + 16, exitmode.selectedExit.PlayerY + 16);
                    }
                }
            }

            if (owForm.showUsedTile32)
            {
                foreach (T32UniqueCounter t32 in mainForm.tilesToDraw)
                {
                    byte alpha = (byte)(40 + t32.count);
                    int offsetx = 0;
                    if (t32.x >= 8192)
                    {
                        //SW
                        if (ow.WorldOffset != 0x80)
                        {
                            continue;
                        }

                        offsetx = 8192;
                    }
                    else if (t32.x >= 4096)
                    {
                        // DW
                        if (ow.WorldOffset != 0x40)
                        {
                            continue;
                        }

                        offsetx = 4096;
                    }
                    else
                    {
                        // LW
                        if (ow.WorldOffset != 0)
                        {
                            continue;
                        }

                        offsetx = 0;
                    }

                    if (alpha >= 160)
                    {
                        alpha = 160;
                    }

                    if (t32.count == 1)
                    {
#warning MEMORY LEAK
                        g.FillRectangle(new SolidBrush(Color.FromArgb(150, 55, 255, 0)), new Rectangle(t32.x - offsetx, t32.y, 32, 32));
                    }
                    else if (t32.count <= 5)
                    {
#warning MEMORY LEAK
                        g.FillRectangle(new SolidBrush(Color.FromArgb(150, 255, 255, 0)), new Rectangle(t32.x - offsetx, t32.y, 32, 32));
                    }
                    else
                    {
#warning MEMORY LEAK
                        g.FillRectangle(new SolidBrush(Color.FromArgb(alpha, 255, 0, 0)), new Rectangle(t32.x - offsetx, t32.y, 32, 32));
                    }
                }
            }

            if (selectedMode == ObjectMode.Overlay)
            {
                int mid = ow.AllMaps[selectedMap].ParentID;

                if (mid < ow.AllOverlays.Length)
                {
                    int msy = (ow.AllMaps[selectedMap].ParentID - ow.WorldOffset) / 8;
                    int msx = (ow.AllMaps[selectedMap].ParentID - ow.WorldOffset) - (msy * 8);
                    if (showOverlayText)
                    {
                        drawText(g, (msx * 512) + 4, (msy * 512) + 64, "Selected Map : " + selectedMap.ToString("X2"));
                        drawText(g, (msx * 512) + 4, (msy * 512) + 80, "Selected Map PARENT : " + ow.AllMaps[selectedMap].ParentID.ToString("X2"));
                        drawText(g, (msx * 512) + 4, (msy * 512) + 4, "use ctrl key + click to delete overlay tiles");
                    }

                    for (int i = 0; i < ow.AllOverlays[mid].TileDataList.Count; i++)
                    {
                        int xo = ow.AllOverlays[mid].TileDataList[i].x * 16;
                        int yo = ow.AllOverlays[mid].TileDataList[i].y * 16;
                        int to = ow.AllOverlays[mid].TileDataList[i].tileId;
                        int toy = (to / 8) * 16;
                        int tox = (to % 8) * 16;
                        g.DrawImage(GFX.mapblockset16Bitmap, new Rectangle((msx * 512) + xo, (msy * 512) + yo, 16, 16), new Rectangle(tox, toy, 16, 16), GraphicsUnit.Pixel);

                        // g.DrawImage(GFX.currentOWgfx16Bitmap, new Rectangle(0, 0, 64, 64), new Rectangle(0, 0, 64, 64), GraphicsUnit.Pixel);
                        byte detect = compareTilePos(ow.AllOverlays[mid].TileDataList[i], ow.AllOverlays[mid].TileDataList.ToArray());

                        if (detect == 0)
                        {
                            g.DrawRectangle(Pens.White, new Rectangle((msx * 512) + xo, (msy * 512) + yo, (msx * 512) + 16, (msy * 512) + 16));
                        }

                        if ((detect & 0x01) != 0x01)
                        {
                            g.DrawLine(Pens.White, (msx * 512) + xo, (msy * 512) + yo, (msx * 512) + xo, (msy * 512) + yo + 16);
                        }

                        if ((detect & 0x02) != 0x02)
                        {
                            g.DrawLine(Pens.White, (msx * 512) + xo, (msy * 512) + yo, (msx * 512) + xo + 16, (msy * 512) + yo);
                        }

                        if ((detect & 0x04) != 0x04)
                        {
                            g.DrawLine(Pens.White, (msx * 512) + xo + 16, (msy * 512) + yo, (msx * 512) + xo + 16, (msy * 512) + yo + 16);
                        }

                        if ((detect & 0x08) != 0x08)
                        {
                            g.DrawLine(Pens.White, (msx * 512) + xo, (msy * 512) + yo + 16, (msx * 512) + xo + 16, (msy * 512) + yo + 16);
                        }
                    }
                }

                g.DrawImage(tilesgfxBitmap, new Rectangle((mouseX_Real / 16) * 16, (mouseY_Real / 16) * 16, selectedTileSizeX * 16, (selectedTile.Length / selectedTileSizeX) * 16), 0, 0, selectedTileSizeX * 16, (selectedTile.Length / selectedTileSizeX) * 16, GraphicsUnit.Pixel, ia);
                g.DrawRectangle(Pens.LightGreen, new Rectangle((mouseX_Real / 16) * 16, (mouseY_Real / 16) * 16, selectedTileSizeX * 16, (selectedTile.Length / selectedTileSizeX) * 16));

                drawText(g, 4, 24, globalmouseTileDownX.ToString());
                drawText(g, 4, 48, globalmouseTileDownY.ToString());
            }
            else if (selectedMode == ObjectMode.OverlayAnimation)
            {
                int mid = ow.AllMaps[selectedMap].ParentID;
                int msy = (ow.AllMaps[selectedMap].ParentID - ow.WorldOffset) / 8;
                int msx = (ow.AllMaps[selectedMap].ParentID - ow.WorldOffset) - (msy * 8);
                if (showOverlayText)
                {
                    drawText(g, (msx * 512) + 4, (msy * 512) + 96, "use mouse wheel to change frame");
                    drawText(g, (msx * 512) + 4, (msy * 512) + 32, "use shift key to display the whole animation");
                    drawText(g, (msx * 512) + 4, (msy * 512) + 64, "Selected Frame (dec) : " + overlayAnimationMode.selectedFrame);
                    drawText(g, (msx * 512) + 4, (msy * 512) + 80, "Selected Map PARENT : " + ow.AllMaps[selectedMap].ParentID.ToString("X2"));
                    drawText(g, (msx * 512) + 4, (msy * 512) + 4, "use ctrl key + click to delete overlay tiles");
                }

#warning MEMORY LEAK
                using Pen p2 = new Pen(new SolidBrush(Color.FromArgb(255, 0, 0, 255)));
                if (overlayAnimationMode.selectedFrame != 0 || ModifierKeys == Keys.Shift)
                {
                    if (ModifierKeys == Keys.Shift)
                    {
                        for (int j = 0; j < ow.AllAnimationOverlays[mid].FramesList.Length; j++)
                        {
                            for (int i = 0; i < ow.AllAnimationOverlays[mid].FramesList[j].Count; i++)
                            {
                                int xo = ow.AllAnimationOverlays[mid].FramesList[j][i].x * 16;
                                int yo = ow.AllAnimationOverlays[mid].FramesList[j][i].y * 16;
                                int to = ow.AllAnimationOverlays[mid].FramesList[j][i].tileId;
                                int toy = (to / 8) * 16;
                                int tox = (to % 8) * 16;
                                g.DrawImage(GFX.mapblockset16Bitmap, new Rectangle((msx * 512) + xo, (msy * 512) + yo, 16, 16), tox, toy, 16, 16, GraphicsUnit.Pixel, ia);
                            }
                        }
                    }
                    else
                    {
#warning MEMORY LEAK
                        using Pen p = new Pen(new SolidBrush(Color.FromArgb(64, 0, 0, 255)));
                        for (int i = 0; i < ow.AllAnimationOverlays[mid].FramesList[overlayAnimationMode.selectedFrame - 1].Count; i++)
                        {
                            int xo = ow.AllAnimationOverlays[mid].FramesList[overlayAnimationMode.selectedFrame - 1][i].x * 16;
                            int yo = ow.AllAnimationOverlays[mid].FramesList[overlayAnimationMode.selectedFrame - 1][i].y * 16;
                            int to = ow.AllAnimationOverlays[mid].FramesList[overlayAnimationMode.selectedFrame - 1][i].tileId;
                            int toy = (to / 8) * 16;
                            int tox = (to % 8) * 16;
                            g.DrawImage(GFX.mapblockset16Bitmap, new Rectangle((msx * 512) + xo, (msy * 512) + yo, 16, 16), tox, toy, 16, 16, GraphicsUnit.Pixel, ia);

                            // g.DrawImage(GFX.currentOWgfx16Bitmap, new Rectangle(0, 0, 64, 64), new Rectangle(0, 0, 64, 64), GraphicsUnit.Pixel);
                            byte detect = compareTilePos(ow.AllAnimationOverlays[mid].FramesList[overlayAnimationMode.selectedFrame - 1][i], ow.AllAnimationOverlays[mid].FramesList[overlayAnimationMode.selectedFrame - 1].ToArray());

                            if (detect == 0)
                            {
                                g.DrawRectangle(p, new Rectangle((msx * 512) + xo, (msy * 512) + yo, (msx * 512) + 16, (msy * 512) + 16));
                            }

                            if ((detect & 0x01) != 0x01)
                            {
                                g.DrawLine(p, (msx * 512) + xo, (msy * 512) + yo, (msx * 512) + xo, (msy * 512) + yo + 16);
                            }

                            if ((detect & 0x02) != 0x02)
                            {
                                g.DrawLine(p, (msx * 512) + xo, (msy * 512) + yo, (msx * 512) + xo + 16, (msy * 512) + yo);
                            }

                            if ((detect & 0x04) != 0x04)
                            {
                                g.DrawLine(p, (msx * 512) + xo + 16, (msy * 512) + yo, (msx * 512) + xo + 16, (msy * 512) + yo + 16);
                            }

                            if ((detect & 0x08) != 0x08)
                            {
                                g.DrawLine(p, (msx * 512) + xo, (msy * 512) + yo + 16, (msx * 512) + xo + 16, (msy * 512) + yo + 16);
                            }
                        }
                    }
                }

                for (int i = 0; i < ow.AllAnimationOverlays[mid].FramesList[overlayAnimationMode.selectedFrame].Count; i++)
                {
                    int xo = ow.AllAnimationOverlays[mid].FramesList[overlayAnimationMode.selectedFrame][i].x * 16;
                    int yo = ow.AllAnimationOverlays[mid].FramesList[overlayAnimationMode.selectedFrame][i].y * 16;
                    int to = ow.AllAnimationOverlays[mid].FramesList[overlayAnimationMode.selectedFrame][i].tileId;
                    int toy = (to / 8) * 16;
                    int tox = (to % 8) * 16;
                    g.DrawImage(GFX.mapblockset16Bitmap, new Rectangle((msx * 512) + xo, (msy * 512) + yo, 16, 16), new Rectangle(tox, toy, 16, 16), GraphicsUnit.Pixel);

                    // g.DrawImage(GFX.currentOWgfx16Bitmap, new Rectangle(0, 0, 64, 64), new Rectangle(0, 0, 64, 64), GraphicsUnit.Pixel);
                    byte detect = compareTilePos(ow.AllAnimationOverlays[mid].FramesList[overlayAnimationMode.selectedFrame][i], ow.AllAnimationOverlays[mid].FramesList[overlayAnimationMode.selectedFrame].ToArray());

                    if (detect == 0)
                    {
                        g.DrawRectangle(p2, new Rectangle((msx * 512) + xo, (msy * 512) + yo, (msx * 512) + 16, (msy * 512) + 16));
                    }

                    if ((detect & 0x01) != 0x01)
                    {
                        g.DrawLine(p2, (msx * 512) + xo, (msy * 512) + yo, (msx * 512) + xo, (msy * 512) + yo + 16);
                    }

                    if ((detect & 0x02) != 0x02)
                    {
                        g.DrawLine(p2, (msx * 512) + xo, (msy * 512) + yo, (msx * 512) + xo + 16, (msy * 512) + yo);
                    }

                    if ((detect & 0x04) != 0x04)
                    {
                        g.DrawLine(p2, (msx * 512) + xo + 16, (msy * 512) + yo, (msx * 512) + xo + 16, (msy * 512) + yo + 16);
                    }

                    if ((detect & 0x08) != 0x08)
                    {
                        g.DrawLine(p2, (msx * 512) + xo, (msy * 512) + yo + 16, (msx * 512) + xo + 16, (msy * 512) + yo + 16);
                    }
                }

                g.DrawImage(tilesgfxBitmap, new Rectangle((mouseX_Real / 16) * 16, (mouseY_Real / 16) * 16, selectedTileSizeX * 16, (selectedTile.Length / selectedTileSizeX) * 16), 0, 0, selectedTileSizeX * 16, (selectedTile.Length / selectedTileSizeX) * 16, GraphicsUnit.Pixel, ia);
                g.DrawRectangle(Pens.LightGreen, new Rectangle((mouseX_Real / 16) * 16, (mouseY_Real / 16) * 16, selectedTileSizeX * 16, (selectedTile.Length / selectedTileSizeX) * 16));

                drawText(g, 4, 24, globalmouseTileDownX.ToString());
                drawText(g, 4, 48, globalmouseTileDownY.ToString());
            }

            // This is the logic that determines how to highlight tiles when right clicking the tile16 box.
            if (owForm.highlightedTile16)
            {
                // Even though this only says the selected map it still shows it on all maps. No clue why but thats the way I wanted it to work anyway.
                for (int j = 0; j < ow.AllMaps[selectedMap].TilesUsed.Length; j++)
                {
                    int tileX = j % 512;
                    int tileY = j / 512;

                    if (ow.AllMaps[selectedMap].TilesUsed[tileX, tileY] == selectedTile[0])
                    {
#warning MEMORY LEAK
                        g.FillRectangle(new SolidBrush(Color.FromArgb(80, 150, 0, 210)), new Rectangle(tileX * 16, tileY * 16, 16, 16));
                    }
                }
            }

            if (owForm.gridDisplay != 0)
            {
                int gridSizeX = 512;
                int gridSizeY = 512;
                
                switch (ow.AllMaps[ow.AllMaps[mapHover].ParentID].AreaSize)
                {
                    case AreaSizeEnum.LargeArea:
                        gridSizeX = 1024;
                        gridSizeY = 1024;
                        break;

                    case AreaSizeEnum.WideArea:
                        gridSizeX = 1024;
                        break;

                    case AreaSizeEnum.TallArea:
                        gridSizeY = 1024;
                        break;
                }

                int relativeMap = mapHover % 0x40;

                x = ow.AllMaps[relativeMap].ParentID % 8;
                y = ow.AllMaps[relativeMap].ParentID / 8;

                for (int gx = 0; gx < (gridSizeX / owForm.gridDisplay); gx++)
                {
                    g.DrawLine(Constants.ThirdWhitePen1,
                        new Point((x * 512) + (gx * owForm.gridDisplay), y * 512),
                        new Point((x * 512) + (gx * owForm.gridDisplay), (y * 512) + gridSizeY));
                }

                for (int gy = 0; gy < (gridSizeY / owForm.gridDisplay); gy++)
                {
                    g.DrawLine(Constants.ThirdWhitePen1,
                        new Point((x * 512), (y * 512) + (gy * owForm.gridDisplay)),
                        new Point((x * 512) + gridSizeX, (y * 512) + (gy * owForm.gridDisplay)));
                }
            }

            g.CompositingMode = CompositingMode.SourceCopy;
            //hideText = false;
        }

        // 0 = none
        // 1 = left
        // 2 = up
        // 4 = right
        // 8 = bottom
        public byte compareTilePos(TilePos tpc, TilePos[] tpa)
        {
            byte detected = 0;
            foreach (TilePos t in tpa)
            {
                if (t.x == tpc.x - 1 && t.y == tpc.y)
                {
                    detected |= 1;
                }
                else if (t.x == tpc.x + 1 && t.y == tpc.y)
                {
                    detected |= 4;
                }
                else if (t.x == tpc.x && t.y == tpc.y - 1)
                {
                    detected |= 2;
                }
                else if (t.x == tpc.x && t.y == tpc.y + 1)
                {
                    detected |= 8;
                }
                else if (t.x == tpc.x && t.y == tpc.y)
                {
                    detected |= 0x80;
                }
            }

            return detected;
        }

        public TilePos compareTilePosT(TilePos tpc, TilePos[] tpa)
        {
            foreach (TilePos t in tpa)
            {
                if (t.x == tpc.x && t.y == tpc.y)
                {
                    return t;
                }
            }

            return null;
        }

        public void ReLoadPalettes()
        {
            ow.AllMaps[selectedMap].LoadPalette();
        }

        public override void deleteSelected()
        {
            switch (selectedMode)
            {
                case ObjectMode.Tile:
                case ObjectMode.FillTile:
                    //this.tilemode.Delete();
                    break;

                case ObjectMode.Overlay:
                    //this.overlayMode.Delete();
                    break;

                case ObjectMode.Exits:
                    exitmode.Delete();
                    break;

                case ObjectMode.OWDoor:
                    //this.doorMode.Delete();
                    break;

                case ObjectMode.Entrances:
                    entranceMode.Delete();
                    break;

                case ObjectMode.Itemmode:
                    itemMode.Delete();
                    break;

                case ObjectMode.Spritemode:
                    spriteMode.Delete();
                    break;

                case ObjectMode.Flute:
                    //this.transportMode.Delete();
                    break;

                case ObjectMode.Gravestone:
                    //this.gravestoneMode.Delete();
                    break;

                case ObjectMode.Notemode:
                    noteMode.Delete();
                    break;
            }
        }

        public void drawGrid(Graphics graphics)
        {
            // TODO: Add something here?

            /*
            if (showGrid)
            {
                //int s = mainForm.gridSize;
                int wh = (512 / s)+1;

                for (int x = 0; x < wh; x++)
                {
                    graphics.DrawLine(new Pen(Color.FromArgb(128, 255, 255, 255)), x * s, 0, x * s, 512);
                }
                for (int y = 0; y < wh; y++)
                {
                    graphics.DrawLine(new Pen(Color.FromArgb(128, 255, 255, 255)), 0, y * s, 512, y * s);
                }
            }
            */
        }

        public void SetPalettesTransparent()
        {
            int pindex = 0;
            ColorPalette palettes = GFX.roomBg1Bitmap.Palette;
            for (int y = 0; y < GFX.loadedPalettes.GetLength(1); y++)
            {
                for (int x = 0; x < GFX.loadedPalettes.GetLength(0); x++)
                {
                    palettes.Entries[pindex++] = GFX.loadedPalettes[x, y];
                }
            }

            for (int y = 0; y < GFX.loadedSprPalettes.GetLength(1); y++)
            {
                for (int x = 0; x < GFX.loadedSprPalettes.GetLength(0); x++)
                {
                    if (pindex < 256)
                    {
                        palettes.Entries[pindex++] = GFX.loadedSprPalettes[x, y];
                    }
                }
            }

            for (int i = 0; i < 16; i++)
            {
                palettes.Entries[i * 16] = Color.Transparent;
                palettes.Entries[(i * 16) + 8] = Color.Transparent;
            }

            GFX.roomBg1Bitmap.Palette = palettes;
            GFX.roomBg2Bitmap.Palette = palettes;
            GFX.roomBgLayoutBitmap.Palette = palettes;
        }

        public void SetPalettesBlack()
        {
            int pindex = 0;
            ColorPalette palettes = GFX.roomBg1Bitmap.Palette;
            for (int y = 0; y < GFX.loadedPalettes.GetLength(1); y++)
            {
                for (int x = 0; x < GFX.loadedPalettes.GetLength(0); x++)
                {
                    palettes.Entries[pindex++] = GFX.loadedPalettes[x, y];
                }
            }

            for (int i = 0; i < 16; i++)
            {
                palettes.Entries[i * 16] = Color.Black;
                palettes.Entries[(i * 16) + 8] = Color.Black;
            }

            GFX.roomBg1Bitmap.Palette = palettes;
            GFX.roomBg2Bitmap.Palette = palettes;
            GFX.roomBgLayoutBitmap.Palette = palettes;
        }

        private void onMouseDoubleClick(object? sender, MouseEventArgs e)
        {
            if (selectedMode == ObjectMode.Entrances)
            {
                entranceMode.onMouseDoubleClick(e);
            }
        }

        private void InitializeComponent()
        {
            ((ISupportInitialize)this).BeginInit();
            SuspendLayout();
            ((ISupportInitialize)this).EndInit();
            ResumeLayout(false);
        }
    }
}
