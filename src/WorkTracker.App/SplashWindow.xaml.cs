using System.Windows;
using System.Windows.Media.Imaging;

namespace WorkTracker.App;

public partial class SplashWindow : Window
{
    public SplashWindow()
    {
        InitializeComponent();
        LoadHighResLogo();
    }

    private void LoadHighResLogo()
    {
        try
        {
            var decoder = BitmapDecoder.Create(
                new Uri("pack://application:,,,/Assets/app.ico"),
                BitmapCreateOptions.PreservePixelFormat,
                BitmapCacheOption.OnLoad);
            var bestFrame = decoder.Frames
                .OrderByDescending(f => f.PixelWidth)
                .FirstOrDefault();
            if (bestFrame is not null)
            {
                LogoImage.Source = bestFrame;
            }
        }
        catch
        {
            // Fallback silently if icon cannot be decoded
        }
    }
}
