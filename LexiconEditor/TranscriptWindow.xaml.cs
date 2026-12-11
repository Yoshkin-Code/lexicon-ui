using System.Windows;

namespace LexiconUI;

public partial class TranscriptWindow : Window
{
    public TranscriptWindow()
    {
        InitializeComponent();
        ContentRendered += (_, _) => Transcript.Focus();
    }

    private void ConfirmClick(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(Transcript.Text))
            Transcript.Focus();
        else
            DialogResult = true;
    }
}
