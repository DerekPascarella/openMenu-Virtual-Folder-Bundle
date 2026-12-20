using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using System;
using System.Collections.Generic;
using System.Linq;

namespace GDMENUCardManager
{
    public partial class LockedFilesDialog : Window
    {
        public class LockedFileInfo
        {
            public string Path { get; set; }
            public string Error { get; set; }
        }

        public bool Result { get; private set; }

        public LockedFilesDialog()
        {
            InitializeComponent();
        }

        public LockedFilesDialog(Dictionary<string, string> lockedFiles) : this()
        {
            var items = lockedFiles.Select(kvp => new LockedFileInfo
            {
                Path = kvp.Key,
                Error = kvp.Value
            }).ToList();

            var listBox = this.FindControl<ListBox>("FileListBox");
            if (listBox != null)
                listBox.ItemsSource = items;
        }

        // Shown when a card's database cannot be read at load. The second button quits the app.
        public LockedFilesDialog(string databasePath, string error)
            : this(new Dictionary<string, string> { [databasePath] = error })
        {
            this.FindControl<TextBlock>("HeaderText").Text = "The DISCDB.JSON database on this SD card is in use by another program and cannot be read.";
            this.FindControl<TextBlock>("AdviceText").Text = "Please close any programs that may be using it and click Retry.";
            var quitButton = this.FindControl<Button>("CancelButton");
            quitButton.Content = "Quit";
            ToolTip.SetTip(quitButton, "Quit GD MENU Card Manager");
        }

        private void InitializeComponent()
        {
            AvaloniaXamlLoader.Load(this);
        }

        protected override void OnOpened(EventArgs e)
        {
            base.OnOpened(e);
            this.FindControl<Button>("RetryButton")?.Focus(NavigationMethod.Tab);
        }

        private void RetryButton_Click(object sender, RoutedEventArgs e)
        {
            Result = true;
            Close();
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            Result = false;
            Close();
        }
    }
}
