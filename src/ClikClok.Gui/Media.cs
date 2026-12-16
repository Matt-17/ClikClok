using Windows.Graphics.Imaging;
using Windows.Storage;
using Windows.Storage.FileProperties;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Storage.Streams;

namespace ClikClok.Gui;

/// <summary>Video thumbnail and length from Windows, and images in formats GDI+ cannot read (TikTok avatars are WebP).</summary>
static class Media
{
    public sealed record VideoInfo(Image? Thumbnail, TimeSpan? Duration);

    public static async Task<VideoInfo> ReadVideo(string path)
    {
        var file = await StorageFile.GetFileFromPathAsync(path);
        TimeSpan? duration = null;
        try
        {
            var properties = await file.Properties.GetVideoPropertiesAsync();
            if (properties.Duration > TimeSpan.Zero)
                duration = properties.Duration;
        }
        catch (Exception)
        {
            // No length known: TikTok checks it after the upload.
        }

        Image? thumbnail = null;
        try
        {
            using var thumb = await file.GetThumbnailAsync(ThumbnailMode.SingleItem, 480, ThumbnailOptions.ResizeThumbnail);
            if (thumb is not null && thumb.Type == ThumbnailType.Image)
                thumbnail = await ToImage(thumb);
        }
        catch (Exception)
        {
            // Shown without a picture.
        }
        return new VideoInfo(thumbnail, duration);
    }

    /// <summary>Downloads an image; null when it cannot be loaded or decoded.</summary>
    public static async Task<Image?> Download(HttpClient http, string url)
    {
        try
        {
            var bytes = await http.GetByteArrayAsync(url);
            using var stream = new InMemoryRandomAccessStream();
            await stream.WriteAsync(bytes.AsBuffer());
            stream.Seek(0);
            return await ToImage(stream);
        }
        catch (Exception)
        {
            return null;
        }
    }

    static async Task<Image> ToImage(IRandomAccessStream source)
    {
        var decoder = await BitmapDecoder.CreateAsync(source);
        using var bitmap = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied);
        using var png = new InMemoryRandomAccessStream();
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, png);
        encoder.SetSoftwareBitmap(bitmap);
        await encoder.FlushAsync();
        png.Seek(0);
        var memory = new MemoryStream();
        await png.AsStreamForRead().CopyToAsync(memory);
        memory.Position = 0;
        return Image.FromStream(memory);
    }
}
