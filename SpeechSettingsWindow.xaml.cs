using System.Windows;
using System.Windows.Input;

namespace PaDonsToDoList;

public partial class SpeechSettingsWindow : Window
{
    private readonly Speech preview = new();
    public string? VoiceId => (VoicePicker.SelectedItem as SapiVoiceOption)?.Id;
    public int Rate => (int)RateSlider.Value;
    public int Volume => (int)VolumeSlider.Value;
    public bool ReadSpellingMenu => ReadMenuCheck.IsChecked == true;

    public SpeechSettingsWindow(string? voiceId, int rate, int volume, bool readSpellingMenu)
    {
        InitializeComponent();
        RateSlider.Value = Math.Clamp(rate, -10, 10);
        VolumeSlider.Value = Math.Clamp(volume, 0, 100);
        ReadMenuCheck.IsChecked = readSpellingMenu;
        try
        {
            var voices = preview.GetVoices();
            VoicePicker.ItemsSource = voices;
            VoicePicker.SelectedIndex = Math.Max(0, voices.ToList().FindIndex(v =>
                string.Equals(v.Id, voiceId, StringComparison.OrdinalIgnoreCase)));
            if (voiceId is not null && VoicePicker.SelectedIndex == 0)
            {
                VoiceNotice.Text = "The previously selected voice is unavailable. Using the Windows default.";
                VoiceNotice.Visibility = Visibility.Visible;
            }
        }
        catch (Exception ex)
        {
            // Retain a selected token instead of silently replacing it on confirmation.
            VoicePicker.ItemsSource = new[] { new SapiVoiceOption(voiceId, "Current voice (unavailable)") };
            VoicePicker.SelectedIndex = 0;
            VoiceNotice.Text = "Could not list Windows SAPI voices: " + ex.Message;
            VoiceNotice.Visibility = Visibility.Visible;
        }
        Loaded += (_, _) => RateSlider.Focus();
        Closed += (_, _) => preview.Dispose();
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.F8) { StopPreview(); e.Handled = true; }
        };
    }

    private void Preview_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            preview.Configure(VoiceId, Rate, Volume);
            preview.Read("This is the speaking voice for Pa Don's to do list. You can adjust the rate and volume until it sounds right.");
            PreviewStatus.Text = "Playing voice preview.";
        }
        catch (Exception ex) { PreviewStatus.Text = "Speech unavailable: " + ex.Message; }
    }

    private void StopPreview()
    {
        try { preview.Stop(); PreviewStatus.Text = ""; }
        catch (Exception ex) { PreviewStatus.Text = "Speech unavailable: " + ex.Message; }
    }
    private void Stop_Click(object sender, RoutedEventArgs e) => StopPreview();
    private void Reset_Click(object sender, RoutedEventArgs e)
    {
        StopPreview();
        VoicePicker.SelectedIndex = 0;
        RateSlider.Value = 4;
        VolumeSlider.Value = 100;
        ReadMenuCheck.IsChecked = true;
    }
    private void OK_Click(object sender, RoutedEventArgs e)
    {
        StopPreview();
        DialogResult = true;
    }
}
