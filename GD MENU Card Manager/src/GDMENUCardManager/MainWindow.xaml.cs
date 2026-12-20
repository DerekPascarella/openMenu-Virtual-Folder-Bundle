using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Configuration;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using GDMENUCardManager.Core;
using GongSolutions.Wpf.DragDrop;

namespace GDMENUCardManager
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window, IDropTarget, INotifyPropertyChanged, IDiscImageOptionsViewModel
    {
        private Core.Manager _ManagerInstance;
        public Core.Manager Manager { get { return _ManagerInstance; } }

        private readonly bool showAllDrives = false;
        private string _originalFolderValue;
        private string _rawFolderText;

        // Undo tracking for cell edits
        private GdItem _editingItem;
        private string _editingPropertyName;
        private object _editingOldValue;
        private bool _editingOldTitleWasUserEdited;
        private ArchiveMetadataField? _editingArchiveMetadataField;
        private ArchiveMetadataFieldState _editingArchiveMetadataOldState;
        private ArchiveMetadataFieldState _editingArchiveRegionOldState;

        // Flag to prevent duplicate serial translation dialogs
        private bool _handlingSerialTranslation;

        public event PropertyChangedEventHandler PropertyChanged;

        public ObservableCollection<DriveInfo> DriveList { get; } = new ObservableCollection<DriveInfo>();



        private bool _IsBusy;
        public bool IsBusy
        {
            get { return _IsBusy; }
            set { _IsBusy = value; RaisePropertyChanged(); }
        }

        private DriveInfo _DriveInfo;
        public DriveInfo SelectedDrive
        {
            get { return _DriveInfo; }
            set
            {
                if (IsBusy)
                    return;
                _DriveInfo = value;
                Manager.ItemList.Clear();
                if (value != null)
                {
                    // Clear custom path when selecting a drive
                    if (IsUsingCustomPath)
                    {
                        CustomSdPath = null;
                    }
                    Manager.sdPath = value.RootDirectory.ToString();
                }
                else if (!IsUsingCustomPath)
                {
                    Manager.sdPath = null;
                }
                if (IsFilterActive)
                    ClearFilterFromGrid();
                else
                    Filter = null;
                RaisePropertyChanged();
                RaisePropertyChanged(nameof(HasSdPath));
            }
        }

        private string _TempFolder;
        public string TempFolder
        {
            get { return _TempFolder; }
            set { _TempFolder = value; RaisePropertyChanged(); }
        }

        private string _CustomSdPath;
        public string CustomSdPath
        {
            get { return _CustomSdPath; }
            set
            {
                _CustomSdPath = value;
                RaisePropertyChanged();
                RaisePropertyChanged(nameof(IsUsingCustomPath));
                RaisePropertyChanged(nameof(HasSdPath));
            }
        }

        public bool IsUsingCustomPath => !string.IsNullOrEmpty(CustomSdPath);

        public bool HasSdPath => SelectedDrive != null || IsUsingCustomPath;

        private string _TotalFilesLength = "N/A";
        public string TotalFilesLength
        {
            get { return _TotalFilesLength; }
            private set { _TotalFilesLength = value; RaisePropertyChanged(); }
        }

        private bool _HaveGDIShrinkBlacklist;
        public bool HaveGDIShrinkBlacklist
        {
            get { return _HaveGDIShrinkBlacklist; }
            set { _HaveGDIShrinkBlacklist = value; RaisePropertyChanged(); }
        }

        //private bool _EnableGDIShrink;
        public bool EnableGDIShrink
        {
            get { return Manager.EnableGDIShrink; }
            set { Manager.EnableGDIShrink = value; RaisePropertyChanged(); }
        }

        //private bool _EnableGDIShrinkCompressed;
        public bool EnableGDIShrinkCompressed
        {
            get { return Manager.EnableGDIShrinkCompressed; }
            set { Manager.EnableGDIShrinkCompressed = value; RaisePropertyChanged(); }
        }

        //private bool _EnableGDIShrinkBlackList = true;
        public bool EnableGDIShrinkBlackList
        {
            get { return Manager.EnableGDIShrinkBlackList; }
            set { Manager.EnableGDIShrinkBlackList = value; RaisePropertyChanged(); }
        }

        public bool EnableGDIShrinkExisting
        {
            get { return Manager.EnableGDIShrinkExisting; }
            set { Manager.EnableGDIShrinkExisting = value; RaisePropertyChanged(); }
        }

        public bool EnableRegionPatch
        {
            get { return Manager.EnableRegionPatch; }
            set { Manager.EnableRegionPatch = value; RaisePropertyChanged(); }
        }

        public DiscConversionFormat ConversionFormat
        {
            get { return Manager.ConversionFormat; }
            set
            {
                Manager.ConversionFormat = value;
                RaisePropertyChanged();
                RaisePropertyChanged(nameof(UseCcdConversion));
                RaisePropertyChanged(nameof(UseCdiConversion));
            }
        }

        public bool UseCcdConversion
        {
            get { return ConversionFormat == DiscConversionFormat.Ccd; }
            set { if (value) ConversionFormat = DiscConversionFormat.Ccd; }
        }

        public bool UseCdiConversion
        {
            get { return ConversionFormat == DiscConversionFormat.Cdi; }
            set { if (value) ConversionFormat = DiscConversionFormat.Cdi; }
        }

        public bool EnableRegionPatchExisting
        {
            get { return Manager.EnableRegionPatchExisting; }
            set { Manager.EnableRegionPatchExisting = value; RaisePropertyChanged(); }
        }

        public bool EnableVgaPatch
        {
            get { return Manager.EnableVgaPatch; }
            set { Manager.EnableVgaPatch = value; RaisePropertyChanged(); }
        }

        public bool EnableVgaPatchExisting
        {
            get { return Manager.EnableVgaPatchExisting; }
            set { Manager.EnableVgaPatchExisting = value; RaisePropertyChanged(); }
        }

        public MenuKind MenuKindSelected
        {
            get { return Manager.MenuKindSelected; }
            set
            {
                Manager.MenuKindSelected = value;
                RaisePropertyChanged();
                UpdateFolderColumnVisibility();
                UpdateSortButtonTooltip();
            }
        }

        private string _Filter;
        public string Filter
        {
            get { return _Filter; }
            set { _Filter = value; RaisePropertyChanged(); UpdateSearchMatches(); }
        }

        private bool _IsFilterActive;
        public bool IsFilterActive
        {
            get { return _IsFilterActive; }
            set { _IsFilterActive = value; RaisePropertyChanged(); RaisePropertyChanged(nameof(IsNotFilterActive)); }
        }
        public bool IsNotFilterActive => !IsFilterActive;

        private string _activeFilterText;

        public bool IsArtworkEnabled
        {
            get { return !Manager.ArtworkDisabled; }
        }

        public bool EnableLockCheck
        {
            get { return Manager.EnableLockCheck; }
            set { Manager.EnableLockCheck = value; RaisePropertyChanged(); SaveLockCheckConfig(); }
        }

        public bool EnableFatSort
        {
            get { return Manager.EnableFatSort; }
            set { Manager.EnableFatSort = value; RaisePropertyChanged(); SaveFatSortConfig(); }
        }

        private readonly string fileFilterList;

        public MainWindow()
        {
            InitializeComponent();

            var compressedFileFormats = new string[] { ".7z", ".rar", ".zip" };
            _ManagerInstance = Core.Manager.CreateInstance(new DependencyManager(), compressedFileFormats);
            var fullList = Manager.supportedImageFormats.Concat(compressedFileFormats).Select(x => $"*{x}").ToArray();
            fileFilterList = $"Dreamcast Game ({string.Join("; ", fullList)})|{string.Join(';', fullList)}";

            // Clean up any leftover staging data from a previous update attempt
            UpdateManager.CleanupStaleStagingData();

            this.Loaded += async (ss, ee) =>
            {
                await CheckConfigWritability();

                HaveGDIShrinkBlacklist = File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Constants.GdiShrinkBlacklistFile));

                // If custom path is set, load from it instead of searching for drives
                if (IsUsingCustomPath)
                {
                    await LoadItemsFromCard();
                }
                else
                {
                    FillDriveList();
                }

                // Defer column visibility update until DataGrid is fully loaded
                _ = Dispatcher.BeginInvoke(new Action(() => UpdateFolderColumnVisibility()), System.Windows.Threading.DispatcherPriority.Loaded);

                // Check for updates (non-blocking, silent on failure)
                _ = CheckForUpdateAsync();
            };
            this.Closing += MainWindow_Closing;
            this.PropertyChanged += MainWindow_PropertyChanged;
            this.PreviewKeyDown += MainWindow_PreviewKeyDown;
            Manager.ItemList.CollectionChanged += ItemList_CollectionChanged;
            Manager.MenuKindChanged += Manager_MenuKindChanged;

            SevenZip.SevenZipExtractor.SetLibraryPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Environment.Is64BitProcess ? "7z64.dll" : "7z.dll"));

            // Config parsing. All settings are optional and must reverse to default values if missing.
            bool.TryParse(ConfigurationManager.AppSettings["ShowAllDrives"], out showAllDrives);
            bool.TryParse(ConfigurationManager.AppSettings["Debug"], out Manager.debugEnabled);
            if (bool.TryParse(ConfigurationManager.AppSettings["UseBinaryString"], out bool useBinaryString))
                Converter.ByteSizeToStringConverter.UseBinaryString = useBinaryString;
            if (bool.TryParse(ConfigurationManager.AppSettings["TruncateMenuGDI"], out bool truncateMenuGDI))
                Manager.TruncateMenuGDI = truncateMenuGDI;
            if (bool.TryParse(ConfigurationManager.AppSettings["LockCheck"], out bool lockCheck))
                Manager.EnableLockCheck = lockCheck;
            if (bool.TryParse(ConfigurationManager.AppSettings["FatSort"], out bool fatSort))
                Manager.EnableFatSort = fatSort;

            // Disc Image Options
            if (bool.TryParse(ConfigurationManager.AppSettings["EnableGDIShrink"], out bool gdiShrink))
                Manager.EnableGDIShrink = gdiShrink;
            if (bool.TryParse(ConfigurationManager.AppSettings["EnableGDIShrinkCompressed"], out bool gdiShrinkCompressed))
                Manager.EnableGDIShrinkCompressed = gdiShrinkCompressed;
            if (bool.TryParse(ConfigurationManager.AppSettings["EnableGDIShrinkBlackList"], out bool gdiShrinkBlackList))
                Manager.EnableGDIShrinkBlackList = gdiShrinkBlackList;
            if (bool.TryParse(ConfigurationManager.AppSettings["EnableGDIShrinkExisting"], out bool gdiShrinkExisting))
                Manager.EnableGDIShrinkExisting = gdiShrinkExisting;
            if (bool.TryParse(ConfigurationManager.AppSettings["EnableRegionPatch"], out bool regionPatch))
                Manager.EnableRegionPatch = regionPatch;
            Manager.ConversionFormat = Enum.TryParse(ConfigurationManager.AppSettings["ConversionFormat"], true, out DiscConversionFormat conversionFormat)
                && Enum.IsDefined(typeof(DiscConversionFormat), conversionFormat) ? conversionFormat : DiscConversionFormat.Ccd;
            if (bool.TryParse(ConfigurationManager.AppSettings["EnableRegionPatchExisting"], out bool regionPatchExisting))
                Manager.EnableRegionPatchExisting = regionPatchExisting;
            if (bool.TryParse(ConfigurationManager.AppSettings["EnableVgaPatch"], out bool vgaPatch))
                Manager.EnableVgaPatch = vgaPatch;
            if (bool.TryParse(ConfigurationManager.AppSettings["EnableVgaPatchExisting"], out bool vgaPatchExisting))
                Manager.EnableVgaPatchExisting = vgaPatchExisting;

            var tempFolderConfig = ConfigurationManager.AppSettings["TempFolder"];
            if (!string.IsNullOrEmpty(tempFolderConfig) && Directory.Exists(tempFolderConfig))
                TempFolder = tempFolderConfig;
            else
                TempFolder = Path.GetTempPath();

            // Update repo override (for testing)
            UpdateManager.RepoOverride = ConfigurationManager.AppSettings["UpdateRepoOverride"];

            Title = "GD MENU Card Manager " + Constants.Version;

            // Restore window position and size from config
            RestoreWindowBounds();

            //showAllDrives = true;

            DataContext = this;
        }

        private async void MainWindow_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(SelectedDrive) && SelectedDrive != null)
                await LoadItemsFromCard();
            else if (e.PropertyName == nameof(MenuKindSelected))
            {
                UpdateFolderColumnVisibility();
                UpdateSortButtonTooltip();
            }
        }

        private void Manager_MenuKindChanged(object sender, EventArgs e)
        {
            // Update column visibility and sort tooltip immediately when menu kind is detected during loading
            Dispatcher.Invoke(new Action(() =>
            {
                RaisePropertyChanged(nameof(MenuKindSelected));
                UpdateFolderColumnVisibility();
                UpdateSortButtonTooltip();
            }));
        }

        private void UpdateFolderColumnVisibility()
        {
            if (dg1?.Columns == null)
                return;

            // Find columns by iterating and checking their Header
            DataGridColumn folderColumn = null;
            DataGridColumn typeColumn = null;
            DataGridColumn artColumn = null;
            DataGridTextColumn discColumn = null;

            foreach (var col in dg1.Columns)
            {
                if (col.Header?.ToString() == "Folder")
                    folderColumn = col;
                else if (col is DataGridTemplateColumn templateCol && templateCol.Header?.ToString() == "Type")
                    typeColumn = col;
                else if (col is DataGridTextColumn discTextCol && discTextCol.Header?.ToString() == "Disc")
                    discColumn = discTextCol;
                else if (col.Header?.ToString() == "Artwork")
                    artColumn = col;
            }

            if (folderColumn != null)
            {
                if (MenuKindSelected == MenuKind.openMenu)
                {
                    folderColumn.Visibility = Visibility.Visible;
                    folderColumn.Width = new DataGridLength(1, DataGridLengthUnitType.Star);
                }
                else
                {
                    folderColumn.Visibility = Visibility.Collapsed;
                }
            }

            if (typeColumn != null)
            {
                if (MenuKindSelected == MenuKind.openMenu)
                {
                    typeColumn.Visibility = Visibility.Visible;
                }
                else
                {
                    typeColumn.Visibility = Visibility.Collapsed;
                }
            }

            // Art column: only visible in openMenu mode
            if (artColumn != null)
            {
                bool showArt = MenuKindSelected == MenuKind.openMenu;
                artColumn.Visibility = showArt ? Visibility.Visible : Visibility.Collapsed;
            }

            if (discColumn != null)
            {
                // Make Disc column editable only in openMenu mode
                discColumn.IsReadOnly = (MenuKindSelected != MenuKind.openMenu);
            }
        }

        private void UpdateSortButtonTooltip()
        {
            if (ButtonSort == null) return;
            ButtonSort.ToolTip = MenuKindSelected == MenuKind.openMenu
                ? "Sort list by folder path + title"
                : "Sort list by title";
        }

        private void ItemList_CollectionChanged(object sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
        {
            updateTotalSize();
            UpdateSearchMatches();
        }

        private void MainWindow_Closing(object sender, CancelEventArgs e)
        {
            if (IsBusy)
                e.Cancel = true;
            else
            {
                Manager.ItemList.CollectionChanged -= ItemList_CollectionChanged;//release events
                SaveWindowBounds();
            }
        }

        private void RaisePropertyChanged([CallerMemberName] string propertyName = "")
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        private void updateTotalSize()
        {
            var bsize = ByteSizeLib.ByteSize.FromBytes(Manager.ItemList.Sum(x => x.Length.Bytes));
            TotalFilesLength = Converter.ByteSizeToStringConverter.UseBinaryString ? bsize.ToBinaryString() : bsize.ToString();
        }


        private async Task CheckForUpdateAsync()
        {
            try
            {
                var result = await UpdateManager.CheckForUpdateAsync();
                if (result.ManualUpdateRequired && !UpdateAvailableDialog.ShouldSkipVersion(result.LatestTag))
                {
                    var manualDialog = new ManualUpdateDialog(result.LatestTag, result.LatestVersion, result.ManualReason);
                    manualDialog.Owner = this;
                    manualDialog.ShowDialog();
                }
                else if (result.UpdateAvailable && !UpdateAvailableDialog.ShouldSkipVersion(result.LatestTag))
                {
                    var dialog = new UpdateAvailableDialog(result.LatestTag, result.LatestVersion);
                    dialog.Owner = this;
                    dialog.ShowDialog();

                    if (dialog.UserWantsUpdate)
                    {
                        var wizard = new UpdateWizardWindow(result.LatestTag, result.LatestVersion);
                        wizard.Owner = this;
                        wizard.ShowDialog();
                    }
                }
            }
            catch
            {
                // Silently ignore any update check errors
            }
        }

        private async Task LoadItemsFromCard()
        {
            IsBusy = true;

            try
            {
                bool migrationApproved = false;
                if (await Manager.CheckDiscDbMigrationNeeded())
                {
                    var migrationDialog = new DiscDbMigrationDialog();
                    migrationDialog.Owner = this;
                    migrationDialog.ShowDialog();
                    migrationApproved = migrationDialog.Proceed;
                }

                while (true)
                {
                    try
                    {
                        await Manager.LoadItemsFromCard();
                        break;
                    }
                    catch (DiscDatabaseInUseException ex)
                    {
                        var inUseDialog = new LockedFilesDialog(ex.DatabasePath, ex.Message);
                        inUseDialog.Owner = this;
                        if (inUseDialog.ShowDialog() != true)
                        {
                            // Quit.
                            Application.Current.Shutdown();
                            return;
                        }
                    }
                }

                if (migrationApproved)
                {
                    try
                    {
                        await Manager.PerformDiscDbMigration();
                    }
                    catch (Exception ex)
                    {
                        await Helper.DependencyManager.ShowWarningDialog("Disc Database Migration", $"The database could not be created. The card was loaded without migrating.\n\n{ex.Message}");
                    }
                }

                // Check if any items need metadata scan (old SD cards without cache files)
                var itemsNeedingScan = Manager.GetItemsNeedingMetadataScan();
                if (itemsNeedingScan.Any())
                {
                    var scanDialog = new MetadataScanDialog(itemsNeedingScan.Count);
                    scanDialog.Owner = this;
                    var result = scanDialog.ShowDialog();

                    if (scanDialog.StartScan)
                    {
                        // Perform the metadata scan with progress window
                        await PerformMetadataScan(itemsNeedingScan);
                    }
                    else
                    {
                        // Quit.
                        Application.Current.Shutdown();
                        return;
                    }
                }

                // Initialize BoxDat for artwork management (openMenu only)
                Manager.InitializeBoxDat();

                // Check DAT file status for openMenu
                if (MenuKindSelected == MenuKind.openMenu)
                {
                    await HandleDatFileStatus();
                }

                // Check for serial translations that were applied
                await ShowSerialTranslationDialogIfNeeded();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Problem loading the following folder(s):\n\n{ex.Message}", "Information", MessageBoxButton.OK, MessageBoxImage.None);
            }
            finally
            {
                RaisePropertyChanged(nameof(MenuKindSelected));
                UpdateFolderColumnVisibility();
                IsBusy = false;
            }
        }

        private async Task ShowSerialTranslationDialogIfNeeded()
        {
            var translatedItems = Manager.ItemList.Where(item => item.WasSerialTranslated).ToList();
            if (translatedItems.Count > 0)
            {
                await Helper.DependencyManager.ShowSerialTranslationDialog(translatedItems);
            }
        }

        private async Task PerformMetadataScan(List<GdItem> items)
        {
            var progressWindow = new ProgressWindow();
            progressWindow.Owner = this;
            progressWindow.Title = "Scanning Disc Images";
            progressWindow.TotalItems = items.Count;
            progressWindow.IsIndeterminate = false;
            progressWindow.Show();

            var progress = new Progress<(int current, int total, string name)>(p =>
            {
                progressWindow.ProcessedItems = p.current;
                progressWindow.TextContent = $"Caching metadata: {p.name}";
            });

            try
            {
                await Manager.PerformMetadataScan(items, progress);
            }
            finally
            {
                progressWindow.AllowClose();
                progressWindow.Close();
            }
        }

        private async Task HandleDatFileStatus()
        {
            var status = Manager.CheckDatFilesStatus();

            switch (status)
            {
                case DatFileStatus.BothMissing:
                    {
                        var result = MessageBox.Show(this,
                            "BOX.DAT and ICON.DAT were not found in the expected location.\n\n" +
                            "These files are required for artwork display in openMenu.\n\n" +
                            "Click Yes to create empty DAT files.\n\n" +
                            "Click No to close and add files manually.\n\n" +
                            "Click Cancel to proceed without artwork features.",
                            "Confirmation",
                            MessageBoxButton.YesNoCancel,
                            MessageBoxImage.None);

                        if (result == MessageBoxResult.Yes)
                        {
                            if (!await Manager.EnsureDatFilesWritable()) { Manager.ArtworkDisabled = true; break; }
                            var (success, error) = Manager.CreateEmptyDatFiles();
                            if (!success)
                            {
                                MessageBox.Show(this, $"Failed to create DAT files: {error}", "Error", MessageBoxButton.OK, MessageBoxImage.None);
                                Manager.ArtworkDisabled = true;
                            }
                        }
                        else if (result == MessageBoxResult.No)
                        {
                            // Close and let user add manually.
                            SelectedDrive = null;
                        }
                        else
                        {
                            // Cancel = skip artwork features
                            Manager.ArtworkDisabled = true;
                        }
                        break;
                    }

                case DatFileStatus.BoxMissingIconExists:
                    {
                        var result = MessageBox.Show(this,
                            "BOX.DAT was not found but ICON.DAT exists.\n\n" +
                            "BOX.DAT is required for artwork management.\n\n" +
                            "Click Yes to create an empty BOX.DAT file.\n\n" +
                            "Click No to close and add BOX.DAT manually.\n\n" +
                            "Click Cancel to proceed without artwork features.",
                            "Confirmation",
                            MessageBoxButton.YesNoCancel,
                            MessageBoxImage.None);

                        if (result == MessageBoxResult.Yes)
                        {
                            if (!await Manager.EnsureDatFilesWritable()) { Manager.ArtworkDisabled = true; break; }
                            var (success, error) = Manager.CreateEmptyBoxDat();
                            if (!success)
                            {
                                MessageBox.Show(this, $"Failed to create BOX.DAT: {error}", "Error", MessageBoxButton.OK, MessageBoxImage.None);
                                Manager.ArtworkDisabled = true;
                            }
                        }
                        else if (result == MessageBoxResult.No)
                        {
                            SelectedDrive = null;
                        }
                        else
                        {
                            Manager.ArtworkDisabled = true;
                        }
                        break;
                    }

                case DatFileStatus.BoxExistsIconMissing:
                    {
                        var result = MessageBox.Show(this,
                            "ICON.DAT was not found but BOX.DAT exists.\n\n" +
                            "ICON.DAT can be generated from BOX.DAT by downscaling the artwork.\n\n" +
                            "Click Yes to generate ICON.DAT from BOX.DAT (recommended).\n\n" +
                            "Click No to close and add ICON.DAT manually.\n\n" +
                            "Click Cancel to proceed without artwork features.",
                            "Confirmation",
                            MessageBoxButton.YesNoCancel,
                            MessageBoxImage.None);

                        if (result == MessageBoxResult.Yes)
                        {
                            if (!await Manager.EnsureDatFilesWritable()) { Manager.ArtworkDisabled = true; break; }
                            var (success, error) = Manager.GenerateIconDatFromBox();
                            if (!success)
                            {
                                MessageBox.Show(this, $"Failed to generate ICON.DAT: {error}", "Error", MessageBoxButton.OK, MessageBoxImage.None);
                                Manager.ArtworkDisabled = true;
                            }
                        }
                        else if (result == MessageBoxResult.No)
                        {
                            SelectedDrive = null;
                        }
                        else
                        {
                            Manager.ArtworkDisabled = true;
                        }
                        break;
                    }

                case DatFileStatus.SerialsMismatch:
                    {
                        var result = MessageBox.Show(this,
                            "ICON.DAT entries don't match BOX.DAT entries.\n\n" +
                            "This can happen if the files were modified independently.\n\n" +
                            "Click Yes to regenerate ICON.DAT from BOX.DAT (recommended).\n\n" +
                            "Click No to proceed with mismatched files (some icons may be missing).\n\n" +
                            "Click Cancel to proceed without artwork features.",
                            "Confirmation",
                            MessageBoxButton.YesNoCancel,
                            MessageBoxImage.None);

                        if (result == MessageBoxResult.Yes)
                        {
                            if (!await Manager.EnsureDatFilesWritable()) break;
                            var (success, error) = Manager.GenerateIconDatFromBox();
                            if (!success)
                            {
                                MessageBox.Show(this, $"Failed to regenerate ICON.DAT: {error}", "Error", MessageBoxButton.OK, MessageBoxImage.None);
                            }
                        }
                        else if (result == MessageBoxResult.Cancel)
                        {
                            Manager.ArtworkDisabled = true;
                        }
                        // No = proceed with mismatched files, do nothing
                        break;
                    }

                case DatFileStatus.OK:
                default:
                    // All good, nothing to do
                    break;
            }

            // Update UI based on artwork disabled state
            RaisePropertyChanged(nameof(IsArtworkEnabled));
            UpdateFolderColumnVisibility();
        }

        private async Task Save()
        {
            if (IsBusy)
                return;
            dg1.CommitEdit(DataGridEditingUnit.Cell, true);
            dg1.CommitEdit(DataGridEditingUnit.Row, true);
            IsBusy = true;
            try
            {
                // Check for multi-disc items without serial (openMenu only)
                if (MenuKindSelected == MenuKind.openMenu && HasMultiDiscItemsWithoutSerial())
                {
                    var dialog = new WarningDialog(
                        "One or more disc images that are part of multi-disc sets do not have a required Serial value assigned to them, which will break their display in openMenu.\n\nDo you want to proceed and ignore the disc numbers and counts, or return to make edits?");
                    dialog.Owner = this;

                    if (dialog.ShowDialog() != true || !dialog.Proceed)
                    {
                        IsBusy = false;
                        return;
                    }

                    // Reset disc to 1/1 for items without serial.
                    ResetDiscValuesForItemsWithoutSerial();
                }

                // Check for multi-disc sets exceeding 10 discs (openMenu only)
                if (MenuKindSelected == MenuKind.openMenu && HasMultiDiscSetsExceeding10())
                {
                    var dialog = new WarningDialog(
                        "One or more multi-disc set exceeds 10 discs total, the maximum supported by openMenu.\n\nDo you want to proceed or return to make edits?");
                    dialog.Owner = this;

                    if (dialog.ShowDialog() != true || !dialog.Proceed)
                    {
                        IsBusy = false;
                        return;
                    }
                }

                if (await Manager.Save(TempFolder))
                {
                    MessageBox.Show(this, "Done!", "Information", MessageBoxButton.OK, MessageBoxImage.None);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.None);
            }
            finally
            {
                IsBusy = false;
                updateTotalSize();
            }
        }

        private bool HasMultiDiscItemsWithoutSerial()
        {
            return Manager.ItemList.Any(item =>
            {
                // Skip menu items and compressed files (serial assigned during extraction)
                if (item.Ip?.Name == "GDMENU" || item.Ip?.Name == "openMenu")
                    return false;
                if (item.FileFormat == Core.FileFormat.SevenZip || item.FileFormat == Core.FileFormat.CueBinNonGame)
                    return false;

                if (string.IsNullOrWhiteSpace(item.ProductNumber))
                {
                    var disc = item.Ip?.Disc;
                    if (!string.IsNullOrEmpty(disc))
                    {
                        var parts = disc.Split('/');
                        if (parts.Length == 2 &&
                            int.TryParse(parts[1], out int totalDiscs) &&
                            totalDiscs > 1)
                        {
                            return true;
                        }
                    }
                }
                return false;
            });
        }

        private bool HasMultiDiscSetsExceeding10()
        {
            return Manager.ItemList.Any(item =>
            {
                // Skip menu items
                if (item.Ip?.Name == "GDMENU" || item.Ip?.Name == "openMenu")
                    return false;

                var disc = item.Ip?.Disc;
                if (!string.IsNullOrEmpty(disc))
                {
                    var parts = disc.Split('/');
                    if (parts.Length == 2 &&
                        int.TryParse(parts[1], out int totalDiscs) &&
                        totalDiscs > 10)
                    {
                        return true;
                    }
                }
                return false;
            });
        }

        private void ResetDiscValuesForItemsWithoutSerial()
        {
            foreach (var item in Manager.ItemList)
            {
                // Skip menu items
                if (item.Ip?.Name == "GDMENU" || item.Ip?.Name == "openMenu")
                    continue;

                // If no serial and has multi-disc value, reset to 1/1
                if (string.IsNullOrWhiteSpace(item.ProductNumber) && item.Ip != null)
                {
                    var disc = item.Ip.Disc;
                    if (!string.IsNullOrEmpty(disc))
                    {
                        var parts = disc.Split('/');
                        if (parts.Length == 2 &&
                            int.TryParse(parts[1], out int totalDiscs) &&
                            totalDiscs > 1)
                        {
                            item.Ip.Disc = "1/1";
                            // Trigger UI update
                            item.NotifyIpChanged();
                        }
                    }
                }
            }
        }

        private async Task CheckConfigWritability()
        {
            try
            {
                var config = ConfigurationManager.OpenExeConfiguration(System.Configuration.ConfigurationUserLevel.None);
                var configPath = config.FilePath;

                if (!File.Exists(configPath))
                    return; // nothing to check

                while (true)
                {
                    Core.Helper.TryMakeWritable(configPath);
                    var error = Core.Helper.CheckFileAccessibility(configPath);
                    if (error == null) break; // writable

                    // true=retry, false=proceed without saving
                    if (!await Core.Helper.DependencyManager.ShowConfigReadOnlyDialog(configPath, error))
                    {
                        Core.Manager.ConfigReadOnly = true;
                        break;
                    }
                }
            }
            catch { }
        }

        private void SaveTempFolderConfig()
        {
            if (Core.Manager.ConfigReadOnly) return;
            try
            {
                var config = ConfigurationManager.OpenExeConfiguration(System.Configuration.ConfigurationUserLevel.None);
                var systemDefault = Path.GetTempPath();
                var normalized = Path.GetFullPath(TempFolder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                var normalizedDefault = Path.GetFullPath(systemDefault.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                if (string.Equals(normalized, normalizedDefault, StringComparison.OrdinalIgnoreCase))
                    SetOrAddSetting(config, "TempFolder", "");
                else
                    SetOrAddSetting(config, "TempFolder", TempFolder);
                RetiredSettings.Remove(config);
                config.Save(System.Configuration.ConfigurationSaveMode.Modified);
                ConfigurationManager.RefreshSection("appSettings");
            }
            catch { }
        }

        private void SaveDiscImageOptionsConfig()
        {
            if (Core.Manager.ConfigReadOnly) return;
            try
            {
                var config = ConfigurationManager.OpenExeConfiguration(System.Configuration.ConfigurationUserLevel.None);
                SetOrAddSetting(config, "EnableGDIShrink", Manager.EnableGDIShrink.ToString());
                SetOrAddSetting(config, "EnableGDIShrinkCompressed", Manager.EnableGDIShrinkCompressed.ToString());
                SetOrAddSetting(config, "EnableGDIShrinkBlackList", Manager.EnableGDIShrinkBlackList.ToString());
                SetOrAddSetting(config, "EnableGDIShrinkExisting", Manager.EnableGDIShrinkExisting.ToString());
                SetOrAddSetting(config, "EnableRegionPatch", Manager.EnableRegionPatch.ToString());
                SetOrAddSetting(config, "EnableRegionPatchExisting", Manager.EnableRegionPatchExisting.ToString());
                SetOrAddSetting(config, "ConversionFormat", Manager.ConversionFormat.ToString());
                SetOrAddSetting(config, "EnableVgaPatch", Manager.EnableVgaPatch.ToString());
                SetOrAddSetting(config, "EnableVgaPatchExisting", Manager.EnableVgaPatchExisting.ToString());
                RetiredSettings.Remove(config);
                config.Save(System.Configuration.ConfigurationSaveMode.Modified);
                ConfigurationManager.RefreshSection("appSettings");
            }
            catch { }
        }

        private void SaveLockCheckConfig()
        {
            if (Core.Manager.ConfigReadOnly) return;
            try
            {
                var config = ConfigurationManager.OpenExeConfiguration(System.Configuration.ConfigurationUserLevel.None);
                SetOrAddSetting(config, "LockCheck", Manager.EnableLockCheck.ToString());
                RetiredSettings.Remove(config);
                config.Save(System.Configuration.ConfigurationSaveMode.Modified);
                ConfigurationManager.RefreshSection("appSettings");
            }
            catch
            {
                // Ignore errors saving config
            }
        }

        private void SaveFatSortConfig()
        {
            if (Core.Manager.ConfigReadOnly) return;
            try
            {
                var config = ConfigurationManager.OpenExeConfiguration(System.Configuration.ConfigurationUserLevel.None);
                SetOrAddSetting(config, "FatSort", Manager.EnableFatSort.ToString());
                RetiredSettings.Remove(config);
                config.Save(System.Configuration.ConfigurationSaveMode.Modified);
                ConfigurationManager.RefreshSection("appSettings");
            }
            catch
            {
                // Ignore errors saving config
            }
        }

        private void RestoreWindowBounds()
        {
            try
            {
                if (double.TryParse(ConfigurationManager.AppSettings["WindowLeft"], out double left)
                    && double.TryParse(ConfigurationManager.AppSettings["WindowTop"], out double top)
                    && double.TryParse(ConfigurationManager.AppSettings["WindowWidth"], out double width)
                    && double.TryParse(ConfigurationManager.AppSettings["WindowHeight"], out double height))
                {
                    // Validate saved size against minimums
                    if (width < MinWidth) width = MinWidth;
                    if (height < MinHeight) height = MinHeight;

                    // Check that at least part of the window is visible on some screen
                    bool isOnScreen = false;
                    foreach (var screen in System.Windows.Forms.Screen.AllScreens)
                    {
                        var bounds = screen.WorkingArea;
                        if (left + width > bounds.Left && left < bounds.Right
                            && top + height > bounds.Top && top < bounds.Bottom)
                        {
                            isOnScreen = true;
                            break;
                        }
                    }

                    if (isOnScreen)
                    {
                        WindowStartupLocation = WindowStartupLocation.Manual;
                        Left = left;
                        Top = top;
                        Width = width;
                        Height = height;
                    }
                }
            }
            catch { }
        }

        private static void SetOrAddSetting(System.Configuration.Configuration config, string key, string value)
        {
            if (config.AppSettings.Settings[key] != null)
                config.AppSettings.Settings[key].Value = value;
            else
                config.AppSettings.Settings.Add(key, value);
        }

        private void SaveWindowBounds()
        {
            if (Core.Manager.ConfigReadOnly) return;
            try
            {
                var config = ConfigurationManager.OpenExeConfiguration(System.Configuration.ConfigurationUserLevel.None);

                // Save normal (non-maximized) bounds
                var bounds = WindowState == WindowState.Normal
                    ? new Rect(Left, Top, Width, Height)
                    : RestoreBounds;

                SetOrAddSetting(config, "WindowLeft", bounds.Left.ToString());
                SetOrAddSetting(config, "WindowTop", bounds.Top.ToString());
                SetOrAddSetting(config, "WindowWidth", bounds.Width.ToString());
                SetOrAddSetting(config, "WindowHeight", bounds.Height.ToString());
                RetiredSettings.Remove(config);
                config.Save(System.Configuration.ConfigurationSaveMode.Modified);
                ConfigurationManager.RefreshSection("appSettings");
            }
            catch { }
        }

        void IDropTarget.DragOver(IDropInfo dropInfo)
        {
            if (dropInfo == null)
                return;

            if (IsFilterActive)
            {
                dropInfo.Effects = System.Windows.DragDropEffects.None;
                return;
            }

            DragDropHandler.DragOver(dropInfo);
        }

        async void IDropTarget.Drop(IDropInfo dropInfo)
        {
            if (dropInfo == null)
                return;

            if (IsFilterActive)
                return;

            IsBusy = true;
            ProgressWindow progressWindow = null;
            try
            {
                DropResult result;
                try
                {
                    // The window the factory hands back is shown on the first
                    // report, so it appears after the archive add-mode dialog
                    // and never at all when the user cancels it.
                    result = await DragDropHandler.Drop(dropInfo, Manager, count =>
                    {
                        if (count <= 1)
                            return null;

                        progressWindow = new ProgressWindow();
                        progressWindow.Owner = this;
                        progressWindow.Title = "Adding Disc Images";
                        return new Progress<string>(msg => Dispatcher.Invoke(() =>
                        {
                            if (!progressWindow.IsVisible)
                                progressWindow.Show();
                            progressWindow.TextContent = msg;
                        }));
                    });
                }
                finally
                {
                    if (progressWindow != null)
                    {
                        progressWindow.AllowClose();
                        progressWindow.Close();
                    }
                }

                // Record undo operation based on what happened
                if (result != null)
                {
                    if (result.IsReorder && result.OldOrder != null && result.NewOrder != null)
                    {
                        Manager.UndoManager.RecordChange(new ListReorderOperation("Move Items")
                        {
                            ItemList = Manager.ItemList,
                            OldOrder = result.OldOrder,
                            NewOrder = result.NewOrder
                        });
                    }
                    else if (result.IsAdd && result.AddedItems.Count > 0)
                    {
                        // Check for serial translations that were applied to added items
                        await ShowSerialTranslationDialogIfNeeded();
                    }

                    if (result.UnsupportedRedumpGdi.Count > 0)
                    {
                        MessageBox.Show(this, LegacyRedumpGdiDetector.BuildMessage(result.UnsupportedRedumpGdi),
                            "Information", MessageBoxButton.OK, MessageBoxImage.None);
                    }
                }
            }
            catch (InvalidDropException ex)
            {
                var w = new TextWindow("Ignored folders/files", ex.Message);
                w.Owner = this;
                w.ShowDialog();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.None);
            }
            finally
            {
                IsBusy = false;
            }
        }



        private async void ButtonSaveChanges_Click(object sender, RoutedEventArgs e)
        {
            if (IsFilterActive)
                return;

            var emptySerials = Manager.ItemList
                .Where(x => x.Ip?.Name != "GDMENU" && x.Ip?.Name != "openMenu"
                    && x.FileFormat != Core.FileFormat.SevenZip
                    && x.FileFormat != Core.FileFormat.CueBinNonGame
                    && string.IsNullOrWhiteSpace(x.ProductNumber))
                .ToList();

            if (emptySerials.Count > 0)
            {
                var count = emptySerials.Count;
                var msg = count == 1
                    ? "1 disc image doesn't have a Serial ID assigned to it."
                    : $"{count} disc images don't have Serial IDs assigned to them.";
                msg += "\n\nA valid openMenu configuration requires all disc images are assigned a Serial ID.";
                MessageBox.Show(this, msg, "Error", MessageBoxButton.OK, MessageBoxImage.None);
                return;
            }

            await Save();
        }

        private void ButtonAbout_Click(object sender, RoutedEventArgs e)
        {
            IsBusy = true;
            new AboutWindow { Owner = this }.ShowDialog();
            IsBusy = false;
        }

        private void ButtonFolder_Click(object sender, RoutedEventArgs e)
        {
            var btn = (Button)sender;

            using (var dialog = new System.Windows.Forms.FolderBrowserDialog())
            {
                if ((string)btn.CommandParameter == nameof(TempFolder) && !string.IsNullOrEmpty(TempFolder))
                    dialog.SelectedPath = TempFolder;

                if (dialog.ShowDialog(new Win32Window(this)) == System.Windows.Forms.DialogResult.OK)
                {
                    TempFolder = dialog.SelectedPath;
                    SaveTempFolderConfig();
                }
            }
        }

        private void ButtonResetTempFolder_Click(object sender, RoutedEventArgs e)
        {
            var result = MessageBox.Show(this, "Reset the Temporary Folder path to default?", "Confirmation", MessageBoxButton.YesNo, MessageBoxImage.None);
            if (result == MessageBoxResult.Yes)
            {
                TempFolder = Path.GetTempPath();
                SaveTempFolderConfig();
            }
        }

        //private void DataGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        //{
        //    var grid = sender as DataGridRow;
        //    GdItem model;
        //    if (grid != null && grid.DataContext != null && (model = grid.DataContext as GdItem) != null)
        //    {
        //        IsBusy = true;

        //        var helptext = $"{model.Ip.Name}\n{model.Ip.Version}\n{model.Ip.Disc}";

        //        MessageBox.Show(helptext, "IP.BIN Info", MessageBoxButton.OK, MessageBoxImage.Information);
        //        IsBusy = false;
        //    }
        //}

        private async void ButtonInfo_Click(object sender, RoutedEventArgs e)
        {
            IsBusy = true;
            try
            {
                var btn = (Button)sender;
                var item = (GdItem)btn.CommandParameter;

                if (item.Ip == null)
                    await Manager.LoadIP(item);

                new InfoWindow(item) { Owner = this }.ShowDialog();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.None);
            }
            IsBusy = false;
        }

        private async void ButtonArtwork_Click(object sender, RoutedEventArgs e)
        {
            // Commit any pending cell edits to ensure we read the current Serial value
            dg1.CommitEdit(DataGridEditingUnit.Cell, true);
            dg1.CommitEdit(DataGridEditingUnit.Row, true);

            IsBusy = true;
            try
            {
                var btn = (Button)sender;
                var item = (GdItem)btn.CommandParameter;

                if (item == null || !item.CanManageArtwork)
                    return;

                // Handle serial translation before opening artwork window.
                if (item.WasSerialTranslated)
                {
                    _handlingSerialTranslation = true;
                    try
                    {
                        await Helper.DependencyManager.ShowSerialTranslationDialog(new[] { item });
                    }
                    finally
                    {
                        _handlingSerialTranslation = false;
                    }
                }

                var navigableItems = Manager.ItemList.Where(i => i.CanManageArtwork).ToList();
                new ArtworkWindow(item, Manager, navigableItems) { Owner = this }.ShowDialog();

                // Refresh column visibility in case BoxDat state changed
                UpdateFolderColumnVisibility();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.None);
            }
            finally
            {
                IsBusy = false;
            }
        }

        private void ButtonUndo_Click(object sender, RoutedEventArgs e)
        {
            Manager.UndoManager.Undo();
        }

        private void ButtonRedo_Click(object sender, RoutedEventArgs e)
        {
            Manager.UndoManager.Redo();
        }

        private async void ButtonSort_Click(object sender, RoutedEventArgs e)
        {
            if (IsFilterActive)
                return;
            var sortDescription = MenuKindSelected == MenuKind.openMenu
                ? "Your disc images will be automatically sorted in alphanumeric order based on a combination of Folder and Title.\n\nDo you want to continue?"
                : "Your disc images will be automatically sorted in alphanumeric order based on Title.\n\nDo you want to continue?";
            var result = MessageBox.Show(this,
                sortDescription,
                "Confirmation",
                MessageBoxButton.YesNo,
                MessageBoxImage.None);

            if (result != MessageBoxResult.Yes)
                return;

            IsBusy = true;
            try
            {
                await Manager.SortList();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.None);
            }
            IsBusy = false;
        }

        private async void ButtonBatchRename_Click(object sender, RoutedEventArgs e)
        {
            if (Manager.ItemList.Count == 0)
                return;

            IsBusy = true;
            try
            {
                var w = new CopyNameWindow();
                w.Owner = this;

                if (!w.ShowDialog().GetValueOrDefault())
                    return;

                // Capture old names before batch rename
                var oldTitles = Manager.ItemList.ToDictionary(
                    item => item,
                    item => (
                        Name: item.Name,
                        WasUserEdited: item.HasUserEditedCompressedTitle));

                var count = await Manager.BatchRenameItems(w.NotOnCard, w.OnCard, w.FolderName, w.ParseTosec);

                // Record undo for items whose names actually changed
                if (count > 0)
                {
                    var undoOp = new TitleEditOperation("Batch Rename");

                    foreach (var item in Manager.ItemList)
                    {
                        if (oldTitles.TryGetValue(item, out var old) && item.Name != old.Name)
                        {
                            undoOp.Add(item, old.Name, old.WasUserEdited);
                        }
                    }

                    if (undoOp.Count > 0)
                    {
                        Manager.UndoManager.RecordChange(undoOp);
                    }
                }

                MessageBox.Show(this, $"{count} item(s) renamed", "Information", MessageBoxButton.OK, MessageBoxImage.None);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.None);
            }
            finally
            {
                IsBusy = false;
            }
        }

        private void ButtonDiscImageOptions_Click(object sender, RoutedEventArgs e)
        {
            var window = new DiscImageOptionsWindow(SaveDiscImageOptionsConfig);
            window.DataContext = this;
            window.Owner = this;
            window.ShowDialog();
        }

        private void ButtonDatTools_Click(object sender, RoutedEventArgs e)
        {
            var window = new DatToolsWindow(Manager, async () => await LoadItemsFromCard());
            window.Owner = this;
            window.ShowDialog();
        }

        private void ButtonMenuOptions_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var window = new MenuOptionsWindow(Manager);
                window.Owner = this;
                window.ShowDialog();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.None);
            }
        }

        private async void ButtonFolderTools_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // Only offer the batch rename tab when the full unfiltered list is loaded and has folders
                Dictionary<string, int> folderCounts = null;
                if (!IsFilterActive && Manager.ItemList.Count > 0)
                {
                    var counts = Manager.GetFolderCounts();
                    if (counts.Count > 0)
                        folderCounts = counts;
                }

                var window = new FolderToolsWindow(Manager, folderCounts, Manager.ItemList.Count);
                window.Owner = this;
                window.ShowDialog();

                if (window.FolderMappings != null)
                {
                    // Snapshot before applying.
                    var snapshots = Manager.ItemList.Select(i => new BatchFolderRenameOperation.ItemSnapshot
                    {
                        Item = i,
                        OldFolder = i.Folder,
                        OldAltFolders = new List<string>(i.AlternativeFolders)
                    }).ToList();

                    var oldOrder = new List<GdItem>(Manager.ItemList);

                    var (updatedCount, conflictsRemoved) = Manager.ApplyFolderMappings(window.FolderMappings);

                    // Move any folder artwork along with the renamed paths
                    var artRekeys = Manager.RekeyFolderArtForMappings(window.FolderMappings);

                    // The renames are already applied, so a failed sort still falls through to record them.
                    bool sorted = false;
                    string sortError = null;
                    IsBusy = true;
                    try
                    {
                        sorted = await Manager.SortFolderContents(window.FolderSorts);
                    }
                    catch (Exception ex)
                    {
                        sortError = ex.Message;
                    }
                    IsBusy = false;

                    if (updatedCount > 0 || conflictsRemoved > 0 || sorted)
                    {
                        // Fill in new values and filter to only changed items.
                        var undoOp = new BatchFolderRenameOperation();
                        foreach (var s in snapshots)
                        {
                            s.NewFolder = s.Item.Folder;
                            s.NewAltFolders = new List<string>(s.Item.AlternativeFolders);
                            if (s.OldFolder != s.NewFolder || !s.OldAltFolders.SequenceEqual(s.NewAltFolders))
                                undoOp.Snapshots.Add(s);
                        }

                        undoOp.FolderArtDat = Manager.FolderArtDat;
                        undoOp.ArtRekeys = artRekeys;

                        if (sorted)
                        {
                            undoOp.Reorder = new ListReorderOperation
                            {
                                ItemList = Manager.ItemList,
                                OldOrder = oldOrder,
                                NewOrder = new List<GdItem>(Manager.ItemList)
                            };
                        }

                        if (undoOp.Snapshots.Count > 0 || artRekeys.Count > 0 || sorted)
                            Manager.UndoManager.RecordChange(undoOp);

                        var msg = "";
                        if (updatedCount > 0 || conflictsRemoved > 0)
                            msg = $"{updatedCount} disc image(s) updated across {window.FolderMappings.Count} folder(s).";
                        if (conflictsRemoved > 0)
                            msg += $"\n\n{conflictsRemoved} additional folder path(s) were automatically removed because they became duplicates of their disc image's primary folder path after renaming.";
                        if (sorted)
                            msg += (msg.Length > 0 ? "\n\n" : "") + $"Contents of {window.FolderSorts.Count} folder(s) sorted by title.";
                        msg += "\n\nClick 'Save Changes' to write updates to SD card.";

                        MessageBox.Show(this, msg, "Information", MessageBoxButton.OK, MessageBoxImage.None);
                    }
                    else
                    {
                        MessageBox.Show(this, "No changes were made.", "Information", MessageBoxButton.OK, MessageBoxImage.None);
                    }

                    if (sortError != null)
                        MessageBox.Show(this, sortError, "Error", MessageBoxButton.OK, MessageBoxImage.None);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.None);
            }
        }

        private async void ButtonPreload_Click(object sender, RoutedEventArgs e)
        {
            if (Manager.ItemList.Count == 0)
                return;

            IsBusy = true;
            try
            {
                await Manager.LoadIpAll();
            }
            catch (ProgressWindowClosedException) { }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.None);
            }
            finally
            {
                IsBusy = false;
            }
        }

        private void ButtonRefreshDrive_Click(object sender, RoutedEventArgs e)
        {
            if (IsBusy)
                return;
            // Clear custom path if set
            if (IsUsingCustomPath)
            {
                CustomSdPath = null;
                Manager.sdPath = null;
                Manager.ItemList.Clear();
            }

            var previousDrive = SelectedDrive;
            FillDriveList(true);

            // Swapping cards in the same reader keeps the drive letter. The refreshed
            // list is identical, leaving no selection change to trigger a reload.
            if (SelectedDrive != null && ReferenceEquals(SelectedDrive, previousDrive)
                && DriveList.Contains(SelectedDrive))
            {
                // DriveInfo raises no change notification. Swapping in fresh instances
                // is what makes the bound volume labels read the card in the reader now.
                var selectedIndex = DriveList.IndexOf(SelectedDrive);
                var scanned = DriveInfo.GetDrives();
                for (int i = 0; i < DriveList.Count; i++)
                {
                    var match = scanned.FirstOrDefault(x => x.Name == DriveList[i].Name);
                    if (match != null)
                        DriveList[i] = match;
                }
                SelectedDrive = DriveList[selectedIndex];
            }
        }

        private async void ButtonBrowseSdPath_Click(object sender, RoutedEventArgs e)
        {
            if (IsBusy)
                return;
            using (var dialog = new System.Windows.Forms.FolderBrowserDialog())
            {
                dialog.Description = "Select SD Card Folder";
                if (dialog.ShowDialog(new Win32Window(this)) == System.Windows.Forms.DialogResult.OK)
                {
                    var selectedPath = dialog.SelectedPath;

                    // Check if it looks like a GDEMU SD card
                    bool hasGdemuIni = Helper.FileExistsIgnoreCase(Path.Combine(selectedPath, Constants.MenuConfigTextFile));
                    bool has01Folder = Directory.Exists(Path.Combine(selectedPath, "01"));

                    if (!hasGdemuIni && !has01Folder)
                    {
                        MessageBox.Show(this,
                            "The selected folder does not appear to be a GDEMU SD card.\n\n" +
                            "No GDEMU.INI file or numbered folders (01, 02, etc.) were found.\n\n" +
                            "You may proceed, but the folder may not work as expected.",
                            "Information",
                            MessageBoxButton.OK,
                            MessageBoxImage.None);
                    }

                    if (IsBusy)
                        return;
                    // Set the custom path
                    CustomSdPath = selectedPath;
                    Manager.sdPath = selectedPath;
                    SelectedDrive = null; // Clear drive selection

                    // Load items from the custom path
                    await LoadItemsFromCard();
                }
            }
        }

        private void FillDriveList(bool isRefreshing = false)
        {
            var list = DriveInfo.GetDrives().Where(x => (showAllDrives || x.DriveType == DriveType.Removable) && x.IsReady && (showAllDrives || x.DriveFormat.StartsWith("FAT"))).ToArray();

            if (isRefreshing)
            {
                if (DriveList.Select(x => x.Name).SequenceEqual(list.Select(x => x.Name)))
                    return;

                DriveList.Clear();
            }
            // Fill drive list and try to find drive with gdemu contents.
            foreach (DriveInfo drive in list)
            {
                DriveList.Add(drive);
                // Look for GDEMU.INI file.
                if (SelectedDrive == null && Helper.FileExistsIgnoreCase(Path.Combine(drive.RootDirectory.FullName, Constants.MenuConfigTextFile)))
                    SelectedDrive = drive;
            }

            // Look for 01 folder.
            if (SelectedDrive == null)
            {
                foreach (DriveInfo drive in list)
                    if (Directory.Exists(Path.Combine(drive.RootDirectory.FullName, "01")))
                    {
                        SelectedDrive = drive;
                        break;
                    }
            }


            if (!DriveList.Any())
                return;

            if (SelectedDrive == null)
                SelectedDrive = DriveList.LastOrDefault();
        }

        private void ContextMenu_Opened(object sender, RoutedEventArgs e)
        {
            if (sender is ContextMenu menu)
            {
                // Exclude menu entry (folder 01) from count
                int count = dg1.SelectedItems.Cast<GdItem>().Count(x => x.SdNumber != 1);
                bool isMultiple = count > 1;

                // Update title header
                var titleItem = menu.Items.OfType<MenuItem>()
                    .FirstOrDefault(m => m.Name == "MenuItemTitle");
                if (titleItem != null)
                {
                    titleItem.Header = isMultiple ? $"{count} Disc Images" : ((GdItem)dg1.SelectedItem)?.Name;
                }

                // Update auto rename header and folder/file sub-items
                var autoRenameItem = menu.Items.OfType<MenuItem>()
                    .FirstOrDefault(m => m.Name == "MenuItemAutoRename");
                if (autoRenameItem != null)
                {
                    autoRenameItem.Header = isMultiple ? "Automatically Rename Titles" : "Automatically Rename Title";

                    // Folder/file rename only available when ALL selected non-menu items are off the SD card
                    bool allOffSdCard = dg1.SelectedItems.Cast<GdItem>()
                        .Where(g => g.SdNumber != 1)
                        .All(g => g.IsNotOnSdCard);

                    var renameFolderItem = autoRenameItem.Items.OfType<MenuItem>()
                        .FirstOrDefault(m => m.Name == "MenuItemRenameFolder");
                    if (renameFolderItem != null)
                        renameFolderItem.IsEnabled = allOffSdCard;

                    var renameFileItem = autoRenameItem.Items.OfType<MenuItem>()
                        .FirstOrDefault(m => m.Name == "MenuItemRenameFile");
                    if (renameFileItem != null)
                        renameFileItem.IsEnabled = allOffSdCard;
                }

                // Update assign folder header
                var assignFolderItem = menu.Items.OfType<MenuItem>()
                    .FirstOrDefault(m => m.Name == "MenuItemAssignFolder");
                if (assignFolderItem != null)
                {
                    assignFolderItem.Header = isMultiple ? "Assign Folder Paths" : "Assign Folder Path";
                }

                var assignAltItem = menu.Items.OfType<MenuItem>()
                    .FirstOrDefault(m => m.Name == "MenuItemAssignAltFolders");
                if (assignAltItem != null)
                {
                    assignAltItem.Header = "Assign Additional Folder Paths";
                    assignAltItem.IsEnabled = !isMultiple;
                }

                // Selection sort needs two or more rows that sit next to each other in the grid
                var selected = new HashSet<GdItem>(dg1.SelectedItems.Cast<GdItem>().Where(x => x.SdNumber != 1));
                int first = -1, last = -1;
                for (int i = 0; i < dg1.Items.Count; i++)
                {
                    if (dg1.Items[i] is GdItem row && selected.Contains(row))
                    {
                        if (first < 0)
                            first = i;
                        last = i;
                    }
                }
                bool canSortSelection = selected.Count > 1 && last - first == selected.Count - 1;

                var sortSeparator = menu.Items.OfType<Separator>()
                    .FirstOrDefault(m => m.Name == "SeparatorSortSelection");
                if (sortSeparator != null)
                    sortSeparator.Visibility = canSortSelection ? Visibility.Visible : Visibility.Collapsed;

                var sortTitleItem = menu.Items.OfType<MenuItem>()
                    .FirstOrDefault(m => m.Name == "MenuItemSortSelectionTitle");
                if (sortTitleItem != null)
                {
                    sortTitleItem.Visibility = canSortSelection ? Visibility.Visible : Visibility.Collapsed;
                    sortTitleItem.IsEnabled = !IsFilterActive;
                }

                var sortFolderItem = menu.Items.OfType<MenuItem>()
                    .FirstOrDefault(m => m.Name == "MenuItemSortSelectionFolder");
                if (sortFolderItem != null)
                {
                    sortFolderItem.Visibility = canSortSelection && MenuKindSelected == MenuKind.openMenu ? Visibility.Visible : Visibility.Collapsed;
                    sortFolderItem.IsEnabled = !IsFilterActive;
                }
            }
        }

        private void MenuItemRename_Click(object sender, RoutedEventArgs e)
        {
            // Protect menu entry (folder 01) from renaming
            var selectedItem = dg1.SelectedItem as GdItem;
            if (selectedItem?.SdNumber == 1)
                return;

            dg1.CurrentCell = new DataGridCellInfo(dg1.SelectedItem, dg1.Columns[4]);
            dg1.BeginEdit();
        }

        private void MenuItemRenameSentence_Click(object sender, RoutedEventArgs e)
        {
            dg1.CurrentCell = new DataGridCellInfo(dg1.SelectedItem, dg1.Columns[4]);
            // Filter out menu entry (folder 01) from renaming
            var items = dg1.SelectedItems.Cast<GdItem>().Where(x => x.SdNumber != 1).ToList();

            if (items.Count == 0)
                return;

            var undoOp = new TitleEditOperation("Title Case");

            foreach (var item in items)
            {
                string oldTitle = item.Name;
                bool oldState = item.HasUserEditedCompressedTitle;
                string requestedTitle = TitleCaseHelper.ToTitleCase(item.Name);
                if (item.CommitUserTitle(oldTitle, requestedTitle))
                    undoOp.Add(item, oldTitle, oldState);
            }

            if (undoOp.Count > 0)
            {
                Manager.UndoManager.RecordChange(undoOp);
            }
        }

        private void MenuItemRenameUppercase_Click(object sender, RoutedEventArgs e)
        {
            dg1.CurrentCell = new DataGridCellInfo(dg1.SelectedItem, dg1.Columns[4]);
            // Filter out menu entry (folder 01) from renaming
            var items = dg1.SelectedItems.Cast<GdItem>().Where(x => x.SdNumber != 1).ToList();

            if (items.Count == 0)
                return;

            var undoOp = new TitleEditOperation("Uppercase");

            foreach (var item in items)
            {
                string oldTitle = item.Name;
                bool oldState = item.HasUserEditedCompressedTitle;
                string requestedTitle = item.Name.ToUpperInvariant();
                if (item.CommitUserTitle(oldTitle, requestedTitle))
                    undoOp.Add(item, oldTitle, oldState);
            }

            if (undoOp.Count > 0)
            {
                Manager.UndoManager.RecordChange(undoOp);
            }
        }

        private void MenuItemRenameLowercase_Click(object sender, RoutedEventArgs e)
        {
            dg1.CurrentCell = new DataGridCellInfo(dg1.SelectedItem, dg1.Columns[4]);
            // Filter out menu entry (folder 01) from renaming
            var items = dg1.SelectedItems.Cast<GdItem>().Where(x => x.SdNumber != 1).ToList();

            if (items.Count == 0)
                return;

            var undoOp = new TitleEditOperation("Lowercase");

            foreach (var item in items)
            {
                string oldTitle = item.Name;
                bool oldState = item.HasUserEditedCompressedTitle;
                string requestedTitle = item.Name.ToLowerInvariant();
                if (item.CommitUserTitle(oldTitle, requestedTitle))
                    undoOp.Add(item, oldTitle, oldState);
            }

            if (undoOp.Count > 0)
            {
                Manager.UndoManager.RecordChange(undoOp);
            }
        }

        private async void MenuItemRenameIP_Click(object sender, RoutedEventArgs e)
        {
            await renameSelection(RenameBy.Ip);
        }
        private async void MenuItemRenameFolder_Click(object sender, RoutedEventArgs e)
        {
            await renameSelection(RenameBy.Folder);
        }
        private async void MenuItemRenameFile_Click(object sender, RoutedEventArgs e)
        {
            await renameSelection(RenameBy.File);
        }

        private async Task renameSelection(RenameBy renameBy)
        {
            IsBusy = true;
            try
            {
                // Filter out menu entry (folder 01) from renaming
                var items = dg1.SelectedItems.Cast<GdItem>().Where(x => x.SdNumber != 1).ToList();

                if (items.Count == 0)
                {
                    IsBusy = false;
                    return;
                }

                // Capture old names before rename
                var oldTitles = items.ToDictionary(
                    item => item,
                    item => (
                        Name: item.Name,
                        WasUserEdited: item.HasUserEditedCompressedTitle));

                await Manager.RenameItems(items, renameBy);

                // Record undo for items whose names actually changed
                var undoOp = new TitleEditOperation($"Rename by {renameBy}");

                foreach (var item in items)
                {
                    if (oldTitles.TryGetValue(item, out var old) && item.Name != old.Name)
                    {
                        undoOp.Add(item, old.Name, old.WasUserEdited);
                    }
                }

                if (undoOp.Count > 0)
                {
                    Manager.UndoManager.RecordChange(undoOp);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.None);
            }
            IsBusy = false;
        }

        private async void MenuItemAssignFolder_Click(object sender, RoutedEventArgs e)
        {
            // Commit any pending cell edits
            dg1.CommitEdit(DataGridEditingUnit.Cell, true);
            dg1.CommitEdit(DataGridEditingUnit.Row, true);

            // Only allow in openMenu mode
            if (MenuKindSelected != MenuKind.openMenu)
            {
                MessageBox.Show(this, "Assign Folder Path is only available in openMenu mode.", "Information", MessageBoxButton.OK, MessageBoxImage.None);
                return;
            }

            var selectedItems = dg1.SelectedItems.Cast<GdItem>().ToList();

            // Filter out menu items
            selectedItems = selectedItems.Where(item =>
                item.Ip?.Name != "GDMENU" && item.Ip?.Name != "openMenu").ToList();

            if (selectedItems.Count == 0)
            {
                MessageBox.Show(this, "No valid items selected.", "Information", MessageBoxButton.OK, MessageBoxImage.None);
                return;
            }

            // Handle serial translations before proceeding.
            var translatedItems = selectedItems.Where(item => item.WasSerialTranslated).ToList();
            if (translatedItems.Count > 0)
            {
                _handlingSerialTranslation = true;
                try
                {
                    await Helper.DependencyManager.ShowSerialTranslationDialog(translatedItems);
                }
                finally
                {
                    _handlingSerialTranslation = false;
                }
            }

            Manager.InitializeKnownFolders();
            var dialog = new AssignFolderWindow(selectedItems.Count, Manager.KnownFolders);
            dialog.Owner = this;

            if (dialog.ShowDialog() == true)
            {
                var folderPath = GdItem.CleanFolderPath(dialog.FolderPath) ?? string.Empty;

                // Check if the new primary folder conflicts with any item's alt folders.
                if (!string.IsNullOrEmpty(folderPath))
                {
                    var conflicting = selectedItems.Where(item =>
                        item.AlternativeFolders.Contains(folderPath)).ToList();
                    if (conflicting.Count > 0)
                    {
                        MessageBox.Show(this, "This folder path is already assigned to this disc image as an additional folder path.",
                            "Information", MessageBoxButton.OK, MessageBoxImage.None);
                        return;
                    }
                }

                var undoOp = new MultiPropertyEditOperation("Assign Folder Path")
                {
                    PropertyName = nameof(GdItem.Folder)
                };

                foreach (var item in selectedItems)
                {
                    var oldFolder = item.Folder;
                    if (oldFolder != folderPath)
                    {
                        undoOp.Edits.Add((item, oldFolder, folderPath));
                        item.Folder = folderPath;
                    }
                }

                if (undoOp.Edits.Count > 0)
                {
                    Manager.UndoManager.RecordChange(undoOp);
                }
            }
        }

        private void MenuItemSortSelectionTitle_Click(object sender, RoutedEventArgs e)
        {
            SortSelectedRows(false);
        }

        private void MenuItemSortSelectionFolder_Click(object sender, RoutedEventArgs e)
        {
            SortSelectedRows(true);
        }

        private async void SortSelectedRows(bool byFolder)
        {
            dg1.CommitEdit(DataGridEditingUnit.Cell, true);
            dg1.CommitEdit(DataGridEditingUnit.Row, true);

            var selectedItems = dg1.SelectedItems.Cast<GdItem>().Where(x => x.SdNumber != 1).ToList();

            var sortDescription = byFolder
                ? $"The {selectedItems.Count} selected disc images will be automatically sorted in alphanumeric order based on a combination of Folder and Title.\n\nDo you want to continue?"
                : $"The {selectedItems.Count} selected disc images will be automatically sorted in alphanumeric order based on Title.\n\nDo you want to continue?";
            var result = MessageBox.Show(this,
                sortDescription,
                "Confirmation",
                MessageBoxButton.YesNo,
                MessageBoxImage.None);

            if (result != MessageBoxResult.Yes)
                return;

            IsBusy = true;
            try
            {
                await Manager.SortSelection(selectedItems, byFolder);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.None);
            }
            IsBusy = false;

            dg1.SelectedItems.Clear();
            foreach (var item in selectedItems)
                dg1.SelectedItems.Add(item);
        }

        private void MenuItemAssignAltFolders_Click(object sender, RoutedEventArgs e)
        {
            dg1.CommitEdit(DataGridEditingUnit.Cell, true);
            dg1.CommitEdit(DataGridEditingUnit.Row, true);

            if (MenuKindSelected != MenuKind.openMenu)
            {
                MessageBox.Show(this, "Additional folder paths are only available in openMenu mode.",
                    "Information", MessageBoxButton.OK, MessageBoxImage.None);
                return;
            }

            var item = dg1.SelectedItems.Cast<GdItem>()
                .FirstOrDefault(x => x.SdNumber != 1);

            if (item == null)
                return;

            Manager.InitializeKnownFolders();
            var dlg = new AssignAltFoldersWindow(item, Manager.KnownFolders);
            dlg.Owner = this;

            if (dlg.ShowDialog() == true)
            {
                var oldAltFolders = new List<string>(item.AlternativeFolders);
                var newAltFolders = dlg.GetAltFolders();

                if (!oldAltFolders.SequenceEqual(newAltFolders))
                {
                    item.AlternativeFolders = newAltFolders;
                    Manager.UndoManager.RecordChange(new AltFoldersChangeOperation
                    {
                        Item = item,
                        OldAltFolders = oldAltFolders,
                        NewAltFolders = new List<string>(item.AlternativeFolders)
                    });
                }
            }
        }

        private void DataGrid_PreparingCellForEdit(object sender, DataGridPreparingCellForEditEventArgs e)
        {
            if (e.Column.Header?.ToString() != "Title") return;
            if (!(e.EditingElement is ContentPresenter cp)) return;

            // Unlike a text column's editor, the template's TextBox is not focused
            // automatically, and its visual tree may not exist yet.
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, new Action(() =>
            {
                var tb = FindVisualChild<TextBox>(cp);
                if (tb != null)
                {
                    tb.Focus();
                    tb.SelectAll();
                }
            }));
        }

        private void DataGrid_BeginningEdit(object sender, DataGridBeginningEditEventArgs e)
        {
            if (e.Row?.DataContext is GdItem item)
            {
                bool isMenuItem = item.Ip?.Name == "GDMENU" || item.Ip?.Name == "openMenu";

                if (isMenuItem)
                {
                    e.Cancel = true;
                    ClearEditingCapture();
                    return;
                }

                string header = e.Column.Header?.ToString();
                _editingArchiveMetadataField = null;
                if (item.FileFormat == FileFormat.SevenZip &&
                    TryGetArchiveMetadataField(header, out var archiveField))
                {
                    if (!ArchiveMetadataEditPolicy.CanEdit(
                        item,
                        archiveField,
                        MenuKindSelected))
                    {
                        e.Cancel = true;
                        ClearEditingCapture();
                        return;
                    }

                    _editingArchiveMetadataField = archiveField;
                    _editingArchiveMetadataOldState =
                        item.CaptureArchiveMetadataFieldState(archiveField);
                    if (archiveField == ArchiveMetadataField.Type)
                    {
                        _editingArchiveRegionOldState =
                            item.CaptureArchiveMetadataFieldState(
                                ArchiveMetadataField.Region);
                    }
                }
                else if (header == "Region" && !CanEditRegion(item))
                {
                    e.Cancel = true;
                    ClearEditingCapture();
                    return;
                }
                else if (header == "Disc" && MenuKindSelected != MenuKind.openMenu)
                {
                    e.Cancel = true;
                    ClearEditingCapture();
                    return;
                }

                _editingItem = item;
                _editingOldTitleWasUserEdited = false;
                var column = e.Column;
                if (column.Header?.ToString() == "Title")
                {
                    _editingPropertyName = nameof(GdItem.Name);
                    _editingOldValue = item.Name;
                    _editingOldTitleWasUserEdited = item.HasUserEditedCompressedTitle;
                }
                else if (column.Header?.ToString() == "Serial")
                {
                    _editingPropertyName = nameof(GdItem.ProductNumber);
                    _editingOldValue = item.ProductNumber;
                }
                else if (column.Header?.ToString() == "Folder")
                {
                    _editingPropertyName = nameof(GdItem.Folder);
                    _editingOldValue = item.Folder;
                }
                else if (column.Header?.ToString() == "Type")
                {
                    _editingPropertyName = nameof(GdItem.DiscType);
                    _editingOldValue = item.DiscType;
                }
                else if (column.Header?.ToString() == "Disc")
                {
                    _editingPropertyName = nameof(GdItem.Disc);
                    _editingOldValue = item.Disc;
                }
                else if (column.Header?.ToString() == "Region")
                {
                    _editingPropertyName = nameof(GdItem.Region);
                    _editingOldValue = item.Region;
                }
                else
                {
                    ClearEditingCapture();
                }
            }
        }

        private void DataGrid_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
        {
            if (e.EditAction == DataGridEditAction.Cancel)
            {
                ClearEditingCapture();
                return;
            }

            if (_editingItem == null || _editingPropertyName == null)
                return;

            // Capture values in local variables
            var item = _editingItem;
            var propertyName = _editingPropertyName;
            var oldValue = _editingOldValue;
            var archiveField = _editingArchiveMetadataField;
            var archiveOldState = _editingArchiveMetadataOldState;
            var archiveRegionOldState = _editingArchiveRegionOldState;

            // Read the editing element directly, since the binding may not have updated yet.
            object newValue = null;
            if (e.EditingElement is TextBox textBox)
            {
                newValue = textBox.Text;
            }
            else if (e.EditingElement is ComboBox comboBox)
            {
                // For ComboBox, check if it's text-based (IsEditable) or selection-based
                if (comboBox.IsEditable)
                    newValue = comboBox.Text;
                else
                    newValue = comboBox.SelectedItem;
            }
            else
            {
                // For template columns, the editing element might be a container
                // Try to find the actual control within
                var comboBoxInTemplate = FindVisualChild<ComboBox>(e.EditingElement);
                if (comboBoxInTemplate != null)
                {
                    if (comboBoxInTemplate.IsEditable)
                        newValue = comboBoxInTemplate.Text;
                    else
                        newValue = comboBoxInTemplate.SelectedItem;
                }
                else
                {
                    var textBoxInTemplate = FindVisualChild<TextBox>(e.EditingElement);
                    if (textBoxInTemplate != null)
                    {
                        newValue = textBoxInTemplate.Text;
                    }
                }
            }

            // Validate printable ASCII for Title, Serial, and Folder columns
            if (newValue is string newStr &&
                (propertyName == nameof(GdItem.Name) || propertyName == nameof(GdItem.ProductNumber) || propertyName == nameof(GdItem.Folder)) &&
                !Helper.IsValidPrintableAscii(newStr))
            {
                MessageBox.Show(this,
                    "Only printable ASCII characters (letters, numbers, and standard symbols) are supported by openMenu.",
                    "Information", MessageBoxButton.OK, MessageBoxImage.None);
                // Revert the editing element
                var revertValue = oldValue as string ?? "";
                if (e.EditingElement is TextBox revertTb)
                    revertTb.Text = revertValue;
                else if (e.EditingElement is ComboBox revertCb)
                    revertCb.Text = revertValue;
                else
                {
                    var comboInTemplate = FindVisualChild<ComboBox>(e.EditingElement);
                    if (comboInTemplate != null)
                        comboInTemplate.Text = revertValue;
                    else
                    {
                        var tbInTemplate = FindVisualChild<TextBox>(e.EditingElement);
                        if (tbInTemplate != null)
                            tbInTemplate.Text = revertValue;
                    }
                }
                e.Cancel = true;
                // Keep editing state so the next commit attempt can validate.
                return;
            }

            bool oldTitleState = _editingOldTitleWasUserEdited;

            if (propertyName == nameof(GdItem.Name))
            {
                ClearEditingCapture();

                if (newValue is string requestedTitle &&
                    item.CommitUserTitle(oldValue as string, requestedTitle))
                {
                    SetEditingTextBoxText(e.EditingElement, item.Name);
                    var operation = new TitleEditOperation("Edit Title");
                    operation.Add(item, oldValue as string, oldTitleState);
                    Manager.UndoManager.RecordChange(operation);
                }

                return;
            }

            if (archiveField.HasValue)
            {
                ClearEditingCapture();
                string requested = newValue as string;
                if (archiveField.Value == ArchiveMetadataField.Region)
                {
                    requested = GdItem.NormalizeRegion(requested);
                    if (requested == null)
                    {
                        SetEditingControlValue(e.EditingElement, archiveOldState.Value);
                        return;
                    }
                }

                if (!item.CommitUserArchiveMetadata(archiveField.Value, requested))
                {
                    SetEditingControlValue(e.EditingElement, archiveOldState.Value);
                    return;
                }

                var archiveNewState =
                    item.CaptureArchiveMetadataFieldState(archiveField.Value);
                SetEditingControlValue(e.EditingElement, archiveNewState.Value);
                string operationDescription = "Edit " + e.Column.Header;
                if (archiveField.Value == ArchiveMetadataField.Serial)
                {
                    QueueArchiveSerialTranslationOperation(
                        item,
                        archiveOldState,
                        operationDescription);
                    return;
                }

                var operation = new ArchiveMetadataEditOperation(
                    operationDescription);
                operation.Add(
                    item,
                    archiveField.Value,
                    archiveOldState,
                    archiveNewState);

                if (archiveField.Value == ArchiveMetadataField.Type &&
                    item.DiscType != "Game" &&
                    item.CommitUserArchiveMetadata(
                        ArchiveMetadataField.Region,
                        null))
                {
                    operation.Add(
                        item,
                        ArchiveMetadataField.Region,
                        archiveRegionOldState,
                        item.CaptureArchiveMetadataFieldState(
                            ArchiveMetadataField.Region));
                }

                Manager.UndoManager.RecordChange(operation);
                return;
            }

            if (propertyName == nameof(GdItem.Region))
            {
                ClearEditingCapture();

                var oldRegion = oldValue as string;
                var normalized = GdItem.NormalizeRegion(newValue as string);

                if (normalized == null || normalized == oldRegion)
                {
                    // Invalid or unchanged input, silently put the old value back.
                    SetEditingTextBoxText(e.EditingElement, oldRegion ?? "");
                    item.Region = oldRegion;
                    return;
                }

                // push the normalized value so the binding commits it (e.g., "ej" becomes "JE")
                SetEditingTextBoxText(e.EditingElement, normalized);

                // No undo entry if the previous value wasn't a usable region.
                if (oldRegion != null && GdItem.NormalizeRegion(oldRegion) == oldRegion)
                {
                    Manager.UndoManager.RecordChange(new PropertyEditOperation
                    {
                        Item = item,
                        PropertyName = nameof(GdItem.Region),
                        OldValue = oldRegion,
                        NewValue = normalized
                    });
                }

                // Image gets patched to match on save.
                item.Region = normalized;
                return;
            }

            ClearEditingCapture();

            // Only record if we got a new value and it's different from old
            if (newValue != null && !Equals(oldValue, newValue))
            {
                // LostFocus puts the old folder back when the new one is already an additional folder.
                if (propertyName == nameof(GdItem.Folder) && newValue is string newFolder &&
                    item.AlternativeFolders.Contains(GdItem.CleanFolderPath(newFolder)))
                    return;

                object committedValue = newValue;
                if (propertyName == nameof(GdItem.ProductNumber))
                {
                    item.ProductNumber = newValue as string;
                    committedValue = item.ProductNumber;
                }
                else if (propertyName == nameof(GdItem.DiscType))
                {
                    item.DiscType = newValue as string;
                    committedValue = item.DiscType;
                }
                else if (propertyName == nameof(GdItem.Disc))
                {
                    item.Disc = newValue as string;
                    committedValue = item.Disc;
                }

                // Cleanup can turn the typed text back into the old value (e.g., "t-8119n"), which
                // needs no undo step. A serial can still have a translation to confirm.
                if (Equals(oldValue, committedValue))
                {
                    if (propertyName == nameof(GdItem.ProductNumber))
                        QueueSerialTranslationDialog(item);
                    return;
                }

                Manager.UndoManager.RecordChange(new PropertyEditOperation
                {
                    Item = item,
                    PropertyName = propertyName,
                    OldValue = oldValue,
                    NewValue = committedValue
                });

                // If Serial column was edited, check for translation after binding updates
                // Skip if a button handler is already handling the translation
                if (propertyName == nameof(GdItem.ProductNumber))
                    QueueSerialTranslationDialog(item);
            }
        }

        private static bool TryGetArchiveMetadataField(
            string header,
            out ArchiveMetadataField field)
        {
            field = header switch
            {
                "Serial" => ArchiveMetadataField.Serial,
                "Type" => ArchiveMetadataField.Type,
                "Disc" => ArchiveMetadataField.Disc,
                "Region" => ArchiveMetadataField.Region,
                _ => ArchiveMetadataField.None
            };
            return field != ArchiveMetadataField.None;
        }

        private void ClearEditingCapture()
        {
            _editingItem = null;
            _editingPropertyName = null;
            _editingOldValue = null;
            _editingOldTitleWasUserEdited = false;
            _editingArchiveMetadataField = null;
        }

        private void QueueSerialTranslationDialog(GdItem item)
        {
            Dispatcher.BeginInvoke(new Action(async () =>
            {
                if (!_handlingSerialTranslation && item.WasSerialTranslated)
                {
                    await Helper.DependencyManager.ShowSerialTranslationDialog(
                        new[] { item });
                }
            }), System.Windows.Threading.DispatcherPriority.Background);
        }

        private void QueueArchiveSerialTranslationOperation(
            GdItem item,
            ArchiveMetadataFieldState oldState,
            string description)
        {
            Dispatcher.BeginInvoke(new Action(async () =>
            {
                if (!_handlingSerialTranslation && item.WasSerialTranslated)
                {
                    await Helper.DependencyManager.ShowSerialTranslationDialog(
                        new[] { item });
                }

                var operation = new ArchiveMetadataEditOperation(description);
                operation.Add(
                    item,
                    ArchiveMetadataField.Serial,
                    oldState,
                    item.CaptureArchiveMetadataFieldState(
                        ArchiveMetadataField.Serial));
                Manager.UndoManager.RecordChange(operation);
            }), System.Windows.Threading.DispatcherPriority.Background);
        }

        private static void SetEditingControlValue(
            object editingElement,
            string value)
        {
            if (editingElement is ComboBox comboBox)
                comboBox.SelectedItem = value;
            else if (editingElement is DependencyObject dep)
            {
                var innerCombo = FindVisualChild<ComboBox>(dep);
                if (innerCombo != null)
                    innerCombo.SelectedItem = value;
                else
                    SetEditingTextBoxText(editingElement, value ?? "");
            }
            else
                SetEditingTextBoxText(editingElement, value ?? "");
        }

        // Editing elements from text columns are a bare TextBox, template columns may wrap one
        private static void SetEditingTextBoxText(object editingElement, string text)
        {
            if (editingElement is TextBox tb)
                tb.Text = text;
            else if (editingElement is DependencyObject dep)
            {
                var innerTb = FindVisualChild<TextBox>(dep);
                if (innerTb != null)
                    innerTb.Text = text;
            }
        }

        private static bool CanEditRegion(GdItem item)
        {
            return item.FileFormat == FileFormat.Uncompressed
                && item.DiscType == "Game"
                && item.Ip != null
                && RegionPatcher.CanPatch(item.ImageFile);
        }

        private void MainWindow_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            // Undo/redo buttons are disabled while busy, do the same for the shortcuts
            if (IsBusy)
                return;

            if (e.Key == Key.Z && Keyboard.Modifiers == ModifierKeys.Control)
            {
                if (Manager.UndoManager.CanUndo)
                {
                    Manager.UndoManager.Undo();
                    e.Handled = true;
                }
            }
            else if (e.Key == Key.Y && Keyboard.Modifiers == ModifierKeys.Control)
            {
                if (Manager.UndoManager.CanRedo)
                {
                    Manager.UndoManager.Redo();
                    e.Handled = true;
                }
            }
        }

        private async void DataGrid_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.F2 && !(e.OriginalSource is TextBox))
            {
                dg1.CurrentCell = new DataGridCellInfo(dg1.SelectedItem, dg1.Columns[4]);
                dg1.BeginEdit();
            }
            else if (e.Key == Key.Delete && !(e.OriginalSource is TextBox or ComboBox or ComboBoxItem or DataGridCell { IsEditing: true }))
            {
                var grid = (DataGrid)sender;
                List<GdItem> toRemove = new List<GdItem>();
                foreach (GdItem item in grid.SelectedItems)
                {
                    if (item.SdNumber == 1)
                    {
                        if (item.Ip == null)
                        {
                            IsBusy = true;
                            await Manager.LoadIP(item);
                            IsBusy = false;
                        }
                        if (item.Ip.Name != "GDMENU" && item.Ip.Name != "openMenu")//dont let the user exclude GDMENU
                            toRemove.Add(item);
                    }
                    else
                    {
                        toRemove.Add(item);
                    }
                }

                if (toRemove.Count > 0)
                {
                    // Record undo operation with indices before removal
                    var undoOp = new MultiItemRemoveOperation { ItemList = Manager.ItemList };
                    foreach (var item in toRemove)
                    {
                        undoOp.Items.Add((item, Manager.ItemList.IndexOf(item)));
                    }

                    foreach (var item in toRemove)
                        Manager.ItemList.Remove(item);

                    Manager.UndoManager.RecordChange(undoOp);

                    if (IsFilterActive)
                    {
                        var view = System.Windows.Data.CollectionViewSource.GetDefaultView(Manager.ItemList);
                        if (!view.Cast<object>().Any())
                        {
                            MessageBox.Show(this, "Nothing to show for the currently applied filter.", "Information", MessageBoxButton.OK, MessageBoxImage.None);
                            ClearFilterFromGrid();
                        }
                    }
                }

                e.Handled = true;
            }
        }

        private async void ButtonAddGames_Click(object sender, RoutedEventArgs e)
        {
            if (IsFilterActive)
                return;
            using (var dialog = new System.Windows.Forms.OpenFileDialog())
            {
                dialog.Filter = fileFilterList;
                dialog.Multiselect = true;
                dialog.CheckFileExists = true;
                if (dialog.ShowDialog(new Win32Window(this)) == System.Windows.Forms.DialogResult.OK)
                {
                    IsBusy = true;

                    ProgressWindow progressWindow = null;
                    if (dialog.FileNames.Length > 1)
                    {
                        progressWindow = new ProgressWindow();
                        progressWindow.Owner = this;
                        progressWindow.Title = "Adding Disc Images";
                    }

                    AddGamesResult added;
                    try
                    {
                        // Shown on the first report, so it appears after the archive
                        // add-mode dialog and never at all when the user cancels it.
                        var progress = new Progress<string>(msg => Dispatcher.Invoke(() =>
                        {
                            if (progressWindow != null)
                            {
                                if (!progressWindow.IsVisible)
                                    progressWindow.Show();
                                progressWindow.TextContent = msg;
                            }
                        }));

                        added = await Manager.AddGames(dialog.FileNames, progress: progress);
                    }
                    finally
                    {
                        if (progressWindow != null)
                        {
                            progressWindow.AllowClose();
                            progressWindow.Close();
                        }
                    }

                    var (invalid, unsupportedRedumpGdi) = added;

                    if (invalid.Any())
                    {
                        var w = new TextWindow("Ignored folders/files", string.Join(Environment.NewLine + Environment.NewLine, invalid));
                        w.Owner = this;
                        w.ShowDialog();
                    }

                    if (unsupportedRedumpGdi.Any())
                    {
                        MessageBox.Show(this, LegacyRedumpGdiDetector.BuildMessage(unsupportedRedumpGdi),
                            "Information", MessageBoxButton.OK, MessageBoxImage.None);
                    }

                    // Check for serial translations that were applied
                    await ShowSerialTranslationDialogIfNeeded();

                    IsBusy = false;
                }
            }
        }

        private void ButtonRemoveGame_Click(object sender, RoutedEventArgs e)
        {
            if (dg1.SelectedItems.Count == 0)
                return;

            // Collect items and indices before removal for undo
            var undoOp = new MultiItemRemoveOperation { ItemList = Manager.ItemList };
            foreach (GdItem item in dg1.SelectedItems)
            {
                undoOp.Items.Add((item, Manager.ItemList.IndexOf(item)));
            }

            while (dg1.SelectedItems.Count > 0)
                Manager.ItemList.Remove((GdItem)dg1.SelectedItems[0]);

            Manager.UndoManager.RecordChange(undoOp);

            if (IsFilterActive)
            {
                var view = System.Windows.Data.CollectionViewSource.GetDefaultView(Manager.ItemList);
                if (!view.Cast<object>().Any())
                {
                    MessageBox.Show(this, "Nothing to show for the currently applied filter.", "Information", MessageBoxButton.OK, MessageBoxImage.None);
                    ClearFilterFromGrid();
                }
            }
        }

        private void ButtonMoveUp_Click(object sender, RoutedEventArgs e)
        {
            if (IsFilterActive)
                return;
            var selectedItems = dg1.SelectedItems.Cast<GdItem>().ToArray();

            if (!selectedItems.Any())
                return;

            // Don't allow moving menu items
            if (selectedItems.Any(item => item.Ip?.Name == "GDMENU" || item.Ip?.Name == "openMenu"))
                return;

            int moveTo = Manager.ItemList.IndexOf(selectedItems.First()) - 1;

            // Don't allow moving items above the menu (position 0)
            if (moveTo < 1)
                return;

            // Capture order before move for undo
            var oldOrder = new List<GdItem>(Manager.ItemList);

            foreach (var item in selectedItems)
                Manager.ItemList.Remove(item);

            foreach (var item in selectedItems)
                Manager.ItemList.Insert(moveTo++, item);

            Manager.UndoManager.RecordChange(new ListReorderOperation("Move Up")
            {
                ItemList = Manager.ItemList,
                OldOrder = oldOrder,
                NewOrder = new List<GdItem>(Manager.ItemList)
            });

            dg1.SelectedItems.Clear();
            foreach (var item in selectedItems)
                dg1.SelectedItems.Add(item);
        }

        private void ButtonMoveDown_Click(object sender, RoutedEventArgs e)
        {
            if (IsFilterActive)
                return;
            var selectedItems = dg1.SelectedItems.Cast<GdItem>().ToArray();

            if (!selectedItems.Any())
                return;

            // Don't allow moving menu items
            if (selectedItems.Any(item => item.Ip?.Name == "GDMENU" || item.Ip?.Name == "openMenu"))
                return;

            int moveTo = Manager.ItemList.IndexOf(selectedItems.Last()) - selectedItems.Length + 2;

            if (moveTo > Manager.ItemList.Count - selectedItems.Length)
                return;

            // Capture order before move for undo
            var oldOrder = new List<GdItem>(Manager.ItemList);

            foreach (var item in selectedItems)
                Manager.ItemList.Remove(item);

            foreach (var item in selectedItems)
                Manager.ItemList.Insert(moveTo++, item);

            Manager.UndoManager.RecordChange(new ListReorderOperation("Move Down")
            {
                ItemList = Manager.ItemList,
                OldOrder = oldOrder,
                NewOrder = new List<GdItem>(Manager.ItemList)
            });

            dg1.SelectedItems.Clear();
            foreach (var item in selectedItems)
                dg1.SelectedItems.Add(item);
        }

        private void FilterTextBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                ButtonSearch_Click(sender, e);
            }
        }

        private async void ButtonSearch_Click(object sender, RoutedEventArgs e)
        {
            if (Manager.ItemList.Count == 0 || string.IsNullOrWhiteSpace(Filter))
                return;

            try
            {
                IsBusy = true;
                await Manager.LoadIpAll();
                IsBusy = false;
            }
            catch (ProgressWindowClosedException)
            {

            }

            if (dg1.SelectedIndex == -1 || !searchInGrid(dg1.SelectedIndex))
            {
                if (!searchInGrid(0))
                    MessageBox.Show(this, "No matches found.", "Information", MessageBoxButton.OK, MessageBoxImage.None);
            }
        }

        private bool searchInGrid(int start)
        {
            var visibleItems = System.Windows.Data.CollectionViewSource.GetDefaultView(Manager.ItemList).Cast<GdItem>().ToList();

            for (int i = start; i < visibleItems.Count; i++)
            {
                var item = visibleItems[i];
                if (dg1.SelectedItem != item && Manager.SearchInItem(item, Filter))
                {
                    dg1.SelectedItem = item;
                    dg1.ScrollIntoView(item);
                    return true;
                }
            }
            return false;
        }

        private bool FilterInItem(GdItem item, string text)
        {
            if (item.Name?.IndexOf(text, 0, StringComparison.InvariantCultureIgnoreCase) >= 0)
                return true;
            if (item.ProductNumber?.IndexOf(text, 0, StringComparison.InvariantCultureIgnoreCase) >= 0)
                return true;
            return false;
        }

        private void UpdateSearchMatches()
        {
            var text = _Filter?.Trim() ?? string.Empty;
            foreach (var item in Manager.ItemList)
                item.IsMatch = text.Length > 0 && FilterInItem(item, text);
        }

        private void ApplyFilterToGrid(string filterText)
        {
            _activeFilterText = filterText;
            Filter = filterText;
            IsFilterActive = true;

            var view = System.Windows.Data.CollectionViewSource.GetDefaultView(Manager.ItemList);
            view.Filter = obj => obj is GdItem item && FilterInItem(item, filterText);
        }

        private void ClearFilterFromGrid()
        {
            var view = System.Windows.Data.CollectionViewSource.GetDefaultView(Manager.ItemList);
            view.Filter = null;

            _activeFilterText = null;
            Filter = null;
            IsFilterActive = false;
        }

        private async void ButtonFilter_Click(object sender, RoutedEventArgs e)
        {
            if (Manager.ItemList.Count == 0 || string.IsNullOrWhiteSpace(Filter))
                return;

            var filterText = Filter;

            try
            {
                IsBusy = true;
                await Manager.LoadIpAll();
                IsBusy = false;
            }
            catch (ProgressWindowClosedException) { }

            bool hasMatches = Manager.ItemList.Any(item => FilterInItem(item, filterText));
            if (!hasMatches)
            {
                MessageBox.Show(this, "No matches found.", "Information", MessageBoxButton.OK, MessageBoxImage.None);
                return;
            }

            ApplyFilterToGrid(filterText);

            Manager.UndoManager.RecordChange(new FilterApplyOperation
            {
                FilterText = filterText,
                ApplyFilter = text => ApplyFilterToGrid(text),
                ClearFilter = () => ClearFilterFromGrid()
            });
        }

        private void ButtonFilterReset_Click(object sender, RoutedEventArgs e)
        {
            if (!IsFilterActive)
                return;
            ClearFilterFromGrid();
        }

        private void FolderComboBox_GotFocus(object sender, RoutedEventArgs e)
        {
            // Refresh known folders list to include any newly typed values
            Manager.InitializeKnownFolders();

            // Store the original folder value
            if (sender is ComboBox comboBox && comboBox.DataContext is GdItem item)
            {
                _originalFolderValue = item.Folder;
            }
        }

        private void FolderComboBox_PreviewLostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            // Grab the raw text before the LostFocus binding strips non-ASCII via CleanFolderPath.
            if (sender is ComboBox comboBox)
            {
                _rawFolderText = comboBox.Text;
            }
        }

        private void FolderComboBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && sender is ComboBox comboBox && comboBox.DataContext is GdItem item)
            {
                // Validate printable ASCII
                if (!string.IsNullOrWhiteSpace(comboBox.Text) && !Helper.IsValidPrintableAscii(comboBox.Text))
                {
                    MessageBox.Show(this,
                        "Only printable ASCII characters (letters, numbers, and standard symbols) are supported by openMenu.",
                        "Information", MessageBoxButton.OK, MessageBoxImage.None);
                    comboBox.Text = _originalFolderValue ?? string.Empty;
                    e.Handled = true;
                    return;
                }

                // If user presses Enter on empty text, clear the folder value
                if (string.IsNullOrWhiteSpace(comboBox.Text))
                {
                    item.Folder = string.Empty;
                    _originalFolderValue = null;
                    dg1.Focus();
                    e.Handled = true;
                }
            }
        }

        private void FolderComboBox_LostFocus(object sender, RoutedEventArgs e)
        {
            if (sender is ComboBox comboBox && comboBox.DataContext is GdItem item)
            {
                // comboBox.Text is already ASCII-stripped by now, so use the raw text captured earlier
                var textBeforeBinding = _rawFolderText ?? comboBox.Text;
                _rawFolderText = null;

                // If empty, restore original
                if (string.IsNullOrWhiteSpace(textBeforeBinding) && !string.IsNullOrWhiteSpace(_originalFolderValue))
                {
                    item.Folder = _originalFolderValue;
                    _originalFolderValue = null;
                    return;
                }

                // Validate printable ASCII against the raw text
                if (!Helper.IsValidPrintableAscii(textBeforeBinding))
                {
                    MessageBox.Show(this,
                        "Only printable ASCII characters (letters, numbers, and standard symbols) are supported by openMenu.",
                        "Information", MessageBoxButton.OK, MessageBoxImage.None);
                    item.Folder = _originalFolderValue ?? string.Empty;
                    comboBox.Text = _originalFolderValue ?? string.Empty;
                    _originalFolderValue = null;
                    return;
                }

                // Check if new folder value conflicts with an alt folder on this item
                var newFolder = GdItem.CleanFolderPath(comboBox.Text) ?? string.Empty;
                if (!string.IsNullOrEmpty(newFolder) && item.AlternativeFolders.Contains(newFolder))
                {
                    MessageBox.Show(this, "This folder path is already assigned to this disc image as an additional folder path.",
                        "Information", MessageBoxButton.OK, MessageBoxImage.None);
                    item.Folder = _originalFolderValue ?? string.Empty;
                    comboBox.Text = _originalFolderValue ?? string.Empty;
                }

                _originalFolderValue = null;
            }
        }

        // Depth-first, so the nearest match in tree order wins.
        private static T FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
        {
            if (parent == null) return null;

            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is T found)
                    return found;

                var result = FindVisualChild<T>(child);
                if (result != null)
                    return result;
            }
            return null;
        }

    }
}
