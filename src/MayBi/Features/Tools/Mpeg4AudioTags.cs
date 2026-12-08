using System;
using System.Buffers.Binary;
using System.IO;
using System.Text;

namespace MayBi;

internal static class Mpeg4AudioTags
{
    private const uint Moov = 0x6D6F6F76, Udta = 0x75647461, Meta = 0x6D657461, Ilst = 0x696C7374, Data = 0x64617461;
    private const uint Title = 0xA96E616D, Artist = 0xA9415254, Album = 0xA9616C62;
    private const int MaximumTagBytes = 4096;
    private readonly record struct Atom(long Payload, long End);

    internal static (string Title, string Artist, string Album) Read(Stream stream)
    {
        if (Find(stream, 0, stream.Length, Moov) is not Atom movie) return ("", "", "");
        var user = Find(stream, movie.Payload, movie.End, Udta);
        var meta = user is Atom udta ? Find(stream, udta.Payload, udta.End, Meta) : null;
        meta ??= Find(stream, movie.Payload, movie.End, Meta);
        if (meta is not Atom metadata || metadata.End - metadata.Payload < 4 ||
            Find(stream, metadata.Payload + 4, metadata.End, Ilst) is not Atom items) return ("", "", "");
        return (ReadText(stream, items, Title), ReadText(stream, items, Artist), ReadText(stream, items, Album));
    }

    private static Atom? Find(Stream stream, long offset, long end, uint type)
    {
        Span<byte> header = stackalloc byte[8];
        for (int examined = 0; examined < 4096 && end - offset >= 8; examined++)
        {
            stream.Position = offset;
            stream.ReadExactly(header);
            ulong size = BinaryPrimitives.ReadUInt32BigEndian(header);
            uint atomType = BinaryPrimitives.ReadUInt32BigEndian(header[4..]);
            int headerSize = 8;
            if (size == 0) size = (ulong)(end - offset);
            else if (size == 1)
            {
                if (end - offset < 16) return null;
                stream.ReadExactly(header);
                size = BinaryPrimitives.ReadUInt64BigEndian(header);
                headerSize = 16;
            }
            if (size < (ulong)headerSize || size > (ulong)(end - offset)) return null;
            long next = offset + (long)size;
            if (atomType == type) return new Atom(offset + headerSize, next);
            offset = next;
        }
        return null;
    }

    private static string ReadText(Stream stream, Atom items, uint type)
    {
        if (Find(stream, items.Payload, items.End, type) is not Atom tag ||
            Find(stream, tag.Payload, tag.End, Data) is not Atom data) return "";
        long size = data.End - data.Payload - 8;
        if (size <= 0 || size > MaximumTagBytes) return "";
        Span<byte> prefix = stackalloc byte[8];
        stream.Position = data.Payload;
        stream.ReadExactly(prefix);
        Encoding? encoding = BinaryPrimitives.ReadUInt32BigEndian(prefix) switch
        {
            1 => Encoding.UTF8,
            2 => Encoding.BigEndianUnicode,
            _ => null
        };
        if (encoding == null) return "";
        Span<byte> value = stackalloc byte[(int)size];
        stream.ReadExactly(value);
        return encoding.GetString(value).TrimEnd('\0').Trim();
    }
}
