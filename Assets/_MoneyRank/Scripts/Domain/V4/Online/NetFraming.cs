using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace MoneyRank.Domain.V4.Online
{
    /// <summary>
    /// Compresses a message and splits it into small ordered chunks, so a long match snapshot fits any reliable transport.
    /// Chunk layout: [last: 1 byte][data]. The transport must deliver in order (reliable sequenced).
    /// </summary>
    public static class NetFraming
    {
        public const int ChunkSize = 1000;
        public const int MaxMessageBytes = 4 * 1024 * 1024;

        public static List<byte[]> Pack(string payload)
        {
            byte[] packed;
            using (var buffer = new MemoryStream())
            {
                using (var zip = new GZipStream(buffer, CompressionMode.Compress, true))
                {
                    var raw = Encoding.UTF8.GetBytes(payload);
                    zip.Write(raw, 0, raw.Length);
                }
                packed = buffer.ToArray();
            }
            var chunks = new List<byte[]>();
            for (var offset = 0; offset < packed.Length; offset += ChunkSize)
            {
                var length = Math.Min(ChunkSize, packed.Length - offset);
                var chunk = new byte[length + 1];
                chunk[0] = (byte)(offset + length >= packed.Length ? 1 : 0);
                Buffer.BlockCopy(packed, offset, chunk, 1, length);
                chunks.Add(chunk);
            }
            return chunks;
        }

        /// <summary>One per sender. Returns the message when its last chunk arrives; null otherwise or on invalid input.</summary>
        public sealed class Assembler
        {
            private MemoryStream _buffer = new MemoryStream();

            public string Push(byte[] chunk)
            {
                if (chunk == null || chunk.Length < 2 || _buffer.Length + chunk.Length > MaxMessageBytes) { Reset(); return null; }
                _buffer.Write(chunk, 1, chunk.Length - 1);
                if (chunk[0] == 0) return null;
                try
                {
                    _buffer.Position = 0;
                    using (var zip = new GZipStream(_buffer, CompressionMode.Decompress, true))
                    using (var output = new MemoryStream())
                    {
                        var block = new byte[8192];
                        int read;
                        while ((read = zip.Read(block, 0, block.Length)) > 0)
                        {
                            // Guards against a tiny packet that expands without limit.
                            if (output.Length + read > MaxMessageBytes) return null;
                            output.Write(block, 0, read);
                        }
                        return Encoding.UTF8.GetString(output.ToArray());
                    }
                }
                catch (InvalidDataException) { return null; }
                catch (IOException) { return null; }
                finally { Reset(); }
            }

            private void Reset() => _buffer = new MemoryStream();
        }
    }
}
