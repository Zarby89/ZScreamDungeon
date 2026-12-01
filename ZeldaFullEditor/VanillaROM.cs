using System.IO.IsolatedStorage;

namespace ZeldaFullEditor {
    // This should definitely be in like the main form or something
    // but at this point with ZS, I don't care

    /// <summary>
    /// Provides of and read-only access to a vanilla ROM file.
    /// </summary>
    internal static class VanillaROM {
        /// <summary>
        /// SHA-256 of the vanilla US ROM
        /// </summary>
        public static ReadOnlySpan<byte> UsSha256 =>
            [
                0x66, 0x87, 0x1D, 0x66, 0xBE, 0x19, 0xAD, 0x2C,
                0x34, 0xC9, 0x27, 0xD6, 0xB1, 0x4C, 0xD8, 0xEB,
                0x6F, 0xC3, 0x18, 0x19, 0x65, 0xB6, 0xE5, 0x17,
                0xCB, 0x36, 0x1F, 0x73, 0x16, 0x00, 0x9C, 0xFB
            ];

        /// <summary>
        /// File name of ROM in isolated storage
        /// </summary>
        const string USFileName = "alttpus.sfc";

        // For restoration/fastrom
        private static readonly IsolatedStorageFile storageFile = IsolatedStorageFile.GetUserStoreForAssembly();

        public static bool RomLoaded { get; private set; } = false;
        private static byte[] _rom = [];

        /// <summary>
        /// Gets a read-only view of the vanilla ROM that is loaded
        /// </summary>
        public static ReadOnlySpan<byte> Data => _rom;

        static VanillaROM() {
            // Look for a file, and just leave if there isn't one
            if (!storageFile.FileExists(USFileName)) {
                return;
            }

            using (var s = new IsolatedStorageFileStream(USFileName, FileMode.Open, storageFile)) {
                bool goodToTry, headered;

                (goodToTry, headered) = s.Length switch
                {
                    Constants.VanillaROMSize => (true, false),
                    Constants.VanillaROMSize + Constants.RomHeaderSize => (true, true),
                    _ => (false, false)
                };

                if (!goodToTry)
                {
                    storageFile.DeleteFile(USFileName); // delete it
                    RomLoaded = false;
                    return;
                }

                // copy the ROM
                s.Seek(headered ? Constants.RomHeaderSize : 0, SeekOrigin.Begin);

                _rom = new byte[Constants.VanillaROMSize];
                s.ReadExactly(_rom);
            }

            // validate hash
            if (VerifyCurrentROM()) {
                RomLoaded = true;

            } else {
                storageFile.DeleteFile(USFileName); // delete bad roms
                RomLoaded = false;
                _rom = [];
            }
        }

        private static readonly OpenFileDialog OpenROM = new OpenFileDialog()
        {
            Filter = UIText.SNESROMType,
            Title = "Select a vanilla ALTTP (US) ROM file",
        };

        /// <summary>
        /// Prompts the user to provide a vanilla copy of the ROM for use by other features and saves it in storage.
        /// </summary>
        /// <returns>A <see langword="bool"/> if loaded succesfully.</returns>
        public static bool TryLoadVanilla() {
            // If a rom is already set, verify that it's vanilla
            // If it is, then tell the user everything is coolio
            if (RomLoaded) {
                if (VerifyCurrentROM()) {

                    UIText.ShowNotice(
                        "You appear to already have a vanilla ROM uploaded.",
                        "Good ROM"
                    );

                    return false;
                }

                RomLoaded = false;
            }

            RomLoaded = false;
            _rom = [];

            UIText.ShowNotice(
                "Please provide a vanilla copy of the US alttp ROM\r\n" +
                "for ZScream to use for back up/reference.\r\n" +
                "This should only need to be done once;\r\n" +
                "your copy will be saved across sessions.",
                "Give ROM"
            );

            string fileName;

            if (OpenROM.ShowDialog() is DialogResult.OK) {
                fileName = OpenROM.FileName;
            } else {
                UIText.ShowNotice("Operation cancelled", "Cancelled ROM");
                return false;
            }

            // read the file
            try {
                using var fs = new FileStream(fileName, FileMode.Open, FileAccess.Read);

                // the isolated storage only accepts unheadered
                if (fs.Length != Constants.VanillaROMSize)
                {
                    BadROM();
                    return false;
                }

                fs.Seek(0, SeekOrigin.Begin);
                _rom = new byte[Constants.VanillaROMSize];
                fs.ReadExactly(_rom);

            } catch {
                UIText.ShowError("Something went wrong loading the ROM!");
                _rom = [];
                RomLoaded = false;
                return false;
            }

            // validate the hash
            if (!VerifyCurrentROM()) {
                BadROM();
                return false;
            }

            RomLoaded = true;

            // save to storage
            try {
                using var s = new IsolatedStorageFileStream(USFileName, FileMode.Create, FileAccess.Write, storageFile);
                s.Write(_rom);

            } catch {
                UIText.ShowError("Something went wrong saving the ROM!", "UH OH!");
                return true;
            }

            // finalize rom
            UIText.ShowNotice("Vanilla ROM successfully uploaded", "Good ROM!");
            return true;
        }

        /// <summary>
        /// Shows a message box that's used by a couple things.
        /// </summary>
        private static void BadROM() {
            UIText.ShowError("This is not a vanilla US ROM!", "Bad ROM");
        }

        /// <summary>
        /// Validates that a vanilla ROM has previously been uploaded
        /// and notifies the end-user that one is required for this feature.
        /// </summary>
        /// <returns><see langword="true"/> if a vanilla ROM is available for reference; otherwise, <see langword="false"/></returns>
        public static bool CheckForVanillaROM() {
            if (!VerifyCurrentROM()) {
                UIText.ShowNotice(
                    "This feature requires a vanilla ROM in ZS storage\r\n" +
                    "which you do not appear to have.\r\n" +
                    "Please upload one using the option in the File menu.",
                    "Vanilla required"
                );

                return false;
            }

            return true;
        }

        /// <summary>
        /// Validates the currently stored ROM for being vanilla.
        /// </summary>
        /// <returns><see langword="true"/> if the provided ROM appears vanilla; otherwise, <see langword="false"/></returns>
        private static bool VerifyCurrentROM() {
            if ((_rom?.Length ?? 0) != Constants.VanillaROMSize)
            {
                return false;
            }

            var checkHash = System.Security.Cryptography.SHA256.Create().ComputeHash(_rom!);

            return checkHash.SequenceEqual(UsSha256);
        }

    }
}