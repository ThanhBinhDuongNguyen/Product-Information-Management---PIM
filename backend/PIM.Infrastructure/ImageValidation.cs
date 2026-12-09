using SkiaSharp;

namespace PIM.Infrastructure;

public static class ImageValidation
{
    public static string? MimeType(byte[] bytes)
    {
        if (bytes.Length is 0 or > 5_000_000) return null;
        using var data = SKData.CreateCopy(bytes);
        using var codec = SKCodec.Create(data);
        if (codec is null || codec.Info.Width <= 0 || codec.Info.Height <= 0 || (long)codec.Info.Width * codec.Info.Height > 16_000_000) return null;
        var mime = codec.EncodedFormat switch {
            SKEncodedImageFormat.Png => "image/png",
            SKEncodedImageFormat.Jpeg => "image/jpeg",
            SKEncodedImageFormat.Webp => "image/webp",
            _ => null
        };
        if (mime is null) return null;
        var info = new SKImageInfo(codec.Info.Width, codec.Info.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        return codec.GetPixels(info, out var pixels) == SKCodecResult.Success && pixels.Length > 0 ? mime : null;
    }

    public static bool IsValid(byte[] bytes) => MimeType(bytes) is not null;
}

