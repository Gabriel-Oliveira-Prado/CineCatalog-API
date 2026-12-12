using System.Buffers.Binary;
using System.IO.Compression;
using CineCatalog_API.Application.Exceptions;

namespace CineCatalog_API.Application.Services;

// Aceita apenas pixels RGB em tamanho fixo. O original, EXIF e conteúdo anexado nunca chegam ao banco.
internal static class AvatarPng
{
    private const int Size = 192;
    public static byte[] Encode(byte[] rgb, int width=Size, int height=Size)
    {
        int stride = width * 3;
        if (rgb.Length != height * stride) throw new BadRequestException($"Imagem inválida: esperado um recorte RGB de {width} × {height}.");
        using var png = new MemoryStream();
        png.Write(new byte[] {137,80,78,71,13,10,26,10});
        Span<byte> header = stackalloc byte[13];
        header.Clear();
        BinaryPrimitives.WriteInt32BigEndian(header,width);
        BinaryPrimitives.WriteInt32BigEndian(header[4..],height);
        header[8] = 8; header[9] = 2; // RGB, oito bits por canal
        Chunk(png,"IHDR"u8,header);
        using var compressed = new MemoryStream();
        using (var deflate = new ZLibStream(compressed,CompressionLevel.Fastest,true))
        {
            for (int y = 0; y < height; y++)
            {
                deflate.WriteByte(0); // Filtro PNG "None": RGB na ordem original da linha.
                deflate.Write(rgb,y*stride,stride);
            }
        }
        Chunk(png,"IDAT"u8,compressed.ToArray());
        Chunk(png,"IEND"u8,[]);
        return png.ToArray();
    }

    private static void Chunk(Stream output, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        Span<byte> word = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(word,data.Length);
        output.Write(word); output.Write(type); output.Write(data);
        var crc = Update(Update(uint.MaxValue,type),data);
        BinaryPrimitives.WriteUInt32BigEndian(word,~crc); output.Write(word);
    }

    private static uint Update(uint crc, ReadOnlySpan<byte> bytes)
    {
        foreach(var b in bytes)
        {
            crc ^= b;
            for(int i=0;i<8;i++) crc=(crc & 1)==0 ? crc>>1 : (crc>>1)^0xedb88320u;
        }
        return crc;
    }
}
