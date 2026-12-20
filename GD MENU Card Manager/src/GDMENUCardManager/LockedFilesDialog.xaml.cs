using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace GDMENUCardManager
{
    public partial class LockedFilesDialog : Window
    {
        public class LockedFileInfo
        {
            public string Path { get; set; }
            public string Error { get; set; }
        }

        public LockedFilesDialog(Dictionary<string, string> lockedFiles)
        {
            InitializeComponent();

            var items = lockedFiles.Select(kvp => new LockedFileInfo
            {
                Path = kvp.Key,
                Error = kvp.Value
            }).ToList();

            FileListBox.ItemsSource = items;
        }

        // Shown when a card's database cannot be read at load. The second button quits the app.
        public LockedFilesDialog(string databasePath, string error)
            : this(new Dictionary<string, string> { [databasePath] = error })
        {
            HeaderRun.Text = "The DISCDB.JSON database on this SD card is in use by another program and cannot be read.";
            AdviceRun.Text = "Please close any programs that may be using it and click Retry.";
            CancelButton.Content = "Quit";
            CancelButton.ToolTip = "Quit GD MENU Card Manager";
        }

        private void RetryButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = true;
            Close();
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
