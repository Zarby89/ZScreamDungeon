using System.Text;
using AsarCLR;
using ZCompressLibrary;
using ZeldaFullEditor.Data;
using ZeldaFullEditor.OWSceneModes;

namespace ZeldaFullEditor
{
    internal class Save
    {
        // ROM.DATA is a base rom loaded to get basic information it can either be JP1.0 or US1.2.
        private Room[] AllRooms;

        private int[] roomTilesPointers = new int[Constants.NumberOfRooms];
        private int[] roomDoorsPointers = new int[Constants.NumberOfRooms];
        private int saddr = 0;

        private byte[][] mapDatap1 = new byte[Constants.NumberOfOWMaps][];
        private byte[][] mapDatap2 = new byte[Constants.NumberOfOWMaps][];
        private int[] mapPointers1id = new int[Constants.NumberOfOWMaps];
        private int[] mapPointers2id = new int[Constants.NumberOfOWMaps];

        private int[] mapPointers1 = new int[Constants.NumberOfOWMaps];
        private int[] mapPointers2 = new int[Constants.NumberOfOWMaps];

        private DungeonMain MainForm;

        public Save(Room[] allRooms, DungeonMain mainForm)
        {
            AllRooms = allRooms;
            MainForm = mainForm;
        }

        public bool SaveEntrances(Entrance[] entrances, Entrance[] startingentrances)
        {
            for (int i = 0; i < Constants.entrance_TotalEXP; i++)
            {
                entrances[i].Save(i);
            }

            for (int i = 0; i < 0x07; i++)
            {
                startingentrances[i].Save(i, true);
            }

            return false;
        }

        public bool SaveRoomsHeaders()
        {
            // Long??
            int headerPointer = Utils.SnesToPc(ROM.ReadLong(Constants.room_header_pointer));
            if (headerPointer < 0x100000)
            {
                var movePointer = new MovePointer();
                _ = movePointer.ShowDialog();
                headerPointer = movePointer.address;

                int address = Utils.PcToSnes(movePointer.address);
                ROM.WriteLong(Constants.room_header_pointer, address, true, "Header Pointers Location");
                ROM.Write(Constants.room_header_pointers_bank, ROM.DATA[Constants.room_header_pointer + 2], true, "Header Bank");
            }

            ROM.StartBlockLogWriting("Room Headers", headerPointer);
            for (int i = 0; i < Constants.NumberOfRooms; i++)
            {
                int newPointerAddress = Utils.PcToSnes(headerPointer + 640 + (i * 14));
                ROM.WriteShort(headerPointer + (i * 2), newPointerAddress, true, "Header " + i.ToString("D3") + " Pointer");
                SaveHeader(headerPointer + 640, i);
            }

            ROM.EndBlockLogWriting();

            ROM.StartBlockLogWriting("Rooms Messages", Constants.messages_id_dungeon);

            // ROM.SaveLogs();
            for (int i = 0; i < Constants.NumberOfRooms; i++)
            {
                ROM.WriteShort(Constants.messages_id_dungeon + (i * 2), AllRooms[i].messageid, true, "Message Room ID : " + i.ToString("D3"));
            }

            ROM.EndBlockLogWriting();
            return false; // False = no error.
        }

        /// <summary>
        ///     Writes the data used for the custom collisions ASM and then applies the ASM itself to ROM.
        /// </summary>
        /// <returns> True if there was an error saving. </returns>
        public bool SaveBlocks()
        {
            // If we reach 0x80 size jump to pointer2 etc...
            int[] region = new int[4] { Constants.blocks_pointer1, Constants.blocks_pointer2, Constants.blocks_pointer3, Constants.blocks_pointer4 };
            int blockCount = 0;
            int roomIndex = 0;
            int pos = Utils.SnesToPc(ROM.ReadLong(region[roomIndex]));
            int count = 0;
            ROM.StartBlockLogWriting("Blocks Data", pos);

            for (int i = 0; i < Constants.NumberOfRooms; i++)
            {
                foreach (Room_Object rooom in AllRooms[i].tilesObjects)
                {
                    if ((rooom.options & ObjectOption.Block) == ObjectOption.Block) // If we find a block save it.
                    {
                        int xy = ((rooom.Y * 64) + rooom.X) << 1;
                        byte[] data = new byte[4]
                        {
                            (byte)i,
                            (byte)(i >> 8),
                            (byte)xy,
                            (byte)(((xy >> 8) & 0x1F) + ((byte)rooom.Layer * 0x20)),
                        };

                        ROM.Write(pos, data, true, string.Format("Room: {0:3X} | X: {1:2X}, Y: {2:2X}, L: {3:2X}", i, rooom.X, rooom.Y, rooom.Size));

                        pos += 4;
                        count += 4;
                        if (count >= 0x80)
                        {
                            roomIndex++;
                            pos = Utils.SnesToPc(ROM.ReadLong(region[roomIndex]));
                            count = 0;
                        }

                        blockCount++;
                    }
                }
            }

            if (blockCount > 99)
            {
                return true; // False = no error.
            }

            ROM.EndBlockLogWriting();

            /*
            if (b3 == 0xFF && b4 == 0xFF) { break; }
            int address = ((b4 & 0x1F) << 8 | b3) >> 1;
            int px = address % 64;
            int py = address >> 6;
            Room_Object r = addObject(0x0E00, (byte)(px), (byte)(py), 0, (byte)((b4 & 0x20) >> 5));
            */

            return false; // False = no error.
        }

        /// <summary>
        ///     Saves the block data to ROM.
        /// </summary>
        /// <returns> True if there was an error saving. </returns>
        public (bool, string) SaveCustomCollision()
        {
            Console.WriteLine("Applying Custom Collision ASM");
            /* Format:
               dw<offset> : db width, height
               dw < tile data >, ...
               if < offset > == $F0F0, start doing single tiles
               format:
               dw<offset> : db<tiledata>
               if < offset > == $FFFF, stop
            */

            int room_pointer = Constants.customCollisionRoomPointers; // @zarby: save all 320 rooms pointers to 0x128000.
            int data_pointer = Constants.customCollisionDataPosition; // @zarby: the actual data at 0x1283C0.

            Console.WriteLine(room_pointer + " " + data_pointer);

            int lastRoom = -1;

            // for ( int i = 0; i < Constants.NumberOfRooms; i++ )
            foreach (Room room in AllRooms)
            {
                // @zarby: for each room -> ROM.WriteLong(0x100000), Utils.PcToSnes(ptrsCounter))
                //         write pointers where data start + previous room data length.

                // Clear the room's rectangle list and then re-populate it.
                room.ClearCollisionLayout();
                room.loadCollisionLayout(false);

                // If there is triangle in the room, write the room pointer, otherwise wrtie 000000.
                if (room.collision_rectangles.Count() > 0)
                {
                    ROM.WriteLong(room_pointer, Utils.PcToSnes(data_pointer));
                }
                else
                {
                    ROM.WriteLong(room_pointer, 0x000000);
                }

                room_pointer += 3;


                foreach (var rectangle in room.collision_rectangles)
                {
                    Console.Write($"[width: {rectangle.width} | height: {rectangle.height} | data: {rectangle.index_data} | Tiles:");

                    foreach (ushort u in rectangle.tile_data)
                    {
                        Console.Write($" {u}");
                    }


                    ROM.WriteShort(data_pointer, rectangle.index_data);
                    data_pointer += 2;
                    ROM.WriteShort(data_pointer, rectangle.width);
                    data_pointer += 1;
                    ROM.WriteShort(data_pointer, rectangle.height);
                    data_pointer += 1;
                    for (int j = 0; j < rectangle.width * rectangle.height; j++)
                    {
                        ROM.WriteShort(data_pointer, rectangle.tile_data[j]);
                        data_pointer += 1;
                    }

                    // ROM.WriteLong(data_pointer, 0x000000);
                    // data_pointer += 3;
                }

                // Add 0xFFFF to the end of this rooms list to tell the ASM to stop here.
                if (room.collision_rectangles.Count() > 0)
                {
                    ROM.WriteLong(data_pointer, 0x00FFFF);
                    data_pointer += 2;
                }

                // Check if the data went past the end of the bank.
                if (data_pointer >= 0x130000)
                {
                    lastRoom = room.RoomID;

                    break;
                }
            }

            if (lastRoom > 0)
            {
                return (true, "Too much custom collision data. Stopped at room: " + lastRoom.ToString("X2"));
            }

            // TODO: Use this:
            // string projectFilename = MainForm.projectFilename;

            _ = Asar.init();

            // TODO: handle differently in projects.
            if (File.Exists("CustomCollision.asm"))
            {
                Console.WriteLine("Applying Custom Collision ASM");
                _ = Asar.patch("CustomCollision.asm", ref ROM.DATA);
            }
            else
            {
                UIText.CryAboutSaving("Missing ASM file 'CustomCollision.asm'.\nSaving will continue but the ASM will not be applied.");
            }

            foreach (Asarerror error in Asar.geterrors())
            {
                return (true, error.Fullerrdata.ToString());
            }

            return (false, string.Empty);
        }

        /// <summary>
        ///     Writes the data used for the custom overworld ASM and then applies the ASM itself to ROM.
        /// </summary>
        /// <param name="scene"> The overworld scene to get the OW map data from. </param>
        /// <param name="enableBGColor"> Whether or not to write the enableBGColor byte. </param>
        /// <param name="enableMainPalette"> Whether or not to write the enableMainPalette byte. </param>
        /// <param name="enableMosaic"> Whether or not to write the enableMosaic byte. </param>
        /// <param name="enableGFXGroups"> Whether or not to write the enableAnimated byte. </param>
        /// <param name="enableSubscreenOverlay"> Whether or not to write the enableSubscreenOverlay byte. </param>
        /// <param name="enableAnimated"> Whether or not to write the enableAnimated byte. </param>
        /// <returns> True if there was an error saving. </returns>
        public bool SaveCustomOverworldASM(SceneOW scene, bool enableBGColor, bool enableMainPalette, bool enableMosaic, bool enableGFXGroups, bool enableSubscreenOverlay, bool enableAnimated)
        {
            Console.WriteLine("Applying Custom Overworld ASM");

            // Set the enable/disable settings.
            if (enableBGColor)
            {
                ROM.Write(Constants.OverworldCustomAreaSpecificBGEnabled, 0xFF, true, "Enabled area specific BG color");
            }
            else
            {
                ROM.Write(Constants.OverworldCustomAreaSpecificBGEnabled, 0x00, true, "Disabled area specific BG color");
            }

            if (enableMainPalette)
            {
                ROM.Write(Constants.OverworldCustomMainPaletteEnabled, 0xFF, true, "Enabled overworld main palette");
            }
            else
            {
                ROM.Write(Constants.OverworldCustomMainPaletteEnabled, 0x00, true, "Disabled overworld main palette");
            }

            if (enableMosaic)
            {
                ROM.Write(Constants.OverworldCustomMosaicEnabled, 0xFF, true, "Enabled overworld mosaic");
            }
            else
            {
                ROM.Write(Constants.OverworldCustomMosaicEnabled, 0x00, true, "Disabled overworld mosaic");
            }

            if (enableGFXGroups)
            {
                ROM.Write(Constants.OverworldCustomTileGFXGroupEnabled, 0xFF, true, "Enabled custom overworld tiles GFX");
            }
            else
            {
                ROM.Write(Constants.OverworldCustomTileGFXGroupEnabled, 0x00, true, "Disabled custom overworld tiles GFX");
            }

            if (enableAnimated)
            {
                ROM.Write(Constants.OverworldCustomAnimatedGFXEnabled, 0xFF, true, "Enabled overworld animated tiles GFX");
            }
            else
            {
                ROM.Write(Constants.OverworldCustomAnimatedGFXEnabled, 0x00, true, "Disabled overworld animated tiles GFX");
            }

            if (enableSubscreenOverlay)
            {
                ROM.Write(Constants.OverworldCustomSubscreenOverlayEnabled, 0xFF, true, "Enabled subscreen overlay");
            }
            else
            {
                ROM.Write(Constants.OverworldCustomSubscreenOverlayEnabled, 0x00, true, "Disabled subscreen overlay");
            }

            // Write the main palette table.
            for (int i = 0; i < scene.ow.AllMaps.Length; i++)
            {
                ROM.Write(Constants.OverworldCustomMainPaletteArray + i, scene.ow.AllMaps[i].MainPalette);
            }

            // Write the mosaic table.
            for (int i = 0; i < scene.ow.AllMaps.Length; i++)
            {
                // .... udlr
                int up    = scene.ow.AllMaps[i].Mosaic.Up    == true ? 0x08 : 0x00;
                int down  = scene.ow.AllMaps[i].Mosaic.Down  == true ? 0x04 : 0x00;
                int left  = scene.ow.AllMaps[i].Mosaic.Left  == true ? 0x02 : 0x00;
                int right = scene.ow.AllMaps[i].Mosaic.Right == true ? 0x01 : 0x00;

                ROM.Write(Constants.OverworldCustomMosaicArray + i, (byte)(up | down | left | right));
            }

            // Write the main and animated gfx tiles table.
            for (int i = 0; i < scene.ow.AllMaps.Length; i++)
            {
                ROM.Write((Constants.OverworldCustomTileGFXGroupArray + (i * 8)) + 0, scene.ow.AllMaps[i].TileGFX0);
                ROM.Write((Constants.OverworldCustomTileGFXGroupArray + (i * 8)) + 1, scene.ow.AllMaps[i].TileGFX1);
                ROM.Write((Constants.OverworldCustomTileGFXGroupArray + (i * 8)) + 2, scene.ow.AllMaps[i].TileGFX2);
                ROM.Write((Constants.OverworldCustomTileGFXGroupArray + (i * 8)) + 3, scene.ow.AllMaps[i].TileGFX3);
                ROM.Write((Constants.OverworldCustomTileGFXGroupArray + (i * 8)) + 4, scene.ow.AllMaps[i].TileGFX4);
                ROM.Write((Constants.OverworldCustomTileGFXGroupArray + (i * 8)) + 5, scene.ow.AllMaps[i].TileGFX5);
                ROM.Write((Constants.OverworldCustomTileGFXGroupArray + (i * 8)) + 6, scene.ow.AllMaps[i].TileGFX6);
                ROM.Write((Constants.OverworldCustomTileGFXGroupArray + (i * 8)) + 7, scene.ow.AllMaps[i].TileGFX7);

                ROM.Write((Constants.OverworldCustomAnimatedGFXArray + i), scene.ow.AllMaps[i].AnimatedGFX);
            }

            // Write the subscreen overlay table.
            for (int i = 0; i < scene.ow.AllMaps.Length; i++)
            {
                ROM.WriteShort(Constants.OverworldCustomSubscreenOverlayArray + (i * 2), scene.ow.AllMaps[i].SubscreenOverlay);
            }

            _ = Asar.init();

            // TODO: handle differently in projects.
            if (File.Exists("ZSCustomOverworld.asm"))
            {
                if (Asar.patch("ZSCustomOverworld.asm", ref ROM.DATA))
                {
                    Console.WriteLine("Successfully applied ZS Custom Overworld ASM");
                }
                else
                {
                    UIText.CryAboutSaving("Error applying ASM file 'ZSCustomOverworld.asm'.\nSaving will continue but the ASM will not be applied.");
                }
            }
            else
            {
                if (!File.Exists("HardwareRegisters.asm"))
                {
                    UIText.CryAboutSaving("Missing ASM file 'HardwareRegisters.asm'.\nSaving will continue but the ASM and 'ZSCustomOverworld.asm' will not be applied.");
                }
                else
                {
                    UIText.CryAboutSaving("Missing ASM file 'ZSCustomOverworld.asm'.\nSaving will continue but the ASM will not be applied.");
                }
            }

            // TODO: Handle differently in projects.
            if (File.Exists("ExpandedEntrances.asm"))
            {
                if (Asar.patch("ExpandedEntrances.asm", ref ROM.DATA))
                {
                    Console.WriteLine("Successfully applied Expanded Entrances ASM");
                }
                else
                {
                    UIText.CryAboutSaving("Error applying ASM file 'ExpandedEntrances.asm'.\nSaving will continue but the ASM will not be applied.");
                }
            }
            else
            {
                UIText.CryAboutSaving("Missing ASM file 'ExpandedEntrances.asm'.\nSaving will continue but the ASM will not be applied.");
            }

            foreach (Asarerror error in Asar.geterrors())
            {
                Console.WriteLine(error.Fullerrdata.ToString());
                return true;
            }

            return false;
        }

        /// <summary>
        ///     Saves the torch data to ROM.
        /// </summary>
        /// <returns> True if there was an error saving. </returns>
        public bool SaveTorches()
        {
            // TODO: This line was unused, figure out if its needed.
            /* int bytes_count = ROM.ReadShort(Constants.torches_length_pointer); */

            int pos = Constants.torch_data;
            ROM.StartBlockLogWriting("Torches Data", pos);

            // 288 torches?
            for (int i = 0; i < Constants.NumberOfRooms; i++)
            {
                bool foundTorchInRoom = false;
                foreach (Room_Object room in AllRooms[i].tilesObjects)
                {
                    // If we find a torch.
                    if ((room.options & ObjectOption.Torch) == ObjectOption.Torch)
                    {
                        // If we find a torch then store room if it not stored.
                        if (!foundTorchInRoom)
                        {
                            ROM.WriteShort(pos, i, true, "Torches in room " + i.ToString("D3"));
                            pos += 2;
                            foundTorchInRoom = true;
                        }

                        int xy = ((room.Y * 64) + room.X) << 1;
                        byte value1 = (byte)(xy & 0xFF);
                        ROM.Write(pos++, value1, WriteType.TorchData);
                        byte value2 = (byte)((xy >> 8) & 0xFF);

                        if ((byte)room.Layer == 1) {
                            value2 |= 0x20;
                        }

                        value2 |= (byte)((room.lit ? 1 : 0) << 7);
                        ROM.Write(pos++, value2, WriteType.TorchData);
                    }
                }

                if (foundTorchInRoom)
                {
                    ROM.WriteShort(pos, 0xFFFF);
                    pos += 2;
                }
            }

            if ((pos - Constants.torch_data) > 0x120)
            {
                return true;
            }
            else
            {
                short npos = (short) (pos - Constants.torch_data);
                ROM.WriteShort(Constants.torches_length_pointer, npos);
            }

            ROM.EndBlockLogWriting();
            return false; // False = no error.
        }

        public void SaveHeader(int pos, int i)
        {
            byte[] headerData = new byte[14]
            {
                (byte)((((byte)AllRooms[i].bg2 & 0x07) << 5) + ((int)AllRooms[i].collision << 2) + (AllRooms[i].light ? 1 : 0)),
                AllRooms[i].palette,
                AllRooms[i].blockset,
                AllRooms[i].spriteset,
                ((byte)AllRooms[i].effect),
                ((byte)AllRooms[i].tag1),
                ((byte)AllRooms[i].tag2),
                (byte)(AllRooms[i].holewarp_plane + (AllRooms[i].staircase1Plane << 2) + (AllRooms[i].staircase2Plane << 4) + (AllRooms[i].staircase3Plane << 6)),
                AllRooms[i].staircase4Plane,
                AllRooms[i].holewarp,
                AllRooms[i].staircase1,
                AllRooms[i].staircase2,
                AllRooms[i].staircase3,
                AllRooms[i].staircase4,
            };

            ROM.Write(pos + (i * 14), headerData, true, "Room Header " + i.ToString("D3"));
        }

        /// <summary>
        ///     Save the dungeon pit array.
        /// </summary>
        /// <returns> True if there was an error saving. </returns>
        public bool SaveAllPits()
        {
            int pitCount = ROM.DATA[Constants.pit_count] / 2;
            int pitCountNew = AllRooms.Count(room => room.damagepit);

            int pitPointer = Utils.SnesToPc(ROM.ReadLong(Constants.pit_pointer));
            ROM.StartBlockLogWriting("Pits Data", pitPointer);

            if (pitCountNew > pitCount)
            {
				return true;
			}

            Array.ForEach(AllRooms, (Action<Room>) (room =>
            {
                if (room.damagepit)
                {
                    ROM.WriteShort(pitPointer, (int) room.RoomID, true);
					pitPointer += 2;
				}
            }));

            ROM.EndBlockLogWriting();
            return false;
        }

        public bool SaveAllObjects()
        {
            var roomsList = new List<(int index, byte[] data, int doorOffset)>();

            (int writeAddress, int endAddress)[] objectSaveAreas =
            {
                (Constants.DungeonSection1Index, Constants.DungeonSection1EndIndex),
                (Constants.DungeonSection2Index, Constants.DungeonSection2EndIndex),
                (Constants.DungeonSection3Index, Constants.DungeonSection3EndIndex),
                (Constants.DungeonSection4Index, Constants.DungeonSection4EndIndex),
                (Constants.DungeonSection5Index, Constants.DungeonSection5EndIndex),
            };

            for (int i = 0; i < Constants.NumberOfRooms; i++)
            {
                var roomBytes = AllRooms[i].getTilesBytes();
                int doorPos = roomBytes.Length - 2;

                if (roomBytes.Length < 10)
                {
                    SaveObjectBytes(AllRooms[i].RoomID, 0x50000, roomBytes, doorPos); // Empty room pointer.
                    continue;
                }

                while (doorPos >= 04)
                {
                    if (roomBytes[doorPos] == 0xF0 && roomBytes[doorPos + 1] == 0xFF)
                    {
                        doorPos += 2;
                        break;
                    }

                    doorPos -= 2;
                }

                roomsList.Add((AllRooms[i].RoomID, roomBytes, doorPos));
            }

			// Sort the rooms from largest to smallest.
            roomsList.Sort((a, b) => a.data.Length.CompareTo(b.data.Length));

            foreach (var (roomID, roomData, doorOffset) in roomsList)
            {
                // Find a block to save in.
                int saveAtBlock = 0;
                while (saveAtBlock < objectSaveAreas.Length)
                {
                    if (objectSaveAreas[saveAtBlock].writeAddress + roomData.Length < objectSaveAreas[saveAtBlock].endAddress)
                    {
                        break;
                    }

                    saveAtBlock++;
                }

                if (saveAtBlock == objectSaveAreas.Length)
                {
                    return true; // Fail
                }

                SaveObjectBytes(roomID, objectSaveAreas[saveAtBlock].writeAddress, roomData, doorOffset);
                objectSaveAreas[saveAtBlock].writeAddress += roomData.Length;
            }

            int objectPointer = Utils.SnesToPc(ROM.ReadLong(Constants.room_object_pointer));
            ROM.StartBlockLogWriting("Room And Doors Pointers", objectPointer);
            for (int i = 0; i < Constants.NumberOfRooms; i++)
            {
                ROM.WriteLong(objectPointer + (i * 3), roomTilesPointers[i], true, "Room " + i.ToString("D3") + " Tiles Pointer");
                ROM.WriteLong(Constants.doorPointers + (i * 3), roomDoorsPointers[i], true, "Room " + i.ToString("D3") + " Doors Pointer");
            }

            ROM.EndBlockLogWriting();

            return false; // False = no error.
        }

        public bool SaveAllObjects2(short[] listofrooms)
        {
            var section1Index = Constants.DungeonSection1Index; // 0x50000 to 0x5374F  // 53730
            var section2Index = Constants.DungeonSection2Index; // 0xF878A to 0xFFFFF.
            var section3Index = Constants.DungeonSection3Index; // 0x1EB90 to 0x1FFFF.
            var section4Index = Constants.DungeonSection4Index;
            var section5Index = Constants.DungeonSection5Index;

            /*
            bool usedSection4 = false;
            while (ROM.DATA[section4Index] != 0)
            {
                 //section4Index += 0x010000;
            }
            */

            // Check if room is already using that space first before skipping position!!
            // Reorder room from bigger to lower.
            for (int i = 0; i < Constants.NumberOfRooms; i++)
            {
                if (listofrooms.Contains((short)i))
                {
                    var roomBytes = AllRooms[i].getTilesBytes();
                    int doorPos = roomBytes.Length - 2;

                    if (roomBytes.Length < 10)
                    {
                        SaveObjectBytes2(AllRooms[i].RoomID, 0x50000, roomBytes, doorPos); // Empty room pointer.
                        continue;
                    }

                    while (true)
                    {
                        if (doorPos >= 04)
                        {
                            if (roomBytes[doorPos] == 0xF0 && roomBytes[doorPos + 1] == 0xFF)
                            {
                                doorPos += 2;
                                break;
                            }

                            doorPos -= 2;
                        }
                        else
                        {
                            break;
                        }
                    }
                    
                    if (section1Index + roomBytes.Length <= Constants.DungeonSection1EndIndex) // 0x50000 to 0x5374F.
                    {
                        // Write the room.
                        SaveObjectBytes2(AllRooms[i].RoomID, section1Index, roomBytes, doorPos);
                        section1Index += roomBytes.Length;
                        continue;
                    }
                    else if (section2Index + roomBytes.Length <= Constants.DungeonSection2EndIndex) // 0xF878A to 0xFFFF7.
                    {
                        // Write the room.
                        SaveObjectBytes2(AllRooms[i].RoomID, section2Index, roomBytes, doorPos);
                        section2Index += roomBytes.Length;
                        continue;
                    }
                    else if (section3Index + roomBytes.Length <= Constants.DungeonSection3EndIndex) // 0x1EB90 to 0x1FFFF.
                    {
                        // Write the room.
                        SaveObjectBytes2(AllRooms[i].RoomID, section3Index, roomBytes, doorPos);
                        section3Index += roomBytes.Length;
                        continue;
                    }
                    else if (section4Index + roomBytes.Length <= Constants.DungeonSection4EndIndex) // 0x138000 to 0x13FFFF.
                    {
                        // Write the room.
                        SaveObjectBytes2(AllRooms[i].RoomID, section4Index, roomBytes, doorPos);
                        section4Index += roomBytes.Length;
                        continue;
                    }
                    else if (section5Index + roomBytes.Length <= Constants.DungeonSection5EndIndex) // 0x148000 to 0x14FFFF.
                    {
                        // Write the room.
                        SaveObjectBytes2(AllRooms[i].RoomID, section5Index, roomBytes, doorPos);
                        section5Index += roomBytes.Length;
                        continue;
                    }

                    return true; // False = no error.
                }
                else
                {
                    var roomBytes = DungeonsData.AllRoomsMoved[i].getTilesBytes();
                    int doorPos = roomBytes.Length - 2;

                    if (roomBytes.Length < 10)
                    {
                        SaveObjectBytes2(DungeonsData.AllRoomsMoved[i].RoomID, 0x50000, roomBytes, doorPos); // Empty room pointer
                        continue;
                    }

                    while (true)
                    {
                        if (doorPos >= 04)
                        {
                            if (roomBytes[doorPos] == 0xF0 && roomBytes[doorPos + 1] == 0xFF)
                            {
                                doorPos += 2;
                                break;
                            }

                            doorPos -= 2;
                        }
                        else
                        {
                            break;
                        }
                    }

                    if (section1Index + roomBytes.Length <= Constants.DungeonSection1EndIndex) // 0x50000 to 0x5374F.
                    {
                        // Write the room.
                        SaveObjectBytes2(DungeonsData.AllRoomsMoved[i].RoomID, section1Index, roomBytes, doorPos);
                        section1Index += roomBytes.Length;
                        continue;
                    }
                    else if (section2Index + roomBytes.Length <= Constants.DungeonSection2EndIndex) // 0xF878A to 0xFFFF7.
                    {
                        // Write the room.
                        SaveObjectBytes2(DungeonsData.AllRoomsMoved[i].RoomID, section2Index, roomBytes, doorPos);
                        section2Index += roomBytes.Length;
                        continue;
                    }
                    else if (section3Index + roomBytes.Length <= Constants.DungeonSection3EndIndex) // 0x1EB90 to 0x1FFFF.
                    {
                        // Write the room.
                        SaveObjectBytes2(DungeonsData.AllRoomsMoved[i].RoomID, section3Index, roomBytes, doorPos);
                        section3Index += roomBytes.Length;
                        continue;
                    }
                    else if (section4Index + roomBytes.Length <= Constants.DungeonSection4EndIndex) // 0x138000 to 0x13FFFF.
                    {
                        // Write the room.
                        SaveObjectBytes2(DungeonsData.AllRoomsMoved[i].RoomID, section4Index, roomBytes, doorPos);
                        section4Index += roomBytes.Length;
                        continue;
                    }
                    else if (section5Index + roomBytes.Length <= Constants.DungeonSection5EndIndex) // 0x148000 to 0x14FFFF.
                    {
                        // Write the room.
                        SaveObjectBytes2(DungeonsData.AllRoomsMoved[i].RoomID, section5Index, roomBytes, doorPos);
                        section5Index += roomBytes.Length;
                        continue;
                    }

                    return true; // False = no error.
                }
            }

            /*
            if (usedSection4)
            {
                Console.WriteLine("Used section4 for tiles index at location : " + section4Start.ToString("X6") + "Length of :" + (section4Index - section4Start).ToString("X6"));
            }
            */

            int objectPointer = Utils.SnesToPc(ROM.ReadLong(Constants.room_object_pointer));
            ROM.StartBlockLogWriting("Room And Doors Pointers", objectPointer);
            for (int i = 0; i < Constants.NumberOfRooms; i++)
            {
                ROM.WriteLong2(objectPointer + (i * 3), roomTilesPointers[i], true, "Room " + i.ToString("D3") + " Tiles Pointer");
                ROM.WriteLong2(Constants.doorPointers + (i * 3), roomDoorsPointers[i], true, "Room " + i.ToString("D3") + " Doors Pointer");
            }

            ROM.EndBlockLogWriting();

            return false; // False = no error.
        }

        private void SaveObjectBytes(int roomId, int position, byte[] bytes, int doorOffset)
        {
            // TODO: This line was unused. Figure out if its actually unused.
            /* int objectPointer = Utils.SnesToPc(ROM.ReadLong(Constants.room_object_pointer)); */

            saddr = Utils.PcToSnes(position);
            roomTilesPointers[roomId] = saddr;
            int daddr = Utils.PcToSnes(position + doorOffset);
            roomDoorsPointers[roomId] = daddr;

            // Update the index.
            ROM.StartBlockLogWriting("Room " + roomId.ToString("D3") + " Tiles Data", position);
            if (ROM.AdvancedLogs)
            {
                int bp = 2;
                _ = ROM.romLog.Append(bytes[0].ToString("X2") + ", " + bytes[1].ToString("X2") + "// Room Layout and Floors\r\n");
                while (bp < bytes.Length)
                {
                    for (int i = 0; i < 32; i++)
                    {
                        if (bp >= bytes.Length)
                        {
                            break;
                        }

                        _ = ROM.romLog.Append(bytes[bp++].ToString("X2") + " ");
                    }

                    _ = ROM.romLog.Append("\r\n");
                }
            }

            Array.Copy(bytes, 0, ROM.DATA, position, bytes.Length);
            ROM.EndBlockLogWriting();
        }

        public bool SaveAllChests()
        {
            int chestPosition = Utils.SnesToPc(ROM.ReadLong(Constants.chests_data_pointer1));
            int chestCount = 0;
            ROM.StartBlockLogWriting("Chests Data", chestPosition);

            for (int i = 0; i < Constants.NumberOfRooms; i++)
            {
                // Number of possible chests.
                foreach (Chest chest in AllRooms[i].chest_list)
                {
                    ushort room_index = (ushort)i;
                    if (chest.bigChest)
                    {
                        room_index |= 0x8000;
                    }

                    byte[] data = new byte[3]
                    {
                        (byte)room_index,
                        (byte)(room_index >> 8),
                        chest.item,
                    };

                    ROM.Write(chestPosition, data, true, $"Chest: {i:2X}");
                    chestPosition += 3;
                    chestCount++;
                }
            }

            // Console.WriteLine("Nbr of chests : " + chestCount);
            if (chestCount > 168)
            {
                return true; // False = no error.
            }

            ROM.EndBlockLogWriting();
            return false; // False = no error.
        }

        public bool SaveAllPots()
        {
            //int pos = Constants.items_data_start + 2; // Skip 2 FF FF that are empty pointer.
            int ptrOfPointers = Utils.SnesToPc(ROM.ReadLong(Constants.room_items_pointers_ptr));

            Console.WriteLine("Items Pointers : " + ptrOfPointers.ToString("X6"));
            int emptyroom = ptrOfPointers + 0x27E;
            int pos = ptrOfPointers + 0x280;

            ROM.WriteShort(emptyroom, 0xFFFF, true); // write empty room pointer

            for (int i = 0; i < Constants.NumberOfRooms; i++)
            {
                if (AllRooms[i].pot_items.Count == 0)
                {
                    ROM.WriteShort(ptrOfPointers + (i * 2), Utils.PcToSnes(emptyroom), true, "Items Pointer for Room " + i.ToString("D3"));
                    continue;
                }

                // Pointer.
                ROM.WriteShort(ptrOfPointers + (i * 2), Utils.PcToSnes(pos), true, "Items Pointer for Room " + i.ToString("D3"));
                for (int j = 0; j < AllRooms[i].pot_items.Count; j++)
                {
                    if (AllRooms[i].pot_items[j].layer == 0)
                    {
                        AllRooms[i].pot_items[j].bg2 = false;
                    }
                    else
                    {
                        AllRooms[i].pot_items[j].bg2 = true;
                    }

                    int xy = ((AllRooms[i].pot_items[j].y * 64) + AllRooms[i].pot_items[j].x) << 1;

                    byte[] data = new byte[3]
                    {
                       (byte)(xy & 0xFF),
                       (byte)(((xy >> 8) & 0xFF) + (AllRooms[i].pot_items[j].bg2 ? 0x20 : 0x00)),
                       AllRooms[i].pot_items[j].id,
                    };

                    ROM.Write(pos, data, true, "Items Data for Room " + i.ToString("D3"));
                    pos += 3;
                }

                ROM.WriteShort(pos, 0xFFFF, true);
                pos += 2;


                if (ptrOfPointers == 0x00DB69) // it's vanilla so add a safety
                {
                    if (pos > Constants.items_data_end)
                    {
                        ROM.SaveLogs();
                        return true;
                    }
                }
            }

            return false; // False = no error.
        }




		public bool SavePrizePacks() {
            return true; // TODO implement

            ROM.Write2(Utils.SnesToPc(0x06FA5C), PrizePacks.PrizePackRarities);

            int addr = Utils.SnesToPc(0x06FA72);

			for (int i = 0; i < 7; i++) {
				for (int j = 0; j < 7; j++) {
                    ROM.Write2(addr++, PrizePacks.PrizePackPrizes[i, j]);
				}
			}

			return true;
        }




		/// <summary>
		///		Tells the text editor to save all the texts.
		///
		///     Jared_Brian_: The check box save for the text editor was removed per redundancy.
		/// </summary>
		/// <param name="textEditor"> The text editor form. </param>
		/// <returns> True if there was an error saving the text. </returns>
		public bool SaveAllText(TextEditor textEditor)
        {
            return textEditor.Save();
        }

        /// <summary>
        ///     Save all the dungeon sprite data.
        /// </summary>
        /// <returns> True if there was an error saving the sprites. </returns>
        public bool SaveAllSprites()
        {
            //ROM.spaceUsedOWSprites

            //Update the pointer
            ROM.WriteShort(Constants.rooms_sprite_pointer, (Utils.PcToSnes(ROM.spaceUsedOWSprites) & 0x00FFFF));

            int spritePointer = (09 << 16) + (ROM.DATA[Constants.rooms_sprite_pointer + 1] << 8) + ROM.DATA[Constants.rooms_sprite_pointer];

            int spritePointerPC = Utils.SnesToPc(spritePointer);
            ROM.StartBlockLogWriting("Dungeon Sprites", spritePointerPC);
            byte[] sprites_buffer = new byte[Constants.sprites_end_data - Utils.SnesToPc(spritePointer)];

            // Empty room data = 0x250
            // Start of data = 0x252
            try
            {
                int pos = 0x252;

                // Set empty room.
                sprites_buffer[0x250] = 0x00;
                sprites_buffer[0x251] = 0xFF;

                for (int i = 0; i < Constants.NumberOfRooms; i++)
                {
                    if (i >= Constants.NumberOfRooms || AllRooms[i].sprites.Count <= 0)
                    {
                        sprites_buffer[i * 2] = (byte)(Utils.PcToSnes(Utils.SnesToPc(spritePointer + 0x250)) & 0xFF);
                        sprites_buffer[(i * 2) + 1] = (byte)((Utils.SnesToPc(spritePointer + 0x250) >> 8) & 0xFF);
                    }
                    else
                    {
                        // Pointer:
                        sprites_buffer[i * 2] = (byte)(Utils.PcToSnes(Utils.SnesToPc(spritePointer + pos)) & 0xFF);
                        sprites_buffer[(i * 2) + 1] = (byte)((Utils.PcToSnes(Utils.SnesToPc(spritePointer + pos)) >> 8) & 0xFF);

                        sprites_buffer[pos++] = (byte)(AllRooms[i].sortsprites ? 0x01 : 0x00); // Unknown byte??

                        foreach (Sprite spr in AllRooms[i].sprites) // 3bytes
                        {
                            sprites_buffer[pos++] = (byte)((spr.Layer << 7) + ((spr.Subtype & 0x18) << 2) + spr.Y);
                            sprites_buffer[pos++] = (byte)(((spr.Subtype & 0x07) << 5) + spr.X);
                            sprites_buffer[pos++] = spr.SpriteId;

                            // If current sprite hold a key then save it before.
                            if (spr.keyDrop == 1)
                            {
                                sprites_buffer[pos++] = 0xFE;
                                sprites_buffer[pos++] = 0x00;
                                sprites_buffer[pos++] = 0xE4;
                            }
                            else if (spr.keyDrop == 2)
                            {
                                sprites_buffer[pos++] = 0xFD;
                                sprites_buffer[pos++] = 0x00;
                                sprites_buffer[pos++] = 0xE4;
                            }
                        }

                        sprites_buffer[pos++] = 0xFF; // End of sprites.
                    }
                }

                ROM.EndBlockLogWriting();
                sprites_buffer.CopyTo(ROM.DATA, spritePointerPC);
            }
            catch (Exception)
            {
                return true;
            }

            return false; // False = no error.
        }

        /// <summary>
        ///     This saves the OW exit data.
        /// </summary>
        /// <param name="scene"> The SceneOW form. </param>
        /// <returns> True if there was an error saving the data. </returns>
        public bool SaveOWExits(SceneOW scene)
        {
            ROM.StartBlockLogWriting("OW Exits", Constants.OWExitMapId);

            // ASM version 0x03 added SW support and the exit leading to Zora's Domain specifically needs to be updated because its camera values are incorrect.
            // We only update it if it was a vanilla ROM though because we don't know if the user has already adjusted it or not.
            byte asmVersion = ROM.DATA[Constants.OverworldCustomASMHasBeenApplied];
            if (asmVersion == 0x00)
            {
                scene.ow.AllExits[0x4D].SpecialUpdatePosition(scene.ow);
            }

            for (int i = 0; i < scene.ow.AllExits.Length; i++)
            {
                ROM.Write(Constants.OWExitMapId + i, (byte)(scene.ow.AllExits[i].MapID & 0xFF), WriteType.ExitProperties);
                ROM.WriteShort(Constants.OWExitXScroll + (i * 2), scene.ow.AllExits[i].XScroll, WriteType.ExitProperties);
                ROM.WriteShort(Constants.OWExitYScroll + (i * 2), scene.ow.AllExits[i].YScroll, WriteType.ExitProperties);
                ROM.WriteShort(Constants.OWExitXCamera + (i * 2), scene.ow.AllExits[i].CameraX, WriteType.ExitProperties);
                ROM.WriteShort(Constants.OWExitYCamera + (i * 2), scene.ow.AllExits[i].CameraY, WriteType.ExitProperties);
                ROM.WriteShort(Constants.OWExitVram + (i * 2), scene.ow.AllExits[i].VRAMLocation, WriteType.ExitProperties);
                ROM.WriteShort(Constants.OWExitRoomId + (i * 2), scene.ow.AllExits[i].RoomID, WriteType.ExitProperties);
                ROM.WriteShort(Constants.OWExitXPlayer + (i * 2), scene.ow.AllExits[i].PlayerX, WriteType.ExitProperties);
                ROM.WriteShort(Constants.OWExitYPlayer + (i * 2), scene.ow.AllExits[i].PlayerY, WriteType.ExitProperties);
                ROM.WriteShort(Constants.OWExitDoorType1 + (i * 2), scene.ow.AllExits[i].DoorType1, WriteType.ExitProperties);
                ROM.WriteShort(Constants.OWExitDoorType2 + (i * 2), scene.ow.AllExits[i].DoorType2, WriteType.ExitProperties);

                // Write to a special table that controls which areas can be exited from when using a SW exit.
                switch (scene.ow.AllExits[i].RoomID)
                {
                    case 0x0180:
                        ROM.Write(Constants.OWExitSW + 0, (byte)(scene.ow.AllExits[i].MapID & 0xFF), WriteType.ExitProperties);
                        break;

                    case 0x0181:
                        ROM.Write(Constants.OWExitSW + 2, (byte)(scene.ow.AllExits[i].MapID & 0xFF), WriteType.ExitProperties);
                        break;

                    case 0x0182:
                        ROM.Write(Constants.OWExitSW + 4, (byte)(scene.ow.AllExits[i].MapID & 0xFF), WriteType.ExitProperties);
                        break;
                }
            }

            ROM.EndBlockLogWriting();

            return false;
        }


        public bool SaveOWEntrances(SceneOW scene)
        {
            ROM.StartBlockLogWriting("OW Entrances/Holes", Constants.OWEntranceMap);

            for (int i = 0; i < scene.ow.AllEntrances.Length; i++)
            {
                ROM.WriteShort(Constants.OWEntranceMap + (i * 2), scene.ow.AllEntrances[i].MapID, WriteType.EntranceProperties);
                ROM.WriteShort(Constants.OWEntrancePos + (i * 2), scene.ow.AllEntrances[i].MapPos, WriteType.EntranceProperties);
                ROM.Write(Constants.OWEntranceEntranceId + i, (byte)(scene.ow.AllEntrances[i].EntranceID & 0xFF), WriteType.EntranceProperties);
            }

            for (int i = 0; i < scene.ow.AllHoles.Length; i++)
            {
                ROM.WriteShort(Constants.OWHoleArea + (i * 2), scene.ow.AllHoles[i].MapID, WriteType.EntranceProperties);
                ROM.WriteShort(Constants.OWHolePos + (i * 2), scene.ow.AllHoles[i].MapPos - 0x400, WriteType.EntranceProperties);
                ROM.Write(Constants.OWHoleEntrance + i, (byte)(scene.ow.AllHoles[i].EntranceID & 0xFF), WriteType.EntranceProperties);
            }

            ROM.EndBlockLogWriting();

            /* WriteLog("Overworld Entrances data loaded properly", Color.Green); */
            return false;
        }

        public bool SaveOWItems(SceneOW scene)
        {
            ROM.StartBlockLogWriting("Items OW DATA & Pointers", scene.ow.ItemPointerAddress);

            // If the pointer location is the old vanilla one, update it to the new one.
            if (scene.ow.ItemPointerAddress == Constants.overworldItemsPointers)
            {
                scene.ow.ItemPointerAddress = Constants.overworldItemsPointersNew;
            }

            // Write the new address of the pointers.
            int pointerSNES = Utils.PcToSnes(scene.ow.ItemPointerAddress);
            ROM.WriteLong(Constants.overworldItemsAddress, pointerSNES);
            ROM.Write(Constants.overworldItemsAddressBank, (byte)(Utils.PcToSnes(Constants.overworldItemsStartDataNew)>>16));

            var roomItems = new List<RoomPotSaveEditor>[Constants.NumberOfOWMaps];

            for (int i = 0; i < roomItems.Length; i++)
            {
                // Zero out this table for the sake of being able to read it in hex.
                ROM.WriteShort(Constants.overworldBombDoorItemLocationsNew + (i * 2), 0);

                roomItems[i] = new List<RoomPotSaveEditor>();
                foreach (RoomPotSaveEditor item in scene.ow.AllItems)
                {
                    if (item.RoomMapID == i)
                    {
                        roomItems[i].Add(item);

                        if (item.ID == 0x86)
                        {
                            ROM.WriteShort(Constants.overworldBombDoorItemLocationsNew + (i * 2), (item.GameX + (item.GameY * 64)) * 2);
                        }
                    }
                }
            }

            int dataPos = Constants.overworldItemsStartDataNew;

            int[] itemPointers = new int[Constants.NumberOfOWMaps];
            int[] itemPointersReuse = new int[Constants.NumberOfOWMaps];
            int emptyPointer = 0;

            for (int i = 0; i < Constants.NumberOfOWMaps; i++)
            {
                itemPointersReuse[i] = -1;
                for (int ci = 0; ci < i; ci++)
                {
                    if (roomItems[i].Count == 0)
                    {
                        itemPointersReuse[i] = -2;
                        break;
                    }

                    if (CompareItemsArrays(roomItems[i].ToArray(), roomItems[ci].ToArray()))
                    {
                        itemPointersReuse[i] = ci;
                        break;
                    }
                }
            }

            for (int i = 0; i < Constants.NumberOfOWMaps; i++)
            {
                if (itemPointersReuse[i] == -1)
                {
                    if (i == 0x8B)
                    {
                        Console.WriteLine("asdfasd");
                    }

                    itemPointers[i] = dataPos;
                    foreach (RoomPotSaveEditor item in roomItems[i])
                    {
                        short mapPos = (short)(((item.GameY << 6) + item.GameX) << 1);

                        ROM.Write(
                            dataPos,
                            new byte[3] { (byte)(mapPos & 0xFF), (byte)(mapPos >> 8), (byte)item.ID },
                            WriteType.PotItemData);

                        dataPos += 3;
                    }

                    emptyPointer = dataPos;
                    ROM.WriteShort(dataPos, 0xFFFF, true, "End Item Data");
                    dataPos += 2;
                }
                else if (itemPointersReuse[i] == -2)
                {
                    itemPointers[i] = emptyPointer;
                }
                else
                {
                    itemPointers[i] = itemPointers[itemPointersReuse[i]];
                }

                int snesaddr = Utils.PcToSnes(itemPointers[i]);
                ROM.WriteShort(scene.ow.ItemPointerAddress + (i * 2), snesaddr, true, "Item Pointer for room" + i.ToString("D3"));
            }

            // Make sure we don't go over the vanilla limit.
            if (dataPos > Constants.overworldItemsEndData)
            {
                return true;
            }

            ROM.EndBlockLogWriting();
            Console.WriteLine("End of Items : " + dataPos.ToString("X6"));

            return false;
        }

        public bool SaveOWSprites(SceneOW scene)
        {
            ROM.StartBlockLogWriting("Sprites OW DATA & Pointers", Constants.overworldSpritesBeginingExpanded);
            var spritePointers = new int[Constants.NumberOfOWSpriteAreaPointers];
            var spritePointersReused = new int[Constants.NumberOfOWSpriteAreaPointers];
            var allSprites = new List<Sprite>[Constants.NumberOfOWSpriteAreaPointers];

            for (int j = 0; j < Constants.NumberOfOWSpriteAreaPointers; j++)
            {
                spritePointersReused[j] = -1;
                allSprites[j] = new List<Sprite>();
            }

            for (int i = 0; i < Constants.NumberOfOWSpriteAreaPointers; i++) // For each pointers.
            {
                if (i < 0xA0)
                {
                    Sprite[] sprArray = scene.ow.AllSprites[0].Where(sprite => sprite.MapID == i).ToArray();
                    foreach (Sprite spr in sprArray)
                    {
                        allSprites[i].Add(spr);
                    }
                }
                else if (i >= 0xA0 && i < 0x0140)
                {
                    Sprite[] sprArray = scene.ow.AllSprites[1].Where(sprite => sprite.MapID == (i - 0xA0)).ToArray();
                    foreach (Sprite spr in sprArray)
                    {
                        allSprites[i].Add(spr);
                    }
                }
                else if (i >= 0x0140 && i < Constants.NumberOfOWSpriteAreaPointers)
                {
                    Sprite[] sprArray = scene.ow.AllSprites[2].Where(sprite => sprite.MapID == (i - 0x0140)).ToArray();
                    foreach (Sprite spr in sprArray)
                    {
                        allSprites[i].Add(spr);
                    }
                }
            }

            // Look through all of the pointers that we have already established and see if there are any duplicates.
            // If there are duplicates we can reuse the pointers.
            for (int i = 0; i < Constants.NumberOfOWSpriteAreaPointers; i++)
            {
                spritePointersReused[i] = -1;
                for (int ci = 0; ci < Constants.NumberOfOWSpriteAreaPointers; ci++)
                {
                    if (ci >= i)
                    {
                        break;
                    }

                    // The i != ci condition is useless, because it would have hit the break if we were equal.
                    if (CompareSpriteArrays(allSprites[i].ToArray(), allSprites[ci].ToArray()))
                    {
                        spritePointersReused[i] = ci;
                    }
                }
            }

            // Start of area sprite data.
            int dataPos = Constants.overworldSpritesDataStartExpanded;

            // Write sprite data if sprPointersReused[i] == -1
            for (int i = 0; i < Constants.NumberOfOWSpriteAreaPointers; i++)
            {
                if (spritePointersReused[i] == -1)
                {
                    spritePointers[i] = dataPos;
                    foreach (Sprite spr in allSprites[i])
                    {
                        ROM.Write(dataPos, new byte[] { spr.Y, spr.X, spr.SpriteId }, WriteType.SpriteData);
                        dataPos += 3;
                    }

                    ROM.Write(dataPos++, 0xFF, true, "Termination Byte");
                }
                else
                {
                    spritePointers[i] = spritePointers[spritePointersReused[i]];
                }

                int SNESAddress = Utils.PcToSnes(spritePointers[i]);
                ROM.WriteShort(Constants.overworldSpritesBeginingExpanded + (i * 2), SNESAddress, true, "Sprite Pointer for map" + i.ToString("D3"));
            }

            ROM.spaceUsedOWSprites = dataPos;
            Console.WriteLine("Overworld Sprite end position: 0x" + dataPos.ToString("X6"));

            // END OF OW SPRITES DATA.
            if (dataPos >= Constants.overworldSpritesDataEnd)
            {
                return true; // Error.
            }

            ROM.EndBlockLogWriting();
            return false; // No errors.
        }

        public bool CompareSpriteArrays(Sprite[] spriteArray1, Sprite[] spriteArray2)
        {
            if (spriteArray1.Length != spriteArray2.Length)
            {
                return false;
            }

            bool match;
            for (int i = 0; i < spriteArray1.Length; i++)
            {
                match = false;
                for (int j = 0; j < spriteArray2.Length; j++)
                {
                    // Check all sprite in 2nd array if one match
                    if (spriteArray1[i].X == spriteArray2[j].X &&
                        spriteArray1[i].Y == spriteArray2[j].Y &&
                        spriteArray1[i].SpriteId == spriteArray2[j].SpriteId)
                    {
                        match = true;
                        break;
                    }
                }

                if (!match)
                {
                    return false;
                }
            }

            return true;
        }

        public bool CompareItemsArrays(RoomPotSaveEditor[] itemArray1, RoomPotSaveEditor[] itemArray2)
        {
            if (itemArray1.Length != itemArray2.Length)
            {
                return false;
            }

            bool match;
            for (int i = 0; i < itemArray1.Length; i++)
            {
                match = false;
                for (int j = 0; j < itemArray2.Length; j++)
                {
                    // Check all sprite in 2nd array if one match.
                    if (itemArray1[i].X == itemArray2[j].X &&
                        itemArray1[i].Y == itemArray2[j].Y &&
                        itemArray1[i].ID == itemArray2[j].ID)
                    {
                        match = true;
                        break;
                    }
                }

                if (!match)
                {
                    return false;
                }
            }

            return true;
        }

        public bool SaveOWTransports(SceneOW scene)
        {
            ROM.StartBlockLogWriting("Transports Data", Constants.OWExitMapIdWhirlpool);

            for (int i = 0; i < 0x11; i++)
            {
                ROM.WriteShort(Constants.OWExitMapIdWhirlpool + (i * 2), scene.ow.AllWhirlpools[i].MapID, true, "MapId");

                ROM.WriteShort(Constants.OWExitXScrollWhirlpool + (i * 2), scene.ow.AllWhirlpools[i].xScroll, true, "XScroll");

                ROM.WriteShort(Constants.OWExitYScrollWhirlpool + (i * 2), scene.ow.AllWhirlpools[i].yScroll, true, "YScroll");

                ROM.WriteShort(Constants.OWExitXCameraWhirlpool + (i * 2), scene.ow.AllWhirlpools[i].cameraX, true, "XCamera");

                ROM.WriteShort(Constants.OWExitYCameraWhirlpool + (i * 2), scene.ow.AllWhirlpools[i].cameraY, true, "YCamera");

                ROM.WriteShort(Constants.OWExitVramWhirlpool + (i * 2), scene.ow.AllWhirlpools[i].vramLocation, true, "VRAM");

                ROM.WriteShort(Constants.OWExitXPlayerWhirlpool + (i * 2), scene.ow.AllWhirlpools[i].playerX, true, "XPlayer");

                ROM.WriteShort(Constants.OWExitYPlayerWhirlpool + (i * 2), scene.ow.AllWhirlpools[i].playerY, true, "YPlayer");

                if (i > 8)
                {
                    ROM.WriteShort(Constants.OWWhirlpoolPosition + ((i - 9) * 2), scene.ow.AllWhirlpools[i].whirlpoolPos, true, "Pos");
                }
            }

            ROM.EndBlockLogWriting();
            return false;
        }

        public bool SaveMapProperties(SceneOW scene)
        {
            ROM.StartBlockLogWriting("Map Properties", Constants.mapGfx);

            for (int i = 0; i < 0x40; i++)
            {
                ROM.Write(Constants.mapGfx + i, scene.ow.AllMaps[i].GFX, WriteType.GFX); // TODO: The OW ASM probably removes the need to write this.

                ROM.Write(Constants.overworldSpriteset + i, scene.ow.AllMaps[i].SpriteGFX[0], WriteType.SpriteSet);
                ROM.Write(Constants.overworldSpriteset + 0x40 + i, scene.ow.AllMaps[i].SpriteGFX[1], WriteType.SpriteSet);
                ROM.Write(Constants.overworldSpriteset + 0x80 + i, scene.ow.AllMaps[i].SpriteGFX[2], WriteType.SpriteSet);

                ROM.Write(Constants.overworldPalettesScreenToSetNew + i, scene.ow.AllMaps[i].AuxPalette, WriteType.Palette);

                ROM.Write(Constants.overworldSpritePalette + i, scene.ow.AllMaps[i].SpritePalette[0], WriteType.SpritePalette);
                ROM.Write(Constants.overworldSpritePalette + 0x40 + i, scene.ow.AllMaps[i].SpritePalette[1], WriteType.SpritePalette);
                ROM.Write(Constants.overworldSpritePalette + 0x80 + i, scene.ow.AllMaps[i].SpritePalette[2], WriteType.SpritePalette);
            }

            for (int i = 0x40; i < 0x80; i++)
            {
                ROM.Write(Constants.mapGfx + i, scene.ow.AllMaps[i].GFX, WriteType.GFX); // TODO: The OW ASM probably removes the need to write this.
                ROM.Write(Constants.overworldSpriteset + 0x80 + i, scene.ow.AllMaps[i].SpriteGFX[0], WriteType.SpriteSet);
                ROM.Write(Constants.overworldPalettesScreenToSetNew + i, scene.ow.AllMaps[i].AuxPalette, WriteType.Palette);
                ROM.Write(Constants.overworldSpritePalette + 0x80 + i, scene.ow.AllMaps[i].SpritePalette[0], WriteType.SpritePalette);
            }

            for (int i = 0x80; i < 0xA0; i++)
            {
                ROM.Write(Constants.overworldSpecialSpriteGFXGroupExpandedTemp - 0x80 + i, scene.ow.AllMaps[i].SpriteGFX[0], WriteType.SpriteSet);
                ROM.Write(Constants.overworldPalettesScreenToSetNew + i, scene.ow.AllMaps[i].AuxPalette, WriteType.Palette);
                ROM.Write(Constants.overworldSpecialSpritePaletteExpandedTemp - 0x80 + i, scene.ow.AllMaps[i].SpritePalette[0], WriteType.SpritePalette);
            }

            ROM.EndBlockLogWriting();
            return false;
        }

        /// <summary>
        ///     Saves OW overlay data to ROM.
        ///     TODO: The manually programed ASM here should probably be moved to an ASM file.
        /// </summary>
        /// <param name="scene"> The overworl</param>
        /// <returns> True if there was an error saving</returns>
        public bool SaveMapOverlays(SceneOW scene)
        {
            ROM.StartBlockLogWriting("Map Overlays", Constants.mapGfx);

            byte[] newOverlayCode = new byte[]
            {
                0xC2, 0x30, // REP #$30
                0xA5, 0x8A, // LDA $8A
                0x0A, 0x18, // ASL : CLC
                0x65, 0x8A, // ADC $8A
                0xAA, // TAX
                0xBF, 0x00, 0x00, 0x00, // LDA, X
                0x85, 0x00, // STA $00
                0xBF, 0x00, 0x00, 0x00, // LDA, X +2
                0x85, 0x02, // STA $02
                0x4B, // PHK
                0xF4, 0x00, 0x00, // This position +3 ?
                0xDC, 0x00, 0x00, // JML [$00 00]
                0xE2, 0x30, // SEP #$30
                0xAB, // PLB
                0x6B, // RTL
            };

            // Pointers
            ROM.Write(Constants.overlayCodeStart, newOverlayCode, true, "New Overlay Code");

            int ptrStart = Constants.overlayCodeStart + 0x20;
            int snesptrstart = Utils.PcToSnes(ptrStart);

            // 10, 16
            ROM.WriteLong(Constants.overlayCodeStart + 10, snesptrstart, true, "Overlay Pointerp1");
            ROM.WriteLong(Constants.overlayCodeStart + 16, snesptrstart + 2, true, "Overlay Pointerp2");

            int peaAddr = Utils.PcToSnes(Constants.overlayCodeStart + 27);

            ROM.WriteShort(Constants.overlayCodeStart + 23, peaAddr, true, "Pea Addr (don't ask)");

            // TODO : Optimize that routine to be smaller.

            // 0x058000
            int pos = Constants.ExpandedOverlaySpace;
            int ptrPos = Constants.overlayCodeStart + 32;
            for (int i = 0; i < scene.ow.AllOverlays.Length; i++)
            {
                int snesaddr = Utils.PcToSnes(pos);
                ROM.WriteLong(ptrPos, snesaddr, true, "Overlay actual Pointers");
                ptrPos += 3;

                for (int t = 0; t < scene.ow.AllOverlays[i].TileDataList.Count; t++)
                {
                    ushort addr = (ushort)((scene.ow.AllOverlays[i].TileDataList[t].x * 2) + (scene.ow.AllOverlays[i].TileDataList[t].y * 128) + 0x2000);

                    // LDA TileID : STA $addr
                    // A9 (LDA #$)
                    // A2 (LDX #$)
                    // 8D (STA $xxxx)

                    // LDA :
                    ROM.Write(pos, 0xA9, true, "Overlay Data, LDA");
                    ROM.WriteShort(pos + 1, scene.ow.AllOverlays[i].TileDataList[t].tileId, true, "Overlay Data, TileID");
                    pos += 3;

                    // STA :
                    ROM.Write(pos, 0x8D, true, "Overlay Data, STA");
                    ROM.WriteShort(pos + 1, addr, true, "Overlay Data, TilePos");
                    pos += 3;
                }

                ROM.Write(pos, 0x6B, true, "RTL"); // RTL
                pos++;
            }

            ROM.EndBlockLogWriting();
            return false;
        }

        public bool SaveOverworldTilesType(SceneOW scene)
        {
            ROM.StartBlockLogWriting("Overworld Tiles Types", Constants.overworldTilesType);
            for (int i = 0; i < 0x200; i++)
            {
                ROM.Write(Constants.overworldTilesType + i, scene.ow.AllTileTypes[i], true, "Tile ID" + i.ToString("D3") + " Type:" + scene.ow.AllTileTypes[i].ToString("D3"));
            }

            ROM.EndBlockLogWriting();
            return false;
        }

        // 0x06452A  // HOOK Replaced Code : INC $15 : LDA.b #$03
        // 1351C0 / 26D1C0 end of tilemap data where the jump code should be for DMA.

        /*
        public bool saveTitleScreen()
        {
            int pos = 0x1343C0;
            // 134AC0 = BG2
            for (int i = 0; i < 0x380; i++)
            {
                ROM.WriteShort(pos, mainForm.screenEditor.tilesBG1Buffer[i], true, "Screen");
                ROM.WriteShort(pos+0x700, mainForm.screenEditor.tilesBG2Buffer[i], true, "Screen");
                pos += 2;
            }

            return false;
        }
        */

        public bool SaveOverworldMessagesIDs(SceneOW scene)
        {
            ROM.StartBlockLogWriting("Overworld Messages IDs", Constants.overworldMessagesExpanded);

            for (int i = 0; i < Constants.NumberOfOWMaps; i++)
            {
                ROM.WriteShort(Constants.overworldMessagesExpanded + (i * 2), scene.ow.AllMaps[i].MessageID, true, "OW Message ID for map " + i.ToString("D3"));
            }

            ROM.EndBlockLogWriting();

            return false;
        }

        public bool SaveOverworldMusic(SceneOW scene)
        {
            ROM.StartBlockLogWriting("Overworld Musics IDs", Constants.overworldMusicBegining);

            for (int i = 0; i < 0x40; i++)
            {
                ROM.Write(Constants.overworldMusicBegining + i, scene.ow.AllMaps[i].Music[0], true, "OW Musics ID for map " + i.ToString("D3"));
                ROM.Write(Constants.overworldMusicZelda + i, scene.ow.AllMaps[i].Music[1], true, "OW Musics ID for map " + i.ToString("D3"));
                ROM.Write(Constants.overworldMusicMasterSword + i, scene.ow.AllMaps[i].Music[2], true, "OW Musics ID for map " + i.ToString("D3"));
                ROM.Write(Constants.overworldMusicAgahim + i, scene.ow.AllMaps[i].Music[3], true, "OW Musics ID for map " + i.ToString("D3"));
            }

            for (int i = 0; i < 0x40; i++)
            {
                ROM.Write(Constants.overworldMusicDW + i, scene.ow.AllMaps[i + 0x40].Music[0], true, "OW Musics ID for map " + (i + 64).ToString("D3"));
            }

            ROM.EndBlockLogWriting();

            return false;
        }

        public bool CompareArray(byte[] array1, byte[] array2)
        {
            if (array1.Length != array2.Length)
            {
                return false;
            }

            for (int i = 0; i < array1.Length; i++)
            {
                if (array1[i] != array2[i])
                {
                    return false;
                }
            }

            return true;
        }

        public bool SaveOverworldMaps(SceneOW scene)
        {
            for (int i = 0; i < Constants.NumberOfOWMaps; i++)
            {
                mapPointers1id[i] = -1;
                mapPointers2id[i] = -1;
            }

            int pos = 0x058000;
            for (int i = 0; i < Constants.NumberOfOWMaps; i++)
            {
                int npos = 0;
                byte[]
                    singleMap1 = new byte[512],
                    singleMap2 = new byte[512];

                for (int y = 0; y < 16; y++)
                {
                    for (int x = 0; x < 16; x++)
                    {
                        singleMap1[npos] = (byte)(scene.ow.Tile32List[npos + (i * 256)] & 0xFF);
                        singleMap2[npos] = (byte)((scene.ow.Tile32List[npos + (i * 256)] >> 8) & 0xFF);
                        npos++;
                    }
                }

                if (singleMap1.Length > 512)
                {
                    Console.WriteLine("Test.");
                }

                byte[] a = Compress.ALTTPCompressOverworld(singleMap1, 0, 256);
                byte[] b = Compress.ALTTPCompressOverworld(singleMap2, 0, 256);

                if (a == null || b == null)
                {
                    Console.WriteLine("Error compressing map gfx.");
                    return true;
                }

                mapDatap1[i] = new byte[a.Length];
                mapDatap2[i] = new byte[b.Length];
                if (i == 0x54)
                {
                    // Console.WriteLine((pos + a.Length).ToString("X6"));
                    // Console.WriteLine((pos + b.Length).ToString("X6"));
                }

                // 05FE1C
                // 05FE05

                // 05FFA7
                // 05FF78
                if ((pos + a.Length) >= 0x5FE70 && (pos + a.Length) <= 0x60000)
                {
                    pos = 0x60000;
                }

                if ((pos + a.Length) >= 0x6411F && (pos + a.Length) <= 0x70000)
                {
                    pos = Constants.OverworldMapDataOverflow; // 0x0F8780;
                }

                for (int j = 0; j < i; j++)
                {
                    if (CompareArray(a, mapDatap1[j]))
                    {
                        // Reuse pointer id j for P1 (a)
                        mapPointers1id[i] = j;
                    }

                    if (CompareArray(b, mapDatap2[j]))
                    {
                        // Reuse pointer id j for P2 (b)
                        mapPointers2id[i] = j;
                    }
                }

                // Before Saving it to the ROM check if it match an existing map already
                if (mapPointers1id[i] == -1)
                {
                    a.CopyTo(mapDatap1[i], 0);
                    int snesPos = Utils.PcToSnes(pos);
                    mapPointers1[i] = snesPos;
                    ROM.Write(Constants.compressedAllMap32PointersLow + 0 + (3 * i), (byte)(snesPos & 0xFF), WriteType.OverworldMapPointer);
                    ROM.Write(Constants.compressedAllMap32PointersLow + 1 + (3 * i), (byte)((snesPos >> 8) & 0xFF), WriteType.OverworldMapPointer);
                    ROM.Write(Constants.compressedAllMap32PointersLow + 2 + (3 * i), (byte)((snesPos >> 16) & 0xFF), WriteType.OverworldMapPointer);

                    /*
                    ROM.DATA[(Constants.compressedAllMap32PointersLow) + 0 + (int)(3 * i)] = (byte)(snesPos & 0xFF);
                    ROM.DATA[(Constants.compressedAllMap32PointersLow) + 1 + (int)(3 * i)] = (byte)((snesPos >> 8) & 0xFF);
                    ROM.DATA[(Constants.compressedAllMap32PointersLow) + 2 + (int)(3 * i)] = (byte)((snesPos >> 16) & 0xFF);
                    */

                    ROM.Write(pos, a);
                    for (int j = 0; j < a.Length; j++)
                    {
                        // ROM.DATA[pos] = a[j];
                        pos += 1;
                    }
                }
                else
                {
                    int snesPos = mapPointers1[mapPointers1id[i]];
                    ROM.Write(Constants.compressedAllMap32PointersLow + 0 + (3 * i), (byte)(snesPos & 0xFF), WriteType.OverworldMapPointer);
                    ROM.Write(Constants.compressedAllMap32PointersLow + 1 + (3 * i), (byte)((snesPos >> 8) & 0xFF), WriteType.OverworldMapPointer);
                    ROM.Write(Constants.compressedAllMap32PointersLow + 2 + (3 * i), (byte)((snesPos >> 16) & 0xFF), WriteType.OverworldMapPointer);

                    /*
                    ROM.DATA[(Constants.compressedAllMap32PointersLow) + 0 + (int)(3 * i)] = (byte)(snesPos & 0xFF);
                    ROM.DATA[(Constants.compressedAllMap32PointersLow) + 1 + (int)(3 * i)] = (byte)((snesPos >> 8) & 0xFF);
                    ROM.DATA[(Constants.compressedAllMap32PointersLow) + 2 + (int)(3 * i)] = (byte)((snesPos >> 16) & 0xFF);
                    */
                }

                if ((pos + b.Length) >= 0x5FE70 && (pos + b.Length) <= 0x60000)
                {
                    pos = 0x60000;
                }

                if ((pos + b.Length) >= 0x6411F && (pos + b.Length) <= 0x70000)
                {
                    pos = Constants.OverworldMapDataOverflow;
                }

                // Map2
                if (mapPointers2id[i] == -1)
                {
                    b.CopyTo(mapDatap2[i], 0);
                    int snesPos = Utils.PcToSnes(pos);
                    mapPointers2[i] = snesPos;

                    ROM.Write(Constants.compressedAllMap32PointersHigh + 0 + (3 * i), (byte)(snesPos & 0xFF), WriteType.OverworldMapPointer);
                    ROM.Write(Constants.compressedAllMap32PointersHigh + 1 + (3 * i), (byte)((snesPos >> 8) & 0xFF), WriteType.OverworldMapPointer);
                    ROM.Write(Constants.compressedAllMap32PointersHigh + 2 + (3 * i), (byte)((snesPos >> 16) & 0xFF), WriteType.OverworldMapPointer);

                    ROM.Write(pos, b);

                    for (int j = 0; j < b.Length; j++)
                    {
                        // ROM.DATA[pos] = b[j];
                        pos += 1;
                    }
                }
                else
                {
                    int snesPos = mapPointers2[mapPointers2id[i]];
                    /*
                    ROM.DATA[(Constants.compressedAllMap32PointersHigh) + 0 + (int)(3 * i)] = (byte)(snesPos & 0xFF);
                    ROM.DATA[(Constants.compressedAllMap32PointersHigh) + 1 + (int)(3 * i)] = (byte)((snesPos >> 8) & 0xFF);
                    ROM.DATA[(Constants.compressedAllMap32PointersHigh) + 2 + (int)(3 * i)] = (byte)((snesPos >> 16) & 0xFF);
                    */

                    ROM.Write(Constants.compressedAllMap32PointersHigh + 0 + (3 * i), (byte)(snesPos & 0xFF), WriteType.OverworldMapPointer);
                    ROM.Write(Constants.compressedAllMap32PointersHigh + 1 + (3 * i), (byte)((snesPos >> 8) & 0xFF), WriteType.OverworldMapPointer);
                    ROM.Write(Constants.compressedAllMap32PointersHigh + 2 + (3 * i), (byte)((snesPos >> 16) & 0xFF), WriteType.OverworldMapPointer);
                }
            }

            if (pos > 0x137FFF)
            {
                Console.WriteLine("Too many maps data " + pos.ToString("X6"));
                return true;
            }

            _ = SaveLargeMaps(scene);

            return false;

            // Console.WriteLine("Map Pos Length: " + pos.ToString("X6"));
            // Save32Tiles();
        }

        /// <summary>
        ///		Saves the overworld area layout (whether the area is big or small).
        ///		**** IMPORTANT **** this function changes how the big and small area transitioning works so the data in theses tables will NOT look the same as in a vanilla ROM.
        /// </summary>
        /// <param name="scene"> The active SceneOW. </param>
        /// <returns> True if the saving failed. </returns>
        public bool SaveLargeMaps(SceneOW scene)
        {
            string parentMapLine = string.Empty;

            string[] parentMap = new string[0x14];

            Console.WriteLine("\n");
            List<byte> checkedMap = new List<byte>();

            for (int i = 0; i < Constants.NumberOfOWMaps; i++)
            {
                ROM.Write(Constants.overworldScreenSize + i, (byte)scene.ow.AllMaps[i].Size);

                // Check 1: Write the map parent ID.
                ROM.Write(Constants.overworldMapParentIDExpanded + i, scene.ow.AllMaps[i].ParentID);
                parentMapLine += scene.ow.AllMaps[i].ParentID.ToString("X2").PadLeft(2, '0') + " ";

                if ((i + 1) % 8 == 0)
                {
                    parentMap[((i + 1) / 8) - 1] = parentMapLine;

                    parentMapLine = string.Empty;
                }

                int parentyPos = (scene.ow.AllMaps[i].ParentID % 0x40) / 8;
                int parentxPos = (scene.ow.AllMaps[i].ParentID % 0x40) % 8;

                //Console.WriteLine("Area: " + i.ToString("X2") + " X: " + parentxPos + " Y: " + parentyPos);

                // If we've already checked this map:
                if (checkedMap.Contains((byte)i))
                {
                    continue; // Ignore that map, we already checked it.
                }

                // The checks labeled as "Check 9" requires some explanation. This corrisponds to how much the game needs to adjust the
                // position of the BG2 tilemap relative to the one we are coming from when triggering a normal overworld transition.
                // The amount to adjust it by varies greatly depending on which direction we are coming from, what size of area we are
                // coming from, and what size of area we are going to. The values are also vastly different from what you would see in 
                // a vanilla ROM due to a bug in vanilla that caused certain transitions to not work at all. See the explanation in bank 0x02
                // of the disassembly about OverworldScreenTileMapChange_Masks for more details on the bug.
                // There are 4 values for each area, byScreen1, byScreen2, byScreen3, and byScreen4 that corrispond to a transition direction:
                // byScreen1 = right
                // byScreen2 = left
                // byScreen3 = down
                // byScreen4 = up

                // Each of the set values are for when the player is entering that area not leaving. For example, if we have 2 small areas:
                // 0x00  0x01
                // ┌──┐  ┌──┐
                // │ 0│->│ 0│
                // └──┘  └──┘
                // The byScreen1 value for area 0x01 is what will be applied to the tilemap when transitioning right.

                // 0x00  0x01
                // ┌──┐  ┌──┐
                // │ 0│<-│ 0│
                // └──┘  └──┘
                // The byScreen2 value for area 0x00 is what will be applied to the tilemap when transitioning left.

                // Each area, reguardless if it is a parent area or not, will have its own set of values for each transition. Meaning,
                // that if area 0x00 is a large area, it will have 4 of each byScreenX values for each quadrant. So if we have 2 large areas:
                // 0x00     0x02
                // ┌──┬──┐  ┌──┬──┐
                // │ 0│ 1│  │ 0│ 1│
                // ├──┼──┤  ├──┼──┤
                // │ 2│ 3│->│ 2│ 3│
                // └──┴──┘  └──┴──┘
                // The byScreen1 value for area 0x0A (the bottom left quadrant of area 0x02) is what will be applied to the tilemap
                // when transitioning right from area 0x09 (the bottom right quadrant of area 0x00.)

                // Most of the transitions function with a default value such as when transitioning from one small area to another (see the
                // initialization of byScreen1Small for the default value for transitioning right to another area). But there are many cases 
                // where more or less of an adjustment is required. These usually take the form of when the top left corner tilemap needs to
                // be moved to match the new area's. For example:
                // 0x00  0x01
                // ┌──┬──┐
                // │ 0│ 1│
                // ├──┼──┤  ┌──┐
                // │ 2│ 3│->│ 0│
                // └──┴──┘  └──┘
                // This adjustment is needed to bring the top left corner down to match the top of the small area. 

                // 0x00 
                // ┌──┬──┐
                // │ 0│ 1│
                // ├──┼──┤
                // │ 2│ 3│
                // └──┴──┘
                //      ↓
                //    ┌──┐
                //    │ 0│  0x01
                //    └──┘
                // This adjustment is needed to bring the top left corner more to the right to match left side of the small area.

                // Some adjustments are needed to counteract the offset that is already applied to the tilemap.
                // For example:
                // ┌──┬──┐
                // │ 0│ 1│ 0x00
                // ├──┼──┤
                // │ 2│ 3│
                // └──┴──┘
                //      ↓
                // ┌──┬──┐
                // │ 0│ 1│ 0x10
                // ├──┼──┤
                // │ 2│ 3│
                // └──┴──┘
                // An adjustment is needed in area 0x11 (quadrant 1 of area 0x10) when transitioning down on the right hand side of
                // area 0x00 to keep the left hand side of the tilemap alligned where it is and to prevent it from aligning with area 0x11.

                // Etc. etc.
                // When testing these values you should walk back and forth between the 2 areas at least twice as the tilemap will wrap
                // around and the error will not always show up on the first transition, especially with small areas.

                // This switch case sets up a bunch of camera transition related vars depending on what their neighbors are.
                // The vars will change depending on how different sized areas are tiled against eachother.
                switch (scene.ow.AllMaps[i].Size)
                {
                    case ScreenSize.Small:
                        ROM.WriteShort(Constants.transition_target_northExpanded + (i * 2), (ushort)((parentyPos * 0x0200) - 0x00E0));
                        ROM.WriteShort(Constants.transition_target_westExpanded + (i * 2), (ushort)((parentxPos * 0x0200) - 0x0100));

                        ROM.WriteShort(Constants.overworldTransitionPositionXExpanded + (i * 2), parentxPos * 0x0200);
                        ROM.WriteShort(Constants.overworldTransitionPositionYExpanded + (i * 2), parentyPos * 0x0200);

                        // byScreen1 = Transitioning right.
                        ushort byScreen1Small = 0x0060;

                        // Just to make sure where don't try to read outside of the array.
                        if ((i % 0x40) - 1 >= 0)
                        {
                            OverworldMap westNeighbor = scene.ow.AllMaps[i - 1];

                            // ┌──┬──┐
                            // │ 0│ 1│
                            // ├──┼──┤  ┌──┐
                            // │ 2│ 3│->│ 0│
                            // └──┴──┘  └──┘
                            // A right transition from the bottom right quadrant of a large area to a small area.
                            if (westNeighbor.Size == ScreenSize.Large && westNeighbor.Quadrant == ScreenQuadrant.BottomRight)
                            {
                                byScreen1Small = 0xF060;
                            }

                            // ┌──┐
                            // │ 0│
                            // ├──┤  ┌──┐
                            // │ 2│->│ 0│
                            // └──┘  └──┘
                            // A right transition from the bottom quadrant of a tall area to a small area.
                            if (westNeighbor.Size == ScreenSize.Tall && westNeighbor.Quadrant == ScreenQuadrant.BottomLeft)
                            {
                                byScreen1Small = 0xF060;
                            }
                        }

                        ROM.WriteShort(Constants.OverworldScreenTileMapChangeByScreen1Expanded + (i * 2), byScreen1Small);

                        // byScreen2 = Transitioning left.
                        ushort byScreen2Small = 0x0040;

                        // Just to make sure where don't try to read outside of the array.
                        if ((i % 0x40) + 1 < 0x40 && i + 1 < Constants.NumberOfOWMaps)
                        {
                            OverworldMap eastNeighbor = scene.ow.AllMaps[i + 1];

                            //       ┌──┬──┐
                            //       │ 0│ 1│
                            // ┌──┐  ├──┼──┤
                            // │ 0│<-│ 2│ 3│
                            // └──┘  └──┴──┘
                            // A left transition from the bottom left quadrant of a large area to a small area.
                            if (eastNeighbor.Size == ScreenSize.Large && eastNeighbor.Quadrant == ScreenQuadrant.BottomLeft)
                            {
                                byScreen2Small = 0xF040;
                            }

                            //       ┌──┐
                            //       │ 0│
                            // ┌──┐  ├──┤
                            // │ 0│<-│ 2│
                            // └──┘  └──┘
                            // A left transition from the bottom quadrant of a tall area to a small area.
                            if (eastNeighbor.Size == ScreenSize.Tall && eastNeighbor.Quadrant == ScreenQuadrant.BottomLeft)
                            {
                                byScreen2Small = 0xF040;
                            }
                        }

                        ROM.WriteShort(Constants.OverworldScreenTileMapChangeByScreen2Expanded + (i * 2), byScreen2Small);

                        // byScree3 = Transitioning down.
                        ushort byScreen3Small = 0x1800;

                        // Just to make sure we don't try to read outside of the array.
                        if ((i % 0x40) - 8 >= 0)
                        {
                            OverworldMap northNeighbor = scene.ow.AllMaps[i - 8];

                            // ┌──┬──┐
                            // │ 0│ 1│
                            // ├──┼──┤
                            // │ 2│ 3│
                            // └──┴──┘
                            //      ↓
                            //    ┌──┐
                            //    │ 0│
                            //    └──┘
                            // A down transition from the bottom right quadrant of a large area to a small area.
                            if (northNeighbor.Size == ScreenSize.Large && northNeighbor.Quadrant == ScreenQuadrant.BottomRight)
                            {
                                byScreen3Small = 0x17C0;
                            }

                            // ┌──┬──┐
                            // │ 0│ 1│
                            // └──┴──┘
                            //      ↓
                            //    ┌──┐
                            //    │ 0│
                            //    └──┘
                            // A down transition from the right quadrant of a wide area to a small area.
                            if (northNeighbor.Size == ScreenSize.Wide && northNeighbor.Quadrant == ScreenQuadrant.TopRight)
                            {
                                byScreen3Small = 0x17C0;
                            }
                        }

                        ROM.WriteShort(Constants.OverworldScreenTileMapChangeByScreen3Expanded + (i * 2), byScreen3Small);

                        // byScree4 = Transitioning up.
                        ushort byScreen4Small = 0x1000;

                        // Just to make sure we don't try to read outside of the array.
                        if ((i % 0x40) + 8 < 0x40 && i + 8 < Constants.NumberOfOWMaps)
                        {
                            OverworldMap southNeighbor = scene.ow.AllMaps[i + 8];

                            //    ┌──┐
                            //    │ 0│
                            //    └──┘
                            //      ↑
                            // ┌──┬──┐
                            // │ 0│ 1│
                            // ├──┼──┤
                            // │ 2│ 3│
                            // └──┴──┘
                            // An up transition from the top right quadrant of a large area to a small area.
                            if (southNeighbor.Size == ScreenSize.Large && southNeighbor.Quadrant == ScreenQuadrant.TopRight)
                            {
                                byScreen4Small = 0x0FC0;
                            }


                            //    ┌──┐
                            //    │ 0│
                            //    └──┘
                            //      ↑
                            // ┌──┬──┐
                            // │ 0│ 1│
                            // └──┴──┘
                            // An up transition from the right quadrant of a wide area to a small area.
                            if (southNeighbor.Size == ScreenSize.Wide && southNeighbor.Quadrant == ScreenQuadrant.TopRight)
                            {
                                byScreen4Small = 0x0FC0;
                            }
                        }

                        ROM.WriteShort(Constants.OverworldScreenTileMapChangeByScreen4Expanded + (i * 2), byScreen4Small);

                        checkedMap.Add((byte)i);

                        break;

                    case ScreenSize.Large:
                        // Check 5 and 6
                        ROM.WriteShort(Constants.transition_target_northExpanded + (i * 2) + 00, (ushort)((parentyPos * 0x0200) - 0x00E0)); // (ushort) is used to reduce the int to 2 bytes.
                        ROM.WriteShort(Constants.transition_target_westExpanded + (i * 2) + 00, (ushort)((parentxPos * 0x0200) - 0x0100));

                        ROM.WriteShort(Constants.transition_target_northExpanded + (i * 2) + 02, (ushort)((parentyPos * 0x0200) - 0x00E0));
                        ROM.WriteShort(Constants.transition_target_westExpanded + (i * 2) + 02, (ushort)((parentxPos * 0x0200) - 0x0100));

                        ROM.WriteShort(Constants.transition_target_northExpanded + (i * 2) + 16, (ushort)((parentyPos * 0x0200) - 0x00E0));
                        ROM.WriteShort(Constants.transition_target_westExpanded + (i * 2) + 16, (ushort)((parentxPos * 0x0200) - 0x0100));

                        ROM.WriteShort(Constants.transition_target_northExpanded + (i * 2) + 18, (ushort)((parentyPos * 0x0200) - 0x00E0));
                        ROM.WriteShort(Constants.transition_target_westExpanded + (i * 2) + 18, (ushort)((parentxPos * 0x0200) - 0x0100));

                        // Check 7 and 8
                        ROM.WriteShort(Constants.overworldTransitionPositionXExpanded + (i * 2) + 00, parentxPos * 0x0200);
                        ROM.WriteShort(Constants.overworldTransitionPositionYExpanded + (i * 2) + 00, parentyPos * 0x0200);

                        ROM.WriteShort(Constants.overworldTransitionPositionXExpanded + (i * 2) + 02, parentxPos * 0x0200);
                        ROM.WriteShort(Constants.overworldTransitionPositionYExpanded + (i * 2) + 02, parentyPos * 0x0200);

                        ROM.WriteShort(Constants.overworldTransitionPositionXExpanded + (i * 2) + 16, parentxPos * 0x0200);
                        ROM.WriteShort(Constants.overworldTransitionPositionYExpanded + (i * 2) + 16, parentyPos * 0x0200);

                        ROM.WriteShort(Constants.overworldTransitionPositionXExpanded + (i * 2) + 18, parentxPos * 0x0200);
                        ROM.WriteShort(Constants.overworldTransitionPositionYExpanded + (i * 2) + 18, parentyPos * 0x0200);

                        // Check 9

                        // byScreen1 = Transitioning right.
                        ushort[] byScreen1Large = { 0x0060, 0x0060, 0x1060, 0x1060 };

                        // Just to make sure we don't try to read outside of the array.
                        if ((i % 0x40) - 1 >= 0)
                        {
                            OverworldMap westNeighbor = scene.ow.AllMaps[i - 1];

                            if (westNeighbor.Size == ScreenSize.Large)
                            {
                                switch (westNeighbor.Quadrant)
                                {
                                    // ┌──┬──┐  ┌──┬──┐
                                    // │ 0│ 1│  │ 0│ 1│
                                    // ├──┼──┤  ├──┼──┤
                                    // │ 2│ 3│->│ 2│ 3│
                                    // └──┴──┘  └──┴──┘
                                    // A right transition from the bottom right quadrant of a large area to the bototm left quadrant of a large area.
                                    case ScreenQuadrant.TopRight:
                                        byScreen1Large[2] = 0x0060;
                                        break;

                                    // ┌──┬──┐  
                                    // │ 0│ 1│  
                                    // ├──┼──┤  ┌──┬──┐
                                    // │ 2│ 3│->│ 0│ 1│
                                    // └──┴──┘  ├──┼──┤
                                    //          │ 2│ 3│
                                    //          └──┴──┘
                                    // A right transition from the bottom right quadrant of a large area to the top left quadrant of a large area.
                                    case ScreenQuadrant.BottomRight:
                                        byScreen1Large[0] = 0xF060;
                                        break;
                                }
                            }

                            if (westNeighbor.Size == ScreenSize.Tall)
                            {
                                switch (westNeighbor.Quadrant)
                                {
                                    // ┌──┐  ┌──┬──┐
                                    // │ 0│  │ 0│ 1│
                                    // ├──┤  ├──┼──┤
                                    // │ 2│->│ 2│ 3│
                                    // └──┘  └──┴──┘
                                    // A right transition from the bottom quadrant of a tall area to the bototm left quadrant of a large area.
                                    case ScreenQuadrant.TopLeft:
                                        byScreen1Large[2] = 0x0060;
                                        break;

                                    // ┌──┐  
                                    // │ 0│  
                                    // ├──┤  ┌──┬──┐
                                    // │ 2│->│ 0│ 1│
                                    // └──┘  ├──┼──┤
                                    //       │ 2│ 3│
                                    //       └──┴──┘
                                    // A right transition from the bottom quadrant of a tall area to the top left quadrant of a large area.
                                    case ScreenQuadrant.BottomLeft:
                                        byScreen1Large[0] = 0xF060;
                                        break;
                                }
                            }
                        }

                        ROM.WriteShort(Constants.OverworldScreenTileMapChangeByScreen1Expanded + (i * 2) + 00, byScreen1Large[0]);
                        ROM.WriteShort(Constants.OverworldScreenTileMapChangeByScreen1Expanded + (i * 2) + 02, byScreen1Large[1]);
                        ROM.WriteShort(Constants.OverworldScreenTileMapChangeByScreen1Expanded + (i * 2) + 16, byScreen1Large[2]);
                        ROM.WriteShort(Constants.OverworldScreenTileMapChangeByScreen1Expanded + (i * 2) + 18, byScreen1Large[3]);

                        // byScreen2 = Transitioning left.
                        ushort[] byScreen2Large = { 0x0080, 0x0080, 0x1080, 0x1080 };

                        // Just to make sure we don't try to read outside of the array.
                        if ((i % 0x40) + 2 < 0x40 && i + 2 < Constants.NumberOfOWMaps)
                        {
                            OverworldMap eastNeighbor = scene.ow.AllMaps[i + 2];

                            if (eastNeighbor.Size == ScreenSize.Large)
                            {
                                switch (eastNeighbor.Quadrant)
                                {
                                    // ┌──┬──┐  ┌──┬──┐
                                    // │ 0│ 1│  │ 0│ 1│
                                    // ├──┼──┤  ├──┼──┤
                                    // │ 2│ 3│<-│ 2│ 3│
                                    // └──┴──┘  └──┴──┘
                                    // A left transition from the bottom left quadrant of a large area to the bottom right quadrant of a large area.
                                    case ScreenQuadrant.TopLeft:
                                        byScreen2Large[3] = 0x0080;
                                        break;

                                    //          ┌──┬──┐
                                    //          │ 0│ 1│
                                    // ┌──┬──┐  ├──┼──┤
                                    // │ 0│ 1│<-│ 2│ 3│
                                    // ├──┼──┤  └──┴──┘
                                    // │ 2│ 3│
                                    // └──┴──┘  
                                    // A left transition from the bottom left quadrant of a large area to the top right quadrant of a large area.
                                    case ScreenQuadrant.BottomLeft:
                                        byScreen2Large[1] = 0xF080;
                                        break;
                                }
                            }

                            if (eastNeighbor.Size == ScreenSize.Tall)
                            {
                                switch (eastNeighbor.Quadrant)
                                {
                                    // ┌──┬──┐  ┌──┐
                                    // │ 0│ 1│  │ 0│
                                    // ├──┼──┤  ├──┤
                                    // │ 2│ 3│<-│ 2│
                                    // └──┴──┘  └──┘
                                    // A left transition from the bottom quadrant of a tall area to the bottom right quadrant of a large area.
                                    case ScreenQuadrant.TopLeft:
                                        byScreen2Large[3] = 0x0080;
                                        break;

                                    //          ┌──┐
                                    //          │ 0│
                                    // ┌──┬──┐  ├──┤
                                    // │ 0│ 1│<-│ 2│
                                    // ├──┼──┤  └──┘
                                    // │ 2│ 3│
                                    // └──┴──┘  
                                    // A left transition from the bottom quadrant of a tall area to the top right quadrant of a large area.
                                    case ScreenQuadrant.BottomLeft:
                                        byScreen2Large[1] = 0xF080;
                                        break;
                                }
                            }
                        }

                        ROM.WriteShort(Constants.OverworldScreenTileMapChangeByScreen2Expanded + (i * 2) + 00, byScreen2Large[0]);
                        ROM.WriteShort(Constants.OverworldScreenTileMapChangeByScreen2Expanded + (i * 2) + 02, byScreen2Large[1]);
                        ROM.WriteShort(Constants.OverworldScreenTileMapChangeByScreen2Expanded + (i * 2) + 16, byScreen2Large[2]);
                        ROM.WriteShort(Constants.OverworldScreenTileMapChangeByScreen2Expanded + (i * 2) + 18, byScreen2Large[3]);

                        // byScreen3 = Transitioning down.
                        ushort[] byScreen3Large = { 0x1800, 0x1840, 0x1800, 0x1840 };

                        // Just to make sure we don't try to read outside of the array.
                        if ((i % 0x40) - 8 >= 0)
                        {
                            OverworldMap northNeighbor = scene.ow.AllMaps[i - 8];

                            if (northNeighbor.Size == ScreenSize.Large)
                            {
                                switch (northNeighbor.Quadrant)
                                {
                                    // ┌──┬──┐
                                    // │ 0│ 1│
                                    // ├──┼──┤
                                    // │ 2│ 3│
                                    // └──┴──┘
                                    //      ↓
                                    // ┌──┬──┐
                                    // │ 0│ 1│
                                    // ├──┼──┤
                                    // │ 2│ 3│
                                    // └──┴──┘
                                    // A down transition from the bottom right quadrant of a large area to the top right quadrant of a large area.
                                    case ScreenQuadrant.BottomLeft:
                                        byScreen3Large[1] = 0x1800;
                                        break;


                                    // ┌──┬──┐
                                    // │ 0│ 1│
                                    // ├──┼──┤
                                    // │ 2│ 3│
                                    // └──┴──┘
                                    //      ↓
                                    //     ┌──┬──┐
                                    //     │ 0│ 1│
                                    //     ├──┼──┤
                                    //     │ 2│ 3│
                                    //     └──┴──┘
                                    // A down transition from the bottom right quadrant of a large area to the top left quadrant of a large area.
                                    case ScreenQuadrant.BottomRight:
                                        byScreen3Large[0] = 0x17C0;
                                        break;
                                }
                            }

                            if (northNeighbor.Size == ScreenSize.Wide)
                            {
                                switch (northNeighbor.Quadrant)
                                {
                                    // ┌──┬──┐
                                    // │ 0│ 1│
                                    // └──┴──┘
                                    //      ↓
                                    // ┌──┬──┐
                                    // │ 0│ 1│
                                    // ├──┼──┤
                                    // │ 2│ 3│
                                    // └──┴──┘
                                    // A down transition from the right quadrant of a wide area to the top right quadrant of a large area.
                                    case ScreenQuadrant.TopLeft:
                                        byScreen3Large[1] = 0x1800;
                                        break;

                                    // ┌──┬──┐
                                    // │ 0│ 1│
                                    // └──┴──┘
                                    //      ↓
                                    //     ┌──┬──┐
                                    //     │ 0│ 1│
                                    //     ├──┼──┤
                                    //     │ 2│ 3│
                                    //     └──┴──┘
                                    // A down transition from the right quadrant of a wide area to the top left quadrant of a large area.
                                    case ScreenQuadrant.TopRight:
                                        byScreen3Large[0] = 0x17C0;
                                        break;
                                }
                            }
                        }

                        ROM.WriteShort(Constants.OverworldScreenTileMapChangeByScreen3Expanded + (i * 2) + 00, byScreen3Large[0]);
                        ROM.WriteShort(Constants.OverworldScreenTileMapChangeByScreen3Expanded + (i * 2) + 02, byScreen3Large[1]);
                        ROM.WriteShort(Constants.OverworldScreenTileMapChangeByScreen3Expanded + (i * 2) + 16, byScreen3Large[2]);
                        ROM.WriteShort(Constants.OverworldScreenTileMapChangeByScreen3Expanded + (i * 2) + 18, byScreen3Large[3]);

                        // byScreen4 = Transitioning up.
                        ushort[] byScreen4Large = { 0x2000, 0x2040, 0x2000, 0x2040 };

                        // Just to make sure we don't try to read outside of the array.
                        if ((i % 0x40) + 16 < 0x40 && i + 16 < Constants.NumberOfOWMaps)
                        {
                            OverworldMap southNeighbor = scene.ow.AllMaps[i + 16];

                            if (southNeighbor.Size == ScreenSize.Large)
                            {
                                switch (southNeighbor.Quadrant)
                                {
                                    // ┌──┬──┐
                                    // │ 0│ 1│
                                    // ├──┼──┤
                                    // │ 2│ 3│
                                    // └──┴──┘
                                    //      ↑
                                    // ┌──┬──┐
                                    // │ 0│ 1│
                                    // ├──┼──┤
                                    // │ 2│ 3│
                                    // └──┴──┘
                                    // An up transition from the top right quadrant of a large area to the bottom right quadrant of a large area.
                                    case ScreenQuadrant.TopLeft:
                                        byScreen4Large[3] = 0x2000;
                                        break;

                                    //     ┌──┬──┐
                                    //     │ 0│ 1│
                                    //     ├──┼──┤
                                    //     │ 2│ 3│
                                    //     └──┴──┘
                                    //      ↑
                                    // ┌──┬──┐
                                    // │ 0│ 1│
                                    // ├──┼──┤
                                    // │ 2│ 3│
                                    // └──┴──┘
                                    // An up transition from the top right quadrant of a large area to the bottom left quadrant of a large area.
                                    case ScreenQuadrant.TopRight:
                                        byScreen4Large[2] = 0x1FC0;
                                        break;
                                }
                            }

                            if (southNeighbor.Size == ScreenSize.Wide)
                            {
                                switch (southNeighbor.Quadrant)
                                {
                                    // ┌──┬──┐
                                    // │ 0│ 1│
                                    // ├──┼──┤
                                    // │ 2│ 3│
                                    // └──┴──┘
                                    //      ↑
                                    // ┌──┬──┐
                                    // │ 0│ 1│
                                    // └──┴──┘
                                    // An up transition from the right quadrant of a wide area to the bottom right quadrant of a large area.
                                    case ScreenQuadrant.TopLeft:
                                        byScreen4Large[3] = 0x2000;
                                        break;

                                    //     ┌──┬──┐
                                    //     │ 0│ 1│
                                    //     ├──┼──┤
                                    //     │ 2│ 3│
                                    //     └──┴──┘
                                    //      ↑
                                    // ┌──┬──┐
                                    // │ 0│ 1│
                                    // └──┴──┘
                                    // An up transition from the right quadrant of a wide area to the bottom left quadrant of a large area.
                                    case ScreenQuadrant.TopRight:
                                        byScreen4Large[2] = 0x1FC0;
                                        break;
                                }
                            }
                        }

                        ROM.WriteShort(Constants.OverworldScreenTileMapChangeByScreen4Expanded + (i * 2) + 00, byScreen4Large[0]);
                        ROM.WriteShort(Constants.OverworldScreenTileMapChangeByScreen4Expanded + (i * 2) + 02, byScreen4Large[1]);
                        ROM.WriteShort(Constants.OverworldScreenTileMapChangeByScreen4Expanded + (i * 2) + 16, byScreen4Large[2]);
                        ROM.WriteShort(Constants.OverworldScreenTileMapChangeByScreen4Expanded + (i * 2) + 18, byScreen4Large[3]);

                        checkedMap.Add((byte)(i + 0));
                        checkedMap.Add((byte)(i + 1));
                        checkedMap.Add((byte)(i + 8));
                        checkedMap.Add((byte)(i + 9));

                        break;

                    case ScreenSize.Wide:
                        // Check 5 and 6
                        ROM.WriteShort(Constants.transition_target_northExpanded + (i * 2) + 00, (ushort)((parentyPos * 0x0200) - 0x00E0)); // (ushort) is used to reduce the int to 2 bytes.
                        ROM.WriteShort(Constants.transition_target_westExpanded + (i * 2) + 00, (ushort)((parentxPos * 0x0200) - 0x0100));

                        ROM.WriteShort(Constants.transition_target_northExpanded + (i * 2) + 02, (ushort)((parentyPos * 0x0200) - 0x00E0));
                        ROM.WriteShort(Constants.transition_target_westExpanded + (i * 2) + 02, (ushort)((parentxPos * 0x0200) - 0x0100));

                        // Check 7 and 8
                        ROM.WriteShort(Constants.overworldTransitionPositionXExpanded + (i * 2) + 00, parentxPos * 0x0200);
                        ROM.WriteShort(Constants.overworldTransitionPositionYExpanded + (i * 2) + 00, parentyPos * 0x0200);

                        ROM.WriteShort(Constants.overworldTransitionPositionXExpanded + (i * 2) + 02, parentxPos * 0x0200);
                        ROM.WriteShort(Constants.overworldTransitionPositionYExpanded + (i * 2) + 02, parentyPos * 0x0200);

                        // Check 9

                        // byScreen1 = Transitioning right.
                        ushort[] byScreen1Wide = { 0x0060, 0x0060 };

                        // Just to make sure we don't try to read outside of the array.
                        if ((i % 0x40) - 1 >= 0)
                        {
                            OverworldMap westNeighbor = scene.ow.AllMaps[i - 1];

                            // ┌──┬──┐
                            // │ 0│ 1│
                            // ├──┼──┤  ┌──┬──┐
                            // │ 2│ 3│->│ 0│ 1│
                            // └──┴──┘  └──┴──┘
                            // A right transition from the bottom right quadrant of a large area to the left quadrant of a wide area.
                            if (westNeighbor.Size == ScreenSize.Large && westNeighbor.Quadrant == ScreenQuadrant.BottomRight)
                            {
                                byScreen1Wide[0] = 0xF060;
                            }

                            // ┌──┐
                            // │ 0│
                            // ├──┤  ┌──┬──┐
                            // │ 2│->│ 0│ 1│
                            // └──┘  └──┴──┘
                            // A right transition from the bottom quadrant of a tall area to the left quadrant of a wide area.
                            // If the area to the west of the left quadrant is the bottom quadrant of a tall area:
                            if (westNeighbor.Size == ScreenSize.Tall && westNeighbor.Quadrant == ScreenQuadrant.BottomLeft)
                            {
                                byScreen1Wide[0] = 0xF060;
                            }
                        }

                        ROM.WriteShort(Constants.OverworldScreenTileMapChangeByScreen1Expanded + (i * 2) + 00, byScreen1Wide[0]);
                        ROM.WriteShort(Constants.OverworldScreenTileMapChangeByScreen1Expanded + (i * 2) + 02, byScreen1Wide[1]);

                        // byScreen2 = Transitioning left.
                        ushort[] byScreen2Wide = { 0x0080, 0x0080 };

                        // Just to make sure we don't try to read outside of the array.
                        if ((i % 0x40) + 2 < 0x40 && i + 2 < Constants.NumberOfOWMaps)
                        {
                            OverworldMap eastNeighbor = scene.ow.AllMaps[i + 2];

                            //          ┌──┬──┐
                            //          │ 0│ 1│
                            // ┌──┬──┐  ├──┼──┤
                            // │ 0│ 1│<-│ 2│ 3│
                            // └──┴──┘  └──┴──┘
                            // A left transition from the bottom left quadrant of a large area to the right quadrant of a wide area.
                            if (eastNeighbor.Size == ScreenSize.Large)
                            {
                                if (eastNeighbor.Quadrant == ScreenQuadrant.BottomLeft)
                                {
                                    byScreen2Wide[1] = 0xF080;
                                }
                            }

                            //          ┌──┐
                            //          │ 0│
                            // ┌──┬──┐  ├──┤
                            // │ 0│ 1│<-│ 2│
                            // └──┴──┘  └──┘
                            // A left transition from the bottom quadrant of a tall area to the right quadrant of a wide area.
                            if (eastNeighbor.Size == ScreenSize.Tall)
                            {
                                if (eastNeighbor.Quadrant == ScreenQuadrant.BottomLeft)
                                {
                                    byScreen2Wide[1] = 0xF080;
                                }
                            }
                        }

                        ROM.WriteShort(Constants.OverworldScreenTileMapChangeByScreen2Expanded + (i * 2) + 00, byScreen2Wide[0]);
                        ROM.WriteShort(Constants.OverworldScreenTileMapChangeByScreen2Expanded + (i * 2) + 02, byScreen2Wide[1]);

                        // byScreen3 = Transitioning down.
                        ushort[] byScreen3Wide = { 0x1800, 0x1840 };

                        // Just to make sure we don't try to read outside of the array.
                        if ((i % 0x40) - 8 >= 0)
                        {
                            OverworldMap northNeighbor = scene.ow.AllMaps[i - 8];

                            if (northNeighbor.Size == ScreenSize.Large)
                            {
                                switch (northNeighbor.Quadrant)
                                {
                                    // ┌──┬──┐
                                    // │ 0│ 1│
                                    // ├──┼──┤
                                    // │ 2│ 3│
                                    // └──┴──┘
                                    //      ↓
                                    // ┌──┬──┐
                                    // │ 0│ 1│
                                    // └──┴──┘
                                    // A down transition from the bottom right quadrant of a large area to the right quadrant of a wide area.
                                    case ScreenQuadrant.BottomLeft:
                                        byScreen3Wide[1] = 0x1800;
                                        break;

                                    // ┌──┬──┐
                                    // │ 0│ 1│
                                    // ├──┼──┤
                                    // │ 2│ 3│
                                    // └──┴──┘
                                    //      ↓
                                    //     ┌──┬──┐
                                    //     │ 0│ 1│
                                    //     └──┴──┘
                                    // A down transition from the bottom right quadrant of a large area to the left quadrant of a tall area.
                                    // If the area to the north of the left quadrant is the bottom right quadrant of a large area:
                                    case ScreenQuadrant.BottomRight:
                                        byScreen3Wide[0] = 0x17C0;
                                        break;
                                }
                            }

                            if (northNeighbor.Size == ScreenSize.Wide)
                            {
                                switch (northNeighbor.Quadrant)
                                {
                                    // ┌──┬──┐
                                    // │ 0│ 1│
                                    // └──┴──┘
                                    //      ↓
                                    // ┌──┬──┐
                                    // │ 0│ 1│
                                    // └──┴──┘
                                    // A down transition from the right quadrant of a wide area to the right quadrant of a wide area.
                                    // If the area to the north of the left quadrant is the left quadrant of a wide area:
                                    case ScreenQuadrant.TopLeft:
                                        byScreen3Wide[1] = 0x1800;
                                        break;

                                    // ┌──┬──┐
                                    // │ 0│ 1│
                                    // └──┴──┘
                                    //      ↓
                                    //     ┌──┬──┐
                                    //     │ 0│ 1│
                                    //     └──┴──┘
                                    // A down transition from the right quadrant of a wide area to the left quadrant of a wide area.
                                    case ScreenQuadrant.TopRight:
                                        byScreen3Wide[0] = 0x07C0;
                                        break;
                                }
                            }
                        }

                        ROM.WriteShort(Constants.OverworldScreenTileMapChangeByScreen3Expanded + (i * 2) + 00, byScreen3Wide[0]);
                        ROM.WriteShort(Constants.OverworldScreenTileMapChangeByScreen3Expanded + (i * 2) + 02, byScreen3Wide[1]);

                        // byScreen4 = Transitioning up.
                        ushort[] byScreen4Wide = { 0x1000, 0x1040 };

                        // Just to make sure we don't try to read outside of the array.
                        if ((i % 0x40) + 8 < 0x40 && i + 8 < Constants.NumberOfOWMaps)
                        {
                            OverworldMap southNeighbor = scene.ow.AllMaps[i + 8];

                            if (southNeighbor.Size == ScreenSize.Large)
                            {
                                switch (southNeighbor.Quadrant)
                                {
                                    // ┌──┬──┐
                                    // │ 0│ 1│
                                    // └──┴──┘
                                    //      ↑
                                    // ┌──┬──┐
                                    // │ 0│ 1│
                                    // ├──┼──┤
                                    // │ 2│ 3│
                                    // └──┴──┘
                                    // An up transition from the top right quadrant of a large area to the right quadrant of a wide area.
                                    case ScreenQuadrant.TopLeft:
                                        byScreen4Wide[1] = 0x1000;
                                        break;

                                    //     ┌──┬──┐
                                    //     │ 0│ 1│
                                    //     └──┴──┘
                                    //      ↑
                                    // ┌──┬──┐
                                    // │ 0│ 1│
                                    // ├──┼──┤
                                    // │ 2│ 3│
                                    // └──┴──┘
                                    // An up transition from the top right quadrant of a large area to the left quadrant of a wide area.
                                    case ScreenQuadrant.TopRight:
                                        byScreen4Wide[0] = 0x0FC0;
                                        break;
                                }
                            }

                            // If the area to the south of the left quadrant is the right quadrant of a wide area:
                            if (southNeighbor.Size == ScreenSize.Wide)
                            {
                                if (southNeighbor.Quadrant == ScreenQuadrant.TopRight)
                                {
                                    byScreen4Wide[0] = 0x0FC0;
                                }

                                switch (southNeighbor.Quadrant)
                                {
                                    // ┌──┬──┐
                                    // │ 0│ 1│
                                    // └──┴──┘
                                    //      ↑
                                    // ┌──┬──┐
                                    // │ 0│ 1│
                                    // └──┴──┘
                                    // An up transition from the right quadrant of a wide area to the right quadrant of a wide area.
                                    case ScreenQuadrant.TopLeft:
                                        byScreen4Wide[1] = 0x1000;
                                        break;

                                    //     ┌──┬──┐
                                    //     │ 0│ 1│
                                    //     └──┴──┘
                                    //      ↑
                                    // ┌──┬──┐
                                    // │ 0│ 1│
                                    // └──┴──┘
                                    // An up transition from the right quadrant of a wide area to the left quadrant of a wide area.
                                    case ScreenQuadrant.TopRight:
                                        byScreen4Wide[0] = 0x0FC0;
                                        break;
                                }
                            }
                        }

                        ROM.WriteShort(Constants.OverworldScreenTileMapChangeByScreen4Expanded + (i * 2) + 00, byScreen4Wide[0]);
                        ROM.WriteShort(Constants.OverworldScreenTileMapChangeByScreen4Expanded + (i * 2) + 02, byScreen4Wide[1]);

                        checkedMap.Add((byte)(i + 0));
                        checkedMap.Add((byte)(i + 1));

                        break;

                    case ScreenSize.Tall:
                        // Check 5 and 6
                        ROM.WriteShort(Constants.transition_target_northExpanded + (i * 2) + 00, (ushort)((parentyPos * 0x0200) - 0x00E0)); // (ushort) is used to reduce the int to 2 bytes.
                        ROM.WriteShort(Constants.transition_target_westExpanded + (i * 2) + 00, (ushort)((parentxPos * 0x0200) - 0x0100));

                        ROM.WriteShort(Constants.transition_target_northExpanded + (i * 2) + 16, (ushort)((parentyPos * 0x0200) - 0x00E0));
                        ROM.WriteShort(Constants.transition_target_westExpanded + (i * 2) + 16, (ushort)((parentxPos * 0x0200) - 0x0100));

                        // Check 7 and 8
                        ROM.WriteShort(Constants.overworldTransitionPositionXExpanded + (i * 2) + 00, parentxPos * 0x0200);
                        ROM.WriteShort(Constants.overworldTransitionPositionYExpanded + (i * 2) + 00, parentyPos * 0x0200);

                        ROM.WriteShort(Constants.overworldTransitionPositionXExpanded + (i * 2) + 16, parentxPos * 0x0200);
                        ROM.WriteShort(Constants.overworldTransitionPositionYExpanded + (i * 2) + 16, parentyPos * 0x0200);

                        // Check 9

                        // byScreen1 = Transitioning right.
                        ushort[] byScreen1Tall = { 0x0060, 0x1060 };

                        // Just to make sure we don't try to read outside of the array.
                        if ((i % 0x40) - 1 >= 0)
                        {
                            OverworldMap westNeighbor = scene.ow.AllMaps[i - 1];

                            if (westNeighbor.Size == ScreenSize.Large)
                            {
                                switch (westNeighbor.Quadrant)
                                {
                                    // ┌──┬──┐  ┌──┐
                                    // │ 0│ 1│  │ 0│
                                    // ├──┼──┤  ├──┤
                                    // │ 2│ 3│->│ 2│
                                    // └──┴──┘  └──┘
                                    // A right transition from the bottom right quadrant of a large area to the bottom quadrant of a tall area.
                                    case ScreenQuadrant.TopRight:
                                        byScreen1Tall[1] = 0x0060;
                                        break;

                                    // ┌──┬──┐  
                                    // │ 0│ 1│  
                                    // ├──┼──┤  ┌──┐
                                    // │ 2│ 3│->│ 0│
                                    // └──┴──┘  ├──┤
                                    //          │ 2│
                                    //          └──┘
                                    // A right transition from the bottom right quadrant of a large area to the top quadrant of a tall area.
                                    case ScreenQuadrant.BottomRight:
                                        byScreen1Tall[0] = 0xF060;
                                        break;
                                }
                            }

                            if (westNeighbor.Size == ScreenSize.Tall)
                            {
                                switch (westNeighbor.Quadrant)
                                {
                                    // ┌──┐  ┌──┐
                                    // │ 0│  │ 0│
                                    // ├──┤  ├──┤
                                    // │ 2│->│ 2│
                                    // └──┘  └──┘
                                    // A right transition from the bottom quadrant of a tall area to the bottom quadrant of a tall area.
                                    case ScreenQuadrant.TopLeft:
                                        byScreen1Tall[1] = 0x0060;
                                        break;

                                    // ┌──┐  
                                    // │ 0│  
                                    // ├──┤  ┌──┐
                                    // │ 2│->│ 0│
                                    // └──┘  ├──┤
                                    //       │ 2│
                                    //       └──┘
                                    // A right transition from the bottom quadrant of a tall area to the top quadrant of a tall area.
                                    case ScreenQuadrant.BottomLeft:
                                        byScreen1Tall[0] = 0xF060;
                                        break;
                                }
                            }
                        }

                        ROM.WriteShort(Constants.OverworldScreenTileMapChangeByScreen1Expanded + (i * 2) + 00, byScreen1Tall[0]);
                        ROM.WriteShort(Constants.OverworldScreenTileMapChangeByScreen1Expanded + (i * 2) + 16, byScreen1Tall[1]);

                        // byScreen2 = Transitioning left.
                        ushort[] byScreen2Tall = { 0x0040, 0x1040 };

                        // Just to make sure we don't try to read outside of the array.
                        if ((i % 0x40) + 1 < 0x40 && i + 1 < Constants.NumberOfOWMaps)
                        {
                            OverworldMap eastNeighbor = scene.ow.AllMaps[i + 1];

                            if (eastNeighbor.Size == ScreenSize.Large)
                            {
                                switch (eastNeighbor.Quadrant)
                                {
                                    // ┌──┐  ┌──┬──┐
                                    // │ 0│  │ 0│ 1│
                                    // ├──┤  ├──┼──┤
                                    // │ 2│<-│ 2│ 3│
                                    // └──┘  └──┴──┘
                                    // A left transition from the bottom left quadrant of a large area to the bottom quadrant of a tall area.
                                    case ScreenQuadrant.TopLeft:
                                        byScreen2Tall[1] = 0x0040;
                                        break;

                                    //       ┌──┬──┐
                                    //       │ 0│ 1│
                                    // ┌──┐  ├──┼──┤
                                    // │ 0│<-│ 2│ 3│
                                    // ├──┤  └──┴──┘
                                    // │ 2│
                                    // └──┘  
                                    // A left transition from the bottom left quadrant of a large area to the top quadrant of a tall area.
                                    case ScreenQuadrant.BottomLeft:
                                        byScreen2Tall[0] = 0xF040;
                                        break;
                                }
                            }

                            if (eastNeighbor.Size == ScreenSize.Tall)
                            {
                                switch (eastNeighbor.Quadrant)
                                {
                                    // ┌──┐  ┌──┐
                                    // │ 0│  │ 0│
                                    // ├──┤  ├──┤
                                    // │ 2│<-│ 2│
                                    // └──┘  └──┘
                                    // A left transition from the bottom quadrant of a tall area to the bottom quadrant of a tall area.
                                    case ScreenQuadrant.TopLeft:
                                        byScreen2Tall[1] = 0x0040;
                                        break;

                                    //       ┌──┐
                                    //       │ 0│
                                    // ┌──┐  ├──┤
                                    // │ 0│<-│ 2│
                                    // ├──┤  └──┘
                                    // │ 2│
                                    // └──┘  
                                    // A left transition from the bottom quadrant of a tall area to the top quadrant of a tall area.
                                    case ScreenQuadrant.BottomLeft:
                                        byScreen2Tall[0] = 0xF040;
                                        break;
                                }
                            }
                        }

                        ROM.WriteShort(Constants.OverworldScreenTileMapChangeByScreen2Expanded + (i * 2) + 00, byScreen2Tall[0]);
                        ROM.WriteShort(Constants.OverworldScreenTileMapChangeByScreen2Expanded + (i * 2) + 16, byScreen2Tall[1]);

                        // byScreen3 = Transitioning down.
                        ushort[] byScreen3Tall = { 0x1800, 0x1800 };

                        // Just to make sure we don't try to read outside of the array.
                        if ((i % 0x40) - 8 >= 0)
                        {
                            OverworldMap northNeighbor = scene.ow.AllMaps[i - 8];

                            // ┌──┬──┐
                            // │ 0│ 1│
                            // ├──┼──┤
                            // │ 2│ 3│
                            // └──┴──┘
                            //      ↓
                            //    ┌──┐
                            //    │ 0│
                            //    ├──┤
                            //    │ 2│
                            //    └──┘
                            // A down transition from the bottom right quadrant of a large area to the top quadrant of a tall area.
                            if (northNeighbor.Size == ScreenSize.Large && northNeighbor.Quadrant == ScreenQuadrant.BottomRight)
                            {
                                byScreen3Tall[0] = 0x17C0;
                            }

                            // ┌──┬──┐
                            // │ 0│ 1│
                            // └──┴──┘
                            //      ↓
                            //    ┌──┐
                            //    │ 0│
                            //    ├──┤
                            //    │ 2│
                            //    └──┘
                            // A down transition from the right quadrant of a wide area to the top quadrant of a tall area.
                            if (northNeighbor.Size == ScreenSize.Wide && northNeighbor.Quadrant == ScreenQuadrant.TopRight)
                            {
                                byScreen3Tall[0] = 0x17C0;
                            }
                        }

                        ROM.WriteShort(Constants.OverworldScreenTileMapChangeByScreen3Expanded + (i * 2) + 00, byScreen3Tall[0]);
                        ROM.WriteShort(Constants.OverworldScreenTileMapChangeByScreen3Expanded + (i * 2) + 16, byScreen3Tall[1]);

                        // byScreen4 = Transitioning up.
                        ushort[] byScreen4Tall = { 0x2000, 0x2000 };

                        // Just to make sure we don't try to read outside of the array.
                        if ((i % 0x40) + 16 < 0x40 && i + 16 < Constants.NumberOfOWMaps)
                        {
                            OverworldMap southNeighbor = scene.ow.AllMaps[i + 16];

                            //    ┌──┐
                            //    │ 0│
                            //    ├──┤
                            //    │ 2│
                            //    └──┘
                            //      ↑
                            // ┌──┬──┐
                            // │ 0│ 1│
                            // ├──┼──┤
                            // │ 2│ 3│
                            // └──┴──┘
                            // An up transition from the top right quadrant of a large area to the bottom quadrant of a tall area.
                            if (southNeighbor.Size == ScreenSize.Large && southNeighbor.Quadrant == ScreenQuadrant.TopRight)
                            {
                                byScreen4Tall[1] = 0x1FC0;
                            }

                            //    ┌──┐
                            //    │ 0│
                            //    ├──┤
                            //    │ 2│
                            //    └──┘
                            //      ↑
                            // ┌──┬──┐
                            // │ 0│ 1│
                            // └──┴──┘
                            // An up transition from the right quadrant of a wide area to the bottom quadrant of a tall area.
                            if (southNeighbor.Size == ScreenSize.Wide && southNeighbor.Quadrant == ScreenQuadrant.TopRight)
                            {
                                byScreen4Tall[1] = 0x1FC0;
                            }
                        }

                        ROM.WriteShort(Constants.OverworldScreenTileMapChangeByScreen4Expanded + (i * 2) + 00, byScreen4Tall[0]);
                        ROM.WriteShort(Constants.OverworldScreenTileMapChangeByScreen4Expanded + (i * 2) + 16, byScreen4Tall[1]);

                        checkedMap.Add((byte)(i + 0));
                        checkedMap.Add((byte)(i + 8));

                        break;
                }

                // Completed vars for the current area.
                Console.WriteLine("Completed Area vars for: " + i.ToString("X2"));
            }

            Console.WriteLine("Overworld parent map: \n");
            for (int i = 0; i < 0x14; i++)
            {
                if (i % 0x08 == 0 && i != 0)
                {
                    Console.WriteLine(string.Empty);
                }

                Console.WriteLine(parentMap[i]);
            }

            Console.WriteLine("\nCheck 3: overworldScreenSize \n");
            for (int i = 0; i < 0x14; i++)
            {
                if (i % 0x08 == 0 && i != 0)
                {
                    Console.WriteLine(string.Empty);
                }

                string temp = string.Empty;
                for (int j = 0; j < 8; j++)
                {
                    temp += " " + ROM.DATA[Constants.overworldScreenSize + j + (i * 8)].ToString("X2").PadLeft(2, '0');
                }

                Console.WriteLine(temp);
            }

            Console.WriteLine("\nCheck 5: transition_target_north \n");
            for (int i = 0; i < Constants.NumberOfOWMaps; i++)
            {
                if (i % 0x40 == 0 && i != 0)
                {
                    Console.WriteLine(string.Empty);
                }

                Console.Write(ROM.DATA[Constants.transition_target_northExpanded + (i * 2) + 1].ToString("X2").PadLeft(2, '0') + ROM.DATA[Constants.transition_target_northExpanded + (i * 2)].ToString("X2").PadLeft(2, '0') + " ");

                if (i % 8 == 7)
                {
                    Console.WriteLine(string.Empty);
                }
            }

            Console.WriteLine("\nCheck 6: transition_target_west \n");
            for (int i = 0; i < Constants.NumberOfOWMaps; i++)
            {
                if (i % 0x40 == 0 && i != 0)
                {
                    Console.WriteLine(string.Empty);
                }

                Console.Write(ROM.DATA[Constants.transition_target_westExpanded + (i * 2) + 1].ToString("X2").PadLeft(2, '0') + ROM.DATA[Constants.transition_target_westExpanded + (i * 2)].ToString("X2").PadLeft(2, '0') + " ");

                if (i % 8 == 7)
                {
                    Console.WriteLine(string.Empty);
                }
            }

            Console.WriteLine("\nCheck 7: overworldTransitionPositionX \n");
            for (int i = 0; i < Constants.NumberOfOWMaps; i++)
            {
                if (i % 0x40 == 0 && i != 0)
                {
                    Console.WriteLine(string.Empty);
                }

                Console.Write(ROM.DATA[Constants.overworldTransitionPositionXExpanded + (i * 2) + 1].ToString("X2").PadLeft(2, '0') + ROM.DATA[Constants.overworldTransitionPositionXExpanded + (i * 2)].ToString("X2").PadLeft(2, '0') + " ");

                if (i % 8 == 7)
                {
                    Console.WriteLine(string.Empty);
                }
            }

            Console.WriteLine("\nCheck 8: overworldTransitionPositionY \n");
            for (int i = 0; i < Constants.NumberOfOWMaps; i++)
            {
                if (i % 0x40 == 0 && i != 0)
                {
                    Console.WriteLine(string.Empty);
                }

                Console.Write(ROM.DATA[Constants.overworldTransitionPositionYExpanded + (i * 2) + 1].ToString("X2").PadLeft(2, '0') + ROM.DATA[Constants.overworldTransitionPositionYExpanded + (i * 2)].ToString("X2").PadLeft(2, '0') + " ");

                if (i % 8 == 7)
                {
                    Console.WriteLine(string.Empty);
                }
            }

            Console.WriteLine("\nCheck 9:");
            Console.WriteLine("OverworldScreenTileMapChangeByScreen1 'Right'\n");
            for (int i = 0; i < Constants.NumberOfOWMaps; i++)
            {
                if (i % 0x40 == 0 && i != 0)
                {
                    Console.WriteLine(string.Empty);
                }

                Console.Write(ROM.DATA[Constants.OverworldScreenTileMapChangeByScreen1Expanded + (i * 2) + 1].ToString("X2").PadLeft(2, '0') + ROM.DATA[Constants.OverworldScreenTileMapChangeByScreen1Expanded + (i * 2)].ToString("X2").PadLeft(2, '0') + " ");

                if (i % 8 == 7)
                {
                    Console.WriteLine(string.Empty);
                }
            }

            Console.WriteLine("\nOverworldScreenTileMapChangeByScreen2 'Left'\n");
            for (int i = 0; i < Constants.NumberOfOWMaps; i++)
            {
                if (i % 0x40 == 0 && i != 0)
                {
                    Console.WriteLine(string.Empty);
                }

                Console.Write(ROM.DATA[Constants.OverworldScreenTileMapChangeByScreen2Expanded + (i * 2) + 1].ToString("X2").PadLeft(2, '0') + ROM.DATA[Constants.OverworldScreenTileMapChangeByScreen2Expanded + (i * 2)].ToString("X2").PadLeft(2, '0') + " ");

                if (i % 8 == 7)
                {
                    Console.WriteLine(string.Empty);
                }
            }

            Console.WriteLine("\nOverworldScreenTileMapChangeByScreen3 'Down'\n");
            for (int i = 0; i < Constants.NumberOfOWMaps; i++)
            {
                if (i % 0x40 == 0 && i != 0)
                {
                    Console.WriteLine(string.Empty);
                }

                Console.Write(ROM.DATA[Constants.OverworldScreenTileMapChangeByScreen3Expanded + (i * 2) + 1].ToString("X2").PadLeft(2, '0') + ROM.DATA[Constants.OverworldScreenTileMapChangeByScreen3Expanded + (i * 2)].ToString("X2").PadLeft(2, '0') + " ");

                if (i % 8 == 7)
                {
                    Console.WriteLine(string.Empty);
                }
            }

            Console.WriteLine("\nOverworldScreenTileMapChangeByScreen4 'Up'\n");
            for (int i = 0; i < Constants.NumberOfOWMaps; i++)
            {
                if (i % 0x40 == 0 && i != 0)
                {
                    Console.WriteLine(string.Empty);
                }

                Console.Write(ROM.DATA[Constants.OverworldScreenTileMapChangeByScreen4Expanded + (i * 2) + 1].ToString("X2").PadLeft(2, '0') + ROM.DATA[Constants.OverworldScreenTileMapChangeByScreen4Expanded + (i * 2)].ToString("X2").PadLeft(2, '0') + " ");

                if (i % 8 == 7)
                {
                    Console.WriteLine(string.Empty);
                }
            }

            Console.WriteLine(string.Empty);

            return false;
        }

        /// <summary>
        ///     Writes gravestone data to ROM and applies the custom gravestone ASM.s
        /// </summary>
        /// <param name="scene"> The overworld scene to get the data from. </param>
        /// <returns> False if we were successful in writing to the ROM. True if we were unsuccessful. </returns>
        public bool SaveGravestones(SceneOW scene)
        {
            for (int i = 0; i < 0x0F; i++)
            {
                ROM.WriteShort(Constants.GravesXTilePos + (i * 2), scene.ow.AllGraves[i].XTilePos, WriteType.Gravestone);
                ROM.WriteShort(Constants.GravesYTilePos + (i * 2), scene.ow.AllGraves[i].YTilePos, WriteType.Gravestone);
                ROM.WriteShort(Constants.GravesTilemapPos + (i * 2), scene.ow.AllGraves[i].TilemapPos, WriteType.Gravestone);

                if (i == 0x0D)
                {
                    ROM.WriteShort(Constants.GraveLinkSpecialStairs, scene.ow.AllGraves[i].TilemapPos - 0x80, WriteType.Gravestone);
                }

                if (i == 0x0E)
                {
                    ROM.WriteShort(Constants.GraveLinkSpecialHole, scene.ow.AllGraves[i].TilemapPos - 0x80, WriteType.Gravestone);
                }
            }

            _ = Asar.init();

            // TODO: Handle differently in projects.
            if (File.Exists("newgraves.asm"))
            {
                if (Asar.patch("newgraves.asm", ref ROM.DATA))
                {
                    Console.WriteLine("Successfully applied Custom Grave ASM");
                }
                else
                {
                    UIText.CryAboutSaving("Error applying ASM file 'newgraves.asm'.\nSaving will continue but the ASM will not be applied.");
                }
            }
            else
            {
                UIText.CryAboutSaving("Missing ASM file 'newgraves.asm'.\nSaving will continue but the ASM will not be applied.");
            }

            foreach (Asarerror error in Asar.geterrors())
            {
                Console.WriteLine(error.Fullerrdata.ToString());
                return true;
            }

            return false;
        }

        public bool SaveTitleScreen()
        {
            MainForm.screenEditor.Save();
            return false;
        }

        public bool SaveDungeonMaps()
        {
            return MainForm.screenEditor.dungmapSaveAllCurrentDungeon();
        }

        public bool SaveOverworldMiniMap()
        {
            _ = MainForm.screenEditor.saveOverworldMap();
            return false;
        }

        public bool SaveTriforce()
        {
            MainForm.screenEditor.saveTriforce();
            return false;
        }

        // TODO: OW Message Load/Save.
        // OW Music Saves.
        // Move ROOM FEATURES.
        public bool SaveRoomsHeaders2()
        {
            // Long??
            int headerPointer = Utils.SnesToPc(ROM.ReadLong(Constants.room_header_pointer));
            if (headerPointer < 0x100000)
            {
                var movePointer = new MovePointer();
                _ = movePointer.ShowDialog();
                headerPointer = movePointer.address;

                int address = Utils.PcToSnes(movePointer.address);
                ROM.WriteLong2(Constants.room_header_pointer, address, true, "Header Pointers Location");
                ROM.Write2(Constants.room_header_pointers_bank, ROM.DATA2[Constants.room_header_pointer + 2], true, "Header Bank");
            }

            ROM.StartBlockLogWriting("Room Headers", headerPointer);
            for (int i = 0; i < Constants.NumberOfRooms; i++)
            {
                int newPointerAddress = Utils.PcToSnes((headerPointer + 640) + (i * 14));
                ROM.WriteShort2(headerPointer + (i * 2), newPointerAddress, true, "Header " + i.ToString("D3") + " Pointer");
                SaveHeader2(headerPointer + 640, i);
            }

            ROM.EndBlockLogWriting();

            ROM.StartBlockLogWriting("Rooms Messages", Constants.messages_id_dungeon);

            // ROM.SaveLogs();
            for (int i = 0; i < Constants.NumberOfRooms; i++)
            {
                ROM.WriteShort2(Constants.messages_id_dungeon + (i * 2), AllRooms[i].messageid, true, "Message Room ID : " + i.ToString("D3"));
            }

            ROM.EndBlockLogWriting();
            return false; // False = no error.
        }

        public void SaveHeader2(int pos, int i)
        {
            byte[] headerData = new byte[14]
            {
                (byte)((((byte)AllRooms[i].bg2 & 0x07) << 5) + ((int)AllRooms[i].collision << 2) + (AllRooms[i].light ? 1 : 0)),
                AllRooms[i].palette,
                AllRooms[i].blockset,
                AllRooms[i].spriteset,
                (byte)AllRooms[i].effect,
                (byte)AllRooms[i].tag1,
                (byte)AllRooms[i].tag2,
                (byte)(AllRooms[i].holewarp_plane + (AllRooms[i].staircase1Plane << 2) + (AllRooms[i].staircase2Plane << 4) + (AllRooms[i].staircase3Plane << 6)),
                AllRooms[i].staircase4Plane,
                AllRooms[i].holewarp,
                AllRooms[i].staircase1,
                AllRooms[i].staircase2,
                AllRooms[i].staircase3,
                AllRooms[i].staircase4,
            };

            ROM.Write2(pos + (i * 14), headerData, true, "Room Header " + i.ToString("D3"));
        }

        public bool SaveallChests2()
        {
            int cpos = Utils.SnesToPc(ROM.ReadLong(Constants.chests_data_pointer1));
            int chestCount = 0;
            ROM.StartBlockLogWriting("Chests Data", cpos);
            for (int i = 0; i < Constants.NumberOfRooms; i++)
            {
                // Number of possible chests.
                foreach (Chest c in AllRooms[i].chest_list)
                {
                    ushort room_index = (ushort)i;
                    if (c.bigChest)
                    {
                        room_index += 0x8000;
                    }

                    byte[] data = new byte[3]
                    {
                        (byte)(room_index & 0xFF),
                        (byte)((room_index >> 8) & 0xFF),
                        c.item,
                    };

                    ROM.Write2(cpos, data, true, "Chest Data " + i.ToString("D3"));
                    cpos += 3;
                    chestCount++;
                }
            }

            // Console.WriteLine("Nbr of chests : " + chestCount);
            if (chestCount > 168)
            {
                return true; // False = no error.
            }

            ROM.EndBlockLogWriting();
            return false; // False = no error.
        }

        public bool SaveAllSprites2(short[] listofrooms)
        {
            int spritePointer = (09 << 16) + (ROM.DATA2[Constants.rooms_sprite_pointer + 1] << 8) + ROM.DATA2[Constants.rooms_sprite_pointer];
            int spritePointerPC = Utils.SnesToPc(spritePointer);
            ROM.StartBlockLogWriting("Dungeon Sprites", spritePointerPC);
            byte[] sprites_buffer = new byte[Constants.sprites_end_data - Utils.SnesToPc(spritePointer)];

            // Empty room data = 0x280.
            // Start of data = 0x282.
            try
            {
                int pos = 0x282;

                // Set empty room.
                sprites_buffer[0x280] = 0x00;
                sprites_buffer[0x281] = 0xFF;

                for (int i = 0; i < 320; i++)
                {
                    if (listofrooms.Contains((short)i))
                    {
                        if (i >= Constants.NumberOfRooms || AllRooms[i].sprites.Count <= 0)
                        {
                            sprites_buffer[i * 2] = (byte)(Utils.PcToSnes(Utils.SnesToPc(spritePointer + 0x280)) & 0xFF);
                            sprites_buffer[(i * 2) + 1] = (byte)((Utils.SnesToPc(spritePointer + 0x280) >> 8) & 0xFF);
                        }
                        else
                        {
                            // Pointer:
                            sprites_buffer[i * 2] = (byte)(Utils.PcToSnes(Utils.SnesToPc(spritePointer + pos)) & 0xFF);
                            sprites_buffer[(i * 2) + 1] = (byte)((Utils.PcToSnes(Utils.SnesToPc(spritePointer + pos)) >> 8) & 0xFF);

                            sprites_buffer[pos] = (byte)(AllRooms[i].sortsprites ? 0x01 : 0x00); // Unknown byte??
                            pos++;
                            foreach (Sprite spr in AllRooms[i].sprites) // 3bytes
                            {
                                byte b1 = (byte)((spr.Layer << 7) + ((spr.Subtype & 0x18) << 2) + spr.Y);
                                byte b2 = (byte)(((spr.Subtype & 0x07) << 5) + spr.X);
                                byte b3 = spr.SpriteId;

                                sprites_buffer[pos] = b1;
                                pos++;
                                sprites_buffer[pos] = b2;
                                pos++;
                                sprites_buffer[pos] = b3;
                                pos++;

                                // If current sprite hold a key then save it before.
                                if (spr.keyDrop == 1)
                                {
                                    byte bb1 = 0xFE;
                                    byte bb2 = 0x00;
                                    byte bb3 = 0xE4;

                                    sprites_buffer[pos] = bb1;
                                    pos++;
                                    sprites_buffer[pos] = bb2;
                                    pos++;
                                    sprites_buffer[pos] = bb3;
                                    pos++;
                                }

                                if (spr.keyDrop == 2)
                                {
                                    byte bb1 = 0xFD;
                                    byte bb2 = 0x00;
                                    byte bb3 = 0xE4;

                                    sprites_buffer[pos] = bb1;
                                    pos++;
                                    sprites_buffer[pos] = bb2;
                                    pos++;
                                    sprites_buffer[pos] = bb3;
                                    pos++;
                                }
                            }

                            sprites_buffer[pos] = 0xFF; // End of sprites.
                            pos++;
                        }
                    }
                    else
                    {
                        if (i >= Constants.NumberOfRooms || DungeonsData.AllRoomsMoved[i].sprites.Count <= 0)
                        {
                            sprites_buffer[i * 2] = (byte)(Utils.PcToSnes(Utils.SnesToPc(spritePointer + 0x280)) & 0xFF);
                            sprites_buffer[(i * 2) + 1] = (byte)((Utils.SnesToPc(spritePointer + 0x280) >> 8) & 0xFF);
                        }
                        else
                        {
                            // Pointer:
                            sprites_buffer[i * 2] = (byte)(Utils.PcToSnes(Utils.SnesToPc(spritePointer + pos)) & 0xFF);
                            sprites_buffer[(i * 2) + 1] = (byte)((Utils.PcToSnes(Utils.SnesToPc(spritePointer + pos)) >> 8) & 0xFF);

                            sprites_buffer[pos] = (byte)(DungeonsData.AllRoomsMoved[i].sortsprites ? 0x01 : 0x00); // Unknown byte??
                            pos++;

                            foreach (Sprite spr in DungeonsData.AllRoomsMoved[i].sprites) // 3bytes.
                            {
                                byte b1 = (byte)((spr.Layer << 7) + ((spr.Subtype & 0x18) << 2) + spr.Y);
                                byte b2 = (byte)(((spr.Subtype & 0x07) << 5) + spr.X);
                                byte b3 = spr.SpriteId;

                                sprites_buffer[pos] = b1;
                                pos++;
                                sprites_buffer[pos] = b2;
                                pos++;
                                sprites_buffer[pos] = b3;
                                pos++;

                                // If current sprite hold a key then save it before.
                                if (spr.keyDrop == 1)
                                {
                                    byte bb1 = 0xFE;
                                    byte bb2 = 0x00;
                                    byte bb3 = 0xE4;

                                    sprites_buffer[pos] = bb1;
                                    pos++;
                                    sprites_buffer[pos] = bb2;
                                    pos++;
                                    sprites_buffer[pos] = bb3;
                                    pos++;
                                }

                                if (spr.keyDrop == 2)
                                {
                                    byte bb1 = 0xFD;
                                    byte bb2 = 0x00;
                                    byte bb3 = 0xE4;

                                    sprites_buffer[pos] = bb1;
                                    pos++;
                                    sprites_buffer[pos] = bb2;
                                    pos++;
                                    sprites_buffer[pos] = bb3;
                                    pos++;
                                }
                            }

                            sprites_buffer[pos] = 0xFF; // End of sprites.
                            pos++;
                        }
                    }
                }

                ROM.EndBlockLogWriting();
                sprites_buffer.CopyTo(ROM.DATA2, spritePointerPC);
            }
            catch (Exception)
            {
                return true;
            }

            return false; // False = no error
        }

        private void SaveObjectBytes2(int roomId, int position, byte[] bytes, int doorOffset)
        {
            roomTilesPointers[roomId] = Utils.PcToSnes(position);
            roomDoorsPointers[roomId] = Utils.PcToSnes(position + doorOffset);

            // Update the index.
            ROM.StartBlockLogWriting("Room " + roomId.ToString("D3") + " Tiles Data", position);
            if (ROM.AdvancedLogs)
            {
                int bp = 2;
                _ = ROM.romLog.Append(bytes[0].ToString("X2") + ", " + bytes[1].ToString("X2") + "// Room Layout and Floors\r\n");
                while (bp < bytes.Length)
                {
                    for (int i = 0; i < 32; i++)
                    {
                        if (bp >= bytes.Length)
                        {
                            break;
                        }

                        _ = ROM.romLog.Append(bytes[bp].ToString("X2") + " ");
                        bp++;
                    }

                    _ = ROM.romLog.Append("\r\n");
                }
            }

            Array.Copy(bytes, 0, ROM.DATA2, position, bytes.Length);
            ROM.EndBlockLogWriting();
        }

        public bool SaveAllPots2(short[] listofrooms)
        {
            int ptrOfPointers = Utils.SnesToPc(ROM.ReadLong(Constants.room_items_pointers_ptr));
            int emptyroom = ptrOfPointers + 0x27E;
            int pos = ptrOfPointers + 0x280;

            ROM.WriteShort2(emptyroom, 0xFFFF, true); // write empty room pointer

            ROM.StartBlockLogWriting("Pots Items Data", pos);
            for (int i = 0; i < Constants.NumberOfRooms; i++)
            {
                if (listofrooms.Contains((short)i))
                {
                    if (AllRooms[i].pot_items.Count == 0)
                    {
                        ROM.WriteShort2(ptrOfPointers + (i * 2), Utils.PcToSnes(emptyroom), true, "Items Pointer for Room " + i.ToString("D3"));

                        continue;
                    }

                    // Pointer:
                    ROM.WriteShort2(ptrOfPointers + (i * 2), Utils.PcToSnes(pos), true, "Items Pointer for Room " + i.ToString("D3"));
                    for (int j = 0; j < AllRooms[i].pot_items.Count; j++)
                    {
                        if (AllRooms[i].pot_items[j].layer == 0)
                        {
                            AllRooms[i].pot_items[j].bg2 = false;
                        }
                        else
                        {
                            AllRooms[i].pot_items[j].bg2 = true;
                        }

                        int xy = ((AllRooms[i].pot_items[j].y * 64) + AllRooms[i].pot_items[j].x) << 1;

                        byte[] data = new byte[3]
                        {
                           (byte)(xy & 0xFF),
                           (byte)(((xy >> 8) & 0xFF) + (AllRooms[i].pot_items[j].bg2 ? 0x20 : 0x00)),
                           AllRooms[i].pot_items[j].id,
                        };

                        ROM.Write2(pos, data, true, "Items Data for Room " + i.ToString("D3"));
                        pos += 3;
                    }

                    ROM.WriteShort2(pos, 0xFFFF, true);
                    pos += 2;
                    if (ptrOfPointers == 0x00DB69)
                    {
                        if (pos > Constants.items_data_end)
                        {
                            ROM.SaveLogs();

                            return true;
                        }
                    }
                }
                else
                {
                    if (DungeonsData.AllRoomsMoved[i].pot_items.Count == 0)
                    {
                        ROM.WriteShort2(ptrOfPointers + (i * 2), Utils.PcToSnes(emptyroom), true, "Items Pointer for Room " + i.ToString("D3"));

                        continue;
                    }

                    // Pointer:
                    ROM.WriteShort2(ptrOfPointers + (i * 2), Utils.PcToSnes(pos), true, "Items Pointer for Room " + i.ToString("D3"));
                    for (int j = 0; j < DungeonsData.AllRoomsMoved[i].pot_items.Count; j++)
                    {
                        if (DungeonsData.AllRoomsMoved[i].pot_items[j].layer == 0)
                        {
                            DungeonsData.AllRoomsMoved[i].pot_items[j].bg2 = false;
                        }
                        else
                        {
                            DungeonsData.AllRoomsMoved[i].pot_items[j].bg2 = true;
                        }

                        int xy = ((DungeonsData.AllRoomsMoved[i].pot_items[j].y * 64) + DungeonsData.AllRoomsMoved[i].pot_items[j].x) << 1;

                        byte[] data = new byte[3]
                        {
                           (byte)(xy & 0xFF),
                           (byte)(((xy >> 8) & 0xFF) + (DungeonsData.AllRoomsMoved[i].pot_items[j].bg2 ? 0x20 : 0x00)),
                           DungeonsData.AllRoomsMoved[i].pot_items[j].id,
                        };

                        ROM.Write2(pos, data, true, "Items Data for Room " + i.ToString("D3"));
                        pos += 3;
                    }

                    ROM.WriteShort2(pos, 0xFFFF, true);
                    pos += 2;
                    if (ptrOfPointers == 0x00DB69)
                    {
                        if (pos > Constants.items_data_end)
                        {
                            ROM.SaveLogs();

                            return true;
                        }
                    }
                }
            }

            ROM.EndBlockLogWriting();

            return false; // False = no error.
        }

        public bool SaveBlocks2()
        {
            // If we reach 0x80 size jump to pointer2 etc...
            int[] region = new int[4] { Constants.blocks_pointer1, Constants.blocks_pointer2, Constants.blocks_pointer3, Constants.blocks_pointer4 };
            int blockCount = 0;
            int roomIndex = 0;
            int pos = Utils.SnesToPc(ROM.ReadLong(region[roomIndex]));
            int count = 0;
            ROM.StartBlockLogWriting("Blocks Data", pos);

            for (int i = 0; i < Constants.NumberOfRooms; i++)
            {
                foreach (Room_Object room in AllRooms[i].tilesObjects)
                {
                    if ((room.options & ObjectOption.Block) == ObjectOption.Block) // If we find a block save it.
                    {
                        int xy = ((room.Y * 64) + room.X) << 1;
                        byte[] data = new byte[4]
                        {
                            (byte)(i & 0xFF),
                            (byte)((i >> 8) & 0xFF),
                            (byte)(xy & 0xFF),
                            (byte)(((xy >> 8) & 0x1F) + ((byte)room.Layer * 0x20)),
                        };

                        ROM.Write2(pos, data, true, "Room:" + i.ToString("D3") + "X:" + room.X.ToString("D2") + " Y:" + room.X.ToString("D2") + " L:" + room.X.ToString("D2"));

                        pos += 4;
                        count += 4;
                        if (count >= 0x80)
                        {
                            roomIndex++;
                            pos = Utils.SnesToPc(ROM.ReadLong(region[roomIndex]));
                            count = 0;
                        }

                        blockCount++;
                    }
                }
            }

            if (blockCount > 99)
            {
                // Too many blocks.
                return true; // False = no error.
            }

            ROM.EndBlockLogWriting();

            /*
            if (b3 == 0xFF && b4 == 0xFF)
            {
                break;
            }

            int address = ((b4 & 0x1F) << 8 | b3) >> 1;
            int px = address % 64;
            int py = address >> 6;
            Room_Object r = addObject(0x0E00, (byte)(px), (byte)(py), 0, (byte)((b4 & 0x20) >> 5));
            */

            return false; // False = no error.
        }

        public bool SaveTorches2()
        {
            int bytes_count = ROM.ReadShort(Constants.torches_length_pointer);

            int pos = Constants.torch_data;
            ROM.StartBlockLogWriting("Torches Data", pos);

            // 288 torches?
            for (int i = 0; i < Constants.NumberOfRooms; i++)
            {
                bool torchInRoom = false;
                foreach (Room_Object room in AllRooms[i].tilesObjects)
                {
                    if ((room.options & ObjectOption.Torch) == ObjectOption.Torch) // If we find a torch.
                    {
                        // If we find a torch then store room if it not stored.
                        if (!torchInRoom)
                        {
                            ROM.WriteShort2(pos, i, true, "Torches in room " + i.ToString("D3"));

                            pos += 2;
                            torchInRoom = true;
                        }

                        int xy = ((room.Y * 64) + room.X) << 1;
                        byte value1 = (byte)(xy & 0xFF);
                        ROM.Write2(pos, value1);
                        pos++;
                        byte value2 = (byte)((xy >> 8) & 0xFF);

                        if ((byte)room.Layer == 1)
                        {
                            value2 |= 0x20;
                        }

                        value2 |= (byte)((room.lit ? 1 : 0) << 7);
                        ROM.Write2(pos, value2);
                        pos++;
                    }
                }

                if (torchInRoom)
                {
                    ROM.WriteShort2(pos, 0xFFFF);
                    pos += 2;
                }
            }

            if ((pos - Constants.torch_data) > bytes_count)
            {
                return true;
            }
            else
            {
                short npos = (short)(pos - Constants.torch_data);
                ROM.WriteShort2(Constants.torches_length_pointer, npos);
            }

            ROM.EndBlockLogWriting();

            return false; // False = no error.
        }

        public bool SaveSpritesDamages()
        {
            byte[] cData = Compress.ALTTPCompressOverworld(DungeonsData.SpriteDamageTaken, 0, DungeonsData.SpriteDamageTaken.Length);
            if (cData.Length >= 0x1000)
            {
                _ = MessageBox.Show("Too much sprite damage taken data this data is compressed something must have been wrong");

                return true;
            }

            ROM.Write(Constants.Sprite_DamageTaken, cData);

            return false;
        }

        /// <summary>
        ///     Saves all of the sprite properties to ROM.
        /// </summary>
        /// <returns> True if there was an error saving. </returns>
        public bool SaveSpritesProperties()
        {
            try
            {
                for (int i = 0; i < DungeonsData.SpriteProperties.Count; i++)
                {
                    DungeonsData.SpriteProperties[i].SaveToROM((byte)i);
                }

                ROM.Write(Constants.BumpDamageGroups, DungeonsData.BumpDamagesGroup);
            }
            catch (Exception e)
            {
                Console.WriteLine("Error saving sprite properties: ");
                Console.WriteLine(e.ToString());

                return true;
            }

            return false;
        }

        public bool SaveOWNotes(SceneOW scene, string path)
        {
            if (scene.owNotesList.Count > 0)
            {
                StringBuilder sb = new StringBuilder();
                foreach (OWNote note in scene.owNotesList)
                {
                    sb.Append(note.ToString());
                }
                sb.Remove(sb.Length - 1, 1);
                File.WriteAllText(path + "\\OWNotes.txt", sb.ToString());
            }

            return true;
        }

        public bool SaveDungeonHolesOverlay()
        {
            if (DungeonOverlays.SaveOverlays())
            {
                return true;
            }
            return false;
        }
    }
}
