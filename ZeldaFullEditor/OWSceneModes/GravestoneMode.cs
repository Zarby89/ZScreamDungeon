using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Lidgren.Network;
using ZeldaFullEditor.Data;
using ZeldaFullEditor.Properties;

namespace ZeldaFullEditor.OWSceneModes
{
    public class GravestoneMode
    {
        SceneOW scene;
        public Gravestone selectedGrave = null;
        public Gravestone lastselectedGrave = null;

        public GravestoneMode(SceneOW scene)
        {
            this.scene = scene;
        }

        public void onMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                for (int i = 0; i < 0x0F; i++)
                {
                    Gravestone gravestone = scene.ow.AllGraves[i];
                    if (e.X >= gravestone.XTilePos && e.X < gravestone.XTilePos + 32 && e.Y >= gravestone.YTilePos && e.Y < gravestone.YTilePos + 32)
                    {
                        if (!scene.mouse_down)
                        {
                            selectedGrave = gravestone;
                            lastselectedGrave = gravestone;
                            //scene.Invalidate(new Rectangle(scene.mainForm.panel5.HorizontalScroll.Value, scene.mainForm.panel5.VerticalScroll.Value, scene.mainForm.panel5.Width, scene.mainForm.panel5.Height));
                            scene.mouse_down = true;
                        }
                    }
                }
            }
        }

        /// <summary>
        ///     Triggers on mouse move in gravestone mode.
        /// </summary>
        /// <param name="e"> Event args. </param>
        public void OnMouseMove(MouseEventArgs e)
        {
            int mouseTileX = e.X / 16;
            int mouseTileY = e.Y / 16;
            int mapX = mouseTileX.Clamp(0, 4080) / 32;
            int mapY = mouseTileY.Clamp(0, 4080) / 32;

            int tempMapHover = mapX + (mapY * 8);

            scene.mapHover = scene.ow.AllMaps[tempMapHover].ParentID;

            if (scene.mouse_down)
            {
                if (selectedGrave != null)
                {
                    selectedGrave.XTilePos = (ushort)e.X.Clamp(0, 4088);
                    selectedGrave.YTilePos = (ushort)e.Y.Clamp(0, 4088);
                    if (scene.snapToGrid)
                    {
                        selectedGrave.XTilePos = (ushort)((e.X / 8) * 8).Clamp(0, 4088);
                        selectedGrave.YTilePos = (ushort)((e.Y / 8) * 8).Clamp(0, 4088);
                    }
                }

                Console.WriteLine("Grave:    0x" + selectedGrave.UniqueID.ToString("X2") + " TilemapPos: 0x" + selectedGrave.TilemapPos.ToString("X2") + " X: " + selectedGrave.XTilePos + " Y: " + selectedGrave.YTilePos);
            }
        }

        /// <summary>
        ///     Triggers on mouse up in gravestone mode. Calculates grave data.
        /// </summary>
        /// <param name="e"> Event args. </param>
        public void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (selectedGrave != null)
                {
                    if (scene.mapHover >= 64)
                    {
                        scene.mapHover -= 64;
                    }

                    int mx = scene.mapHover - ((scene.mapHover / 8) * 8);
                    int my = scene.mapHover / 8;

                    byte xx = (byte)((selectedGrave.XTilePos - (mx * 512)) / 16);
                    byte yy = (byte)((selectedGrave.YTilePos - (my * 512)) / 16);

                    selectedGrave.TilemapPos = (ushort)(((yy << 6) | (xx & 0x3F)) << 1);

                    lastselectedGrave = selectedGrave;
                    SendGraveData(lastselectedGrave);
                    // this.selectedGrave = null;
                    scene.mouse_down = false;
                }
            }
        }

        public void Draw(Graphics g)
        {
            if (!scene.showGraves)
            {
                return;
            }

            Pen bgrBrush = Constants.Magenta200;
            g.CompositingMode = CompositingMode.SourceOver;

            for (int i = 0; i < scene.ow.AllGraves.Length; i++)
            {
                Gravestone grave = scene.ow.AllGraves[i];

                if (selectedGrave != null)
                {
                    if (grave == selectedGrave)
                    {
                        bgrBrush = Constants.MediumMint200;
                        //scene.drawText(g, e.xTilePos + 8, e.yTilePos + 8, "ID : " + i.ToString("X2"));
                    }
                    else
                    {
                        bgrBrush = Constants.Magenta200;
                    }
                }

                g.DrawRectangle(bgrBrush, new Rectangle(grave.XTilePos, grave.YTilePos, 32, 32));
                scene.drawText(g, grave.XTilePos + 8, grave.YTilePos + 8, i.ToString("X2"));

                //scene.drawText(g, e.xTilePos + 8, e.yTilePos + 40, e.tilemapPos.ToString("X4"));
                if (i == 0x0D) // Stairs
                {
                    scene.drawText(g, grave.XTilePos + 8, grave.YTilePos + 16, "SPECIAL STAIRS");
                }

                if (i == 0x0E) // Hole
                {
                    scene.drawText(g, grave.XTilePos + 8, grave.YTilePos + 16, "SPECIAL HOLE");
                }
            }
        }

        private void SendGraveData(Gravestone gravestone)
        {
            if (!NetZS.connected)
            {
                return;
            }

            NetZSBuffer buffer = new NetZSBuffer(24);
            buffer.Write((byte)11); // grave data
            buffer.Write((byte)NetZS.userID); //user ID
            buffer.Write((int)gravestone.UniqueID);
            buffer.Write((ushort)gravestone.YTilePos);
            buffer.Write((ushort)gravestone.XTilePos);
            buffer.Write((ushort)gravestone.TilemapPos);
            buffer.Write((ushort)gravestone.GFX);

            NetOutgoingMessage msg = NetZS.client.CreateMessage();
            msg.Write(buffer.buffer);
            NetZS.client.SendMessage(msg, NetDeliveryMethod.ReliableOrdered);
            NetZS.client.FlushSendQueue();
        }
    }
}
