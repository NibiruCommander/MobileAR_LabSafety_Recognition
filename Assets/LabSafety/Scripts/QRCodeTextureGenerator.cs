using System;
using UnityEngine;
using ZXing;
using ZXing.QrCode;
using ZXing.QrCode.Internal;

public static class QRCodeTextureGenerator
{
    public const int DefaultTextureSize = 512;

    public static Texture2D Generate(string payload, int textureSize = DefaultTextureSize)
    {
        if (string.IsNullOrWhiteSpace(payload))
        {
            throw new ArgumentException("A QR code payload is required.", nameof(payload));
        }

        int size = Mathf.Clamp(textureSize, 128, 1024);
        BarcodeWriterPixelData writer = new BarcodeWriterPixelData
        {
            Format = BarcodeFormat.QR_CODE,
            Options = new QrCodeEncodingOptions
            {
                Width = size,
                Height = size,
                Margin = 3,
                CharacterSet = "UTF-8",
                ErrorCorrection = ErrorCorrectionLevel.M
            }
        };

        ZXing.Rendering.PixelData pixelData = writer.Write(payload);
        byte[] pixels = FlipRows(pixelData.Pixels, pixelData.Width, pixelData.Height);
        Texture2D texture = new Texture2D(pixelData.Width, pixelData.Height, TextureFormat.RGBA32, false)
        {
            name = "CertificateQRCode",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            anisoLevel = 0
        };
        texture.LoadRawTextureData(pixels);
        texture.Apply(false, false);
        return texture;
    }

    private static byte[] FlipRows(byte[] source, int width, int height)
    {
        const int bytesPerPixel = 4;
        int rowLength = width * bytesPerPixel;
        byte[] flipped = new byte[source.Length];
        for (int row = 0; row < height; row++)
        {
            Buffer.BlockCopy(source, row * rowLength, flipped, (height - 1 - row) * rowLength, rowLength);
        }

        return flipped;
    }
}
