using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using BuhoRemoteDesk.Core.Interfaces;
using BuhoRemoteDesk.Core.Models;

namespace BuhoRemoteDesk.Infrastructure.RemoteControl;

/// <summary>
/// Captura el monitor principal mediante GDI+ y lo comprime en JPEG para streaming remoto.
/// </summary>
public sealed class GdiScreenCaptureService : IScreenCaptureService
{
    private static readonly ImageCodecInfo? JpegCodec = ImageCodecInfo
        .GetImageEncoders()
        .FirstOrDefault(c => c.FormatID == ImageFormat.Jpeg.Guid);

    public (int Width, int Height) GetPrimaryScreenSize()
    {
        var bounds = Screen.PrimaryScreen?.Bounds ?? new Rectangle(0, 0, 1920, 1080);
        return (bounds.Width, bounds.Height);
    }

    public RemoteFrame CapturePrimaryScreen(int jpegQuality = 65)
    {
        var bounds = Screen.PrimaryScreen?.Bounds ?? new Rectangle(0, 0, 1920, 1080);
        int quality = Math.Clamp(jpegQuality, 15, 95);

        using var bitmap = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format24bppRgb);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size, CopyPixelOperation.SourceCopy);
        }

        using var ms = new MemoryStream();
        if (JpegCodec is not null)
        {
            using var encoderParams = new EncoderParameters(1);
            encoderParams.Param[0] = new EncoderParameter(Encoder.Quality, (long)quality);
            bitmap.Save(ms, JpegCodec, encoderParams);
        }
        else
        {
            bitmap.Save(ms, ImageFormat.Jpeg);
        }

        return new RemoteFrame
        {
            Width = bounds.Width,
            Height = bounds.Height,
            JpegBytes = ms.ToArray(),
            TimestampUnixMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
        };
    }
}
