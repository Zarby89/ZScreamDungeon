using System;
using System.Windows.Forms;

namespace ZeldaFullEditor.Gui
{
    public partial class SaveSettings : Form
    {
        private DungeonMain dungeonMain;

        private bool[] saveArr;

        /// <summary>
        ///     Initializes a new instance of the <see cref="SaveSettings"/> class.
        /// </summary>
        /// <param name="_dungeonMain"> The dungeon main class. </param>
        public SaveSettings(DungeonMain _dungeonMain)
        {
            InitializeComponent();

            dungeonMain = _dungeonMain;

            LoadSaveSettings();
        }

        /// <summary>
        ///     Called when the Apply button is clicked in the save settings window.
        /// </summary>
        /// <param name="sender"> </param>
        /// <param name="e"> </param>
        private void ApplyButtonClick(object? sender, EventArgs e)
        {
            saveArr[0] = checkBox1.Checked;   // Save dungeon sprites
            saveArr[1] = checkBox2.Checked;   // Save dungeon pot items
            saveArr[2] = checkBox3.Checked;   // Save dungeon chest items
            saveArr[3] = checkBox4.Checked;   // Save dungeon tile objects
            saveArr[4] = checkBox5.Checked;   // Save dungeon blocks
            saveArr[5] = checkBox6.Checked;   // Save dungeon torches
            saveArr[6] = checkBox7.Checked;   // Save dungeon damage pits
            saveArr[7] = checkBox8.Checked;   // Save dungeon room headers
            saveArr[8] = checkBox9.Checked;   // Save dungeon entrance data
            saveArr[9] = checkBox10.Checked;  // Save overworld sprites
            saveArr[10] = checkBox11.Checked; // Save overworld bush items
            saveArr[11] = checkBox12.Checked; // Save overworld entrance data
            saveArr[12] = checkBox13.Checked; // Save Whirlpool/Flute
            saveArr[13] = checkBox14.Checked; // Save overworld exits
            saveArr[14] = checkBox15.Checked; // Save overworld tiles
            saveArr[15] = checkBox16.Checked; // Save Group Tiles
            saveArr[16] = checkBox17.Checked; // Save overworld map header
            saveArr[17] = checkBox18.Checked; // Save dungeon auto doors
            saveArr[18] = checkBox19.Checked; // Save misc Adv. chests
            saveArr[19] = checkBox20.Checked; // Save misc dungeon properties
            saveArr[20] = checkBox21.Checked; // Load Texts
            saveArr[21] = checkBox22.Checked; // Load Dung. items
            saveArr[22] = checkBox23.Checked; // Load Dung. sprites
            saveArr[23] = checkBox24.Checked; // Misc gfx groups
            saveArr[24] = checkBox25.Checked; // Misc palettes
            saveArr[25] = checkBox26.Checked; // Save misc texts
            saveArr[26] = checkBox27.Checked; // Lond Dung. blocks
            saveArr[27] = checkBox28.Checked; // Lond Dung. torches
            saveArr[28] = checkBox29.Checked; // Save dungeon custom collision
            saveArr[29] = checkBox30.Checked; // Load Over. sprites
            saveArr[30] = checkBox31.Checked; // Load Over. items
            saveArr[31] = checkBox32.Checked; // Save overworld overlays
            saveArr[32] = checkBox33.Checked; // Save overworld music
            saveArr[33] = checkBox34.Checked; // Save misc title screen
            saveArr[34] = checkBox35.Checked; // Save misc mini map
            saveArr[35] = checkBox36.Checked; // Save overworld tile types
            saveArr[36] = checkBox37.Checked; // Save overworld properties
            saveArr[37] = checkBox38.Checked; // Save misc grave stones
            saveArr[38] = checkBox39.Checked; // Save dungeon maps
            saveArr[39] = checkBox40.Checked; // Misc triforce
            saveArr[40] = checkBox41.Checked; // Overworld message IDs
            saveArr[41] = checkBox42.Checked; // Overworld area specific BG color
            saveArr[42] = checkBox43.Checked; // Overworld main palette transition
            saveArr[43] = checkBox44.Checked; // Overworld Ani. GFX transition
            saveArr[44] = checkBox45.Checked; // Overworld subscreen overlay transition
            saveArr[45] = checkBox46.Checked; // Sprite damage taken
            saveArr[46] = checkBox47.Checked; // Sprite properties taken
            saveArr[47] = checkBox48.Checked; // Animated tiles apply on transition
            dungeonMain.saveSettingsArr = saveArr;

            Close();
        }

        /// <summary>
        ///     Called when the cancel button is clicked in the.
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void CancelButtonClick(object? sender, EventArgs e)
        {
            Close();
        }

        public void LoadSaveSettings()
        {
            saveArr = dungeonMain.saveSettingsArr;

            checkBox1.Checked = saveArr[0];   // Save dungeon sprites
            checkBox2.Checked = saveArr[1];   // Save dungeon pot items
            checkBox3.Checked = saveArr[2];   // Save dungeon chest items
            checkBox4.Checked = saveArr[3];   // Save dungeon tile objects
            checkBox5.Checked = saveArr[4];   // Save dungeon blocks
            checkBox6.Checked = saveArr[5];   // Save dungeon torches
            checkBox7.Checked = saveArr[6];   // Save dungeon damage pits
            checkBox8.Checked = saveArr[7];   // Save dungeon room headers
            checkBox9.Checked = saveArr[8];   // Save dungeon entrance data
            checkBox10.Checked = saveArr[9];  // Save overworld sprites
            checkBox11.Checked = saveArr[10]; // Save overworld bush items
            checkBox12.Checked = saveArr[11]; // Save overworld entrance data
            checkBox13.Checked = saveArr[12]; // Save Whirlpool/Flute
            checkBox14.Checked = saveArr[13]; // Save overworld exits
            checkBox15.Checked = saveArr[14]; // Save overworld tiles
            checkBox16.Checked = saveArr[15]; // Save Group Tiles
            checkBox17.Checked = saveArr[16]; // Save overworld map header
            checkBox18.Checked = saveArr[17]; // Save dungeon auto doors
            checkBox19.Checked = saveArr[18]; // Save misc Adv. chests
            checkBox20.Checked = saveArr[19]; // Save misc dungeon properties
            checkBox21.Checked = saveArr[20]; // Load Texts
            checkBox22.Checked = saveArr[21]; // Load Dung. items
            checkBox23.Checked = saveArr[22]; // Load Dung. sprites
            checkBox24.Checked = saveArr[23]; // Misc gfx groups
            checkBox25.Checked = saveArr[24]; // Misc palettes
            checkBox26.Checked = saveArr[25]; // Save misc texts
            checkBox27.Checked = saveArr[26]; // Load Dung. blocks
            checkBox28.Checked = saveArr[27]; // Load Dung. torches
            checkBox29.Checked = saveArr[28]; // Save dungeon custom collision
            checkBox30.Checked = saveArr[29]; // Load Over. sprites
            checkBox31.Checked = saveArr[30]; // Load Over. items
            checkBox32.Checked = saveArr[31]; // Save overworld overlays
            checkBox33.Checked = saveArr[32]; // Save overworld music
            checkBox34.Checked = saveArr[33]; // Save misc title screen
            checkBox35.Checked = saveArr[34]; // Save misc mini map
            checkBox36.Checked = saveArr[35]; // Save overworld tile types
            checkBox37.Checked = saveArr[36]; // Save overworld properties
            checkBox38.Checked = saveArr[37]; // Save misc grave stones
            checkBox39.Checked = saveArr[38]; // Save dungeon maps
            checkBox40.Checked = saveArr[39]; // Save misc triforce
            checkBox41.Checked = saveArr[40]; // Overworld message IDs
            checkBox42.Checked = saveArr[41]; // Overworld area specific BG color
            checkBox43.Checked = saveArr[42]; // Overworld main palette transition
            checkBox44.Checked = saveArr[43]; // Overworld Ani. GFX transition
            checkBox45.Checked = saveArr[44]; // Overworld subscreen overlay transition
            checkBox46.Checked = saveArr[45]; // Sprite damage taken
            checkBox47.Checked = saveArr[46]; // Sprite properties
            checkBox48.Checked = saveArr[47]; // Animated tiles apply on transition
        }

        private void SelectAllButtonClick(object? sender, EventArgs e)
        {
            SetEveryBox(true);
        }

        private void DeselectAllButtonClick(object? sender, EventArgs e)
        {
            SetEveryBox(false);
        }

        private void SetEveryBox(bool v)
        {
            checkBox1.Checked = v;  // save dungeon sprites
            checkBox2.Checked = v;  // save dungeon pot items
            checkBox3.Checked = v;  // save dungeon chest items
            checkBox4.Checked = v;  // save dungeon tile objects
            checkBox5.Checked = v;  // save dungeon blocks
            checkBox6.Checked = v;  // save dungeon torches
            checkBox7.Checked = v;  // save dungeon damage pits
            checkBox8.Checked = v;  // save dungeon room headers
            checkBox9.Checked = v;  // save dungeon entrance data
            checkBox10.Checked = v; // save overworld sprites
            checkBox11.Checked = v; // save overworld bush items
            checkBox12.Checked = v; // save overworld entrance data
            checkBox13.Checked = v; // save Whirlpool/Flute
            checkBox14.Checked = v; // save overworld exits
            checkBox15.Checked = v; // save overworld tiles
            checkBox16.Checked = v; // save Group Tiles
            checkBox17.Checked = v; // save overworld map header
            checkBox18.Checked = v; // save dungeon auto doors
            checkBox19.Checked = v; // save misc Adv. chests
            checkBox20.Checked = v; // save misc dungeon properties
            checkBox21.Checked = v; // load Texts
            checkBox22.Checked = v; // load Dung. items
            checkBox23.Checked = v; // load Dung. sprites
            checkBox24.Checked = v; // misc gfx groups
            checkBox25.Checked = v; // misc palettes
            checkBox26.Checked = v; // save misc texts
            checkBox27.Checked = v; // load Dung. blocks
            checkBox28.Checked = v; // load Dung. torches
            checkBox29.Checked = v; // save dungeon custom collision
            checkBox30.Checked = v; // load Over. sprites
            checkBox31.Checked = v; // load Over. items
            checkBox32.Checked = v; // save overworld overlays
            checkBox33.Checked = v; // save overworld music
            checkBox34.Checked = v; // save misc title screen
            checkBox35.Checked = v; // save misc mini map
            checkBox36.Checked = v; // save overworld tile types
            checkBox37.Checked = v; // save overworld properties
            checkBox38.Checked = v; // save misc grave stones
            checkBox39.Checked = v; // save dungeon maps
            checkBox40.Checked = v; // save misc triforce
            checkBox41.Checked = v; // overworld message IDs
            checkBox42.Checked = v; // overworld area specific BG color
            checkBox43.Checked = v; // overworld main palette transition
            checkBox44.Checked = v; // overworld Ani. GFX transition
            checkBox45.Checked = v; // overworld subscreen overlay transition
            checkBox46.Checked = v; // Sprite Damages taken
            checkBox47.Checked = v; // Sprite properties
        }

        private void checkBox35_CheckedChanged(object? sender, EventArgs e)
        {

        }
    }
}
