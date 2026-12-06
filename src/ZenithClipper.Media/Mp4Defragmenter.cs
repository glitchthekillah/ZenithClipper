using System.Buffers.Binary;
using System.Text;

namespace ZenithClipper.Media;

/// <summary>Rewrites a fragmented replay export as a conventional MP4: moov first, complete sample tables,
/// one mdat. Several editors (VEGAS Pro among them) refuse fragmented MP4. Sample payloads are copied unchanged,
/// so this is a lossless remux of the exact streams the writer produced.</summary>
public static class Mp4Defragmenter
{

    sealed class Track
    {
        public uint Id, Timescale;
        public bool Video;
        public int Width, Height;
        public long EditMediaTime = -1, FirstDecodeTime = -1, TotalDuration;
        public byte[] Hdlr = [], MediaHeader = [], Dinf = [], Stsd = [];
        public readonly List<uint> Sizes = [], Durations = [];
        public readonly List<uint> Keys = []; // 1-based sync sample numbers
        public readonly List<(long Source, int Count, long Bytes)> Chunks = [];
        public long[] Placed = [];
    }

    public static void Convert(string fragmentedPath, string outputPath, CancellationToken token = default)
    {
        var tracks = new List<Track>();
        using var input = new FileStream(fragmentedPath, FileMode.Open, FileAccess.Read, FileShare.Read, 65536);
        long position = 0, length = input.Length;
        Span<byte> header = stackalloc byte[16];
        while (position + 8 <= length)
        {
            token.ThrowIfCancellationRequested();
            input.Position = position; input.ReadExactly(header[..8]);
            long size = BinaryPrimitives.ReadUInt32BigEndian(header);
            string type = Encoding.ASCII.GetString(header[4..8]);
            int headerSize = 8;
            if (size == 1) { input.ReadExactly(header[8..16]); size = checked((long)BinaryPrimitives.ReadUInt64BigEndian(header[8..])); headerSize = 16; }
            else if (size == 0) size = length - position;
            if (size < headerSize || position + size > length) throw new InvalidDataException("Malformed MP4 box.");
            if (type is "moov" or "moof")
            {
                if (size > 64 * 1024 * 1024) throw new InvalidDataException("MP4 metadata box is too large.");
                var box = new byte[size]; input.Position = position; input.ReadExactly(box);
                if (type == "moov") ReadMovie(box, tracks); else ReadFragment(box, position, tracks);
            }
            position += size;
        }
        tracks.RemoveAll(t => t.Sizes.Count == 0);
        var video = tracks.FirstOrDefault(t => t.Video) ?? throw new InvalidDataException("The replay export has no video samples.");

        // Lay chunks out in their original interleaved order so playback reads sequentially.
        var order = tracks.SelectMany(t => t.Chunks.Select((c, i) => (Track: t, Index: i, c.Source, c.Bytes))).OrderBy(c => c.Source).ToList();
        foreach (var t in tracks) t.Placed = new long[t.Chunks.Count];
        long payload = order.Sum(c => c.Bytes);
        bool wide = payload + 16 > uint.MaxValue;
        byte[] ftyp = Box("ftyp", b => { b.Bytes("isom"u8); b.U32(512); b.Bytes("isomiso2avc1mp41"u8); });
        int moovLength = BuildMovie(tracks, video, wide).Length; // offsets are fixed width, so the size is final
        long cursor = ftyp.Length + moovLength + (wide ? 16 : 8);
        foreach (var c in order) { c.Track.Placed[c.Index] = cursor; cursor += c.Bytes; }
        byte[] moov = BuildMovie(tracks, video, wide);

        bool created = false;
        try
        {
            using var output = new FileStream(outputPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1 << 20);
            created = true;
            output.Write(ftyp); output.Write(moov);
            if (wide) { WriteU32(output, 1); output.Write("mdat"u8); WriteU64(output, (ulong)(payload + 16)); }
            else { WriteU32(output, (uint)(payload + 8)); output.Write("mdat"u8); }
            byte[] buffer = new byte[1 << 20];
            foreach (var c in order)
            {
                input.Position = c.Source;
                for (long left = c.Bytes; left > 0;)
                {
                    token.ThrowIfCancellationRequested();
                    int read = input.Read(buffer, 0, (int)Math.Min(buffer.Length, left));
                    if (read == 0) throw new EndOfStreamException("Fragment payload is truncated.");
                    output.Write(buffer, 0, read); left -= read;
                }
            }
            output.Flush(true);
        }
        catch { if (created) File.Delete(outputPath); throw; }
    }

    static void ReadMovie(byte[] d, List<Track> tracks)
    {
        foreach (var trak in Children(d, 8, d.Length).Where(c => c.Type == "trak"))
        {
            var t = new Track();
            var tkhd = Child(d, trak.Body, trak.End, "tkhd");
            if (d[tkhd.Body] != 0) throw new NotSupportedException("Unexpected track header version.");
            t.Id = U32(d, tkhd.Body + 12);
            t.Width = (int)(U32(d, tkhd.End - 8) >> 16); t.Height = (int)(U32(d, tkhd.End - 4) >> 16);
            var edts = Children(d, trak.Body, trak.End).FirstOrDefault(c => c.Type == "edts");
            if (edts.Type == "edts")
            {
                var elst = Child(d, edts.Body, edts.End, "elst");
                if (d[elst.Body] != 0) throw new NotSupportedException("Unexpected edit list version.");
                if (U32(d, elst.Body + 4) > 0) t.EditMediaTime = BinaryPrimitives.ReadInt32BigEndian(d.AsSpan(elst.Body + 12));
            }
            var mdia = Child(d, trak.Body, trak.End, "mdia");
            var mdhd = Child(d, mdia.Body, mdia.End, "mdhd");
            if (d[mdhd.Body] != 0) throw new NotSupportedException("Unexpected media header version.");
            t.Timescale = U32(d, mdhd.Body + 12);
            var hdlr = Child(d, mdia.Body, mdia.End, "hdlr");
            t.Hdlr = d[hdlr.Box..hdlr.End];
            t.Video = Encoding.ASCII.GetString(d, hdlr.Body + 8, 4) == "vide";
            var minf = Child(d, mdia.Body, mdia.End, "minf");
            var mediaHeader = Child(d, minf.Body, minf.End, t.Video ? "vmhd" : "smhd"); t.MediaHeader = d[mediaHeader.Box..mediaHeader.End];
            var dinf = Child(d, minf.Body, minf.End, "dinf"); t.Dinf = d[dinf.Box..dinf.End];
            var stbl = Child(d, minf.Body, minf.End, "stbl");
            var stsd = Child(d, stbl.Body, stbl.End, "stsd"); t.Stsd = d[stsd.Box..stsd.End];
            if (t.Timescale == 0) throw new InvalidDataException("Track has no timescale.");
            tracks.Add(t);
        }
    }

    static void ReadFragment(byte[] d, long moof, List<Track> tracks)
    {
        foreach (var traf in Children(d, 8, d.Length).Where(c => c.Type == "traf"))
        {
            var tfhd = Child(d, traf.Body, traf.End, "tfhd");
            if ((U32(d, tfhd.Body) & 0xFFFFFF) != 0x020000) throw new NotSupportedException("Unexpected track fragment header.");
            uint id = U32(d, tfhd.Body + 4);
            var t = tracks.FirstOrDefault(x => x.Id == id) ?? throw new InvalidDataException("Fragment references an unknown track.");
            var tfdt = Child(d, traf.Body, traf.End, "tfdt");
            long decode = d[tfdt.Body] == 1 ? checked((long)BinaryPrimitives.ReadUInt64BigEndian(d.AsSpan(tfdt.Body + 4))) : U32(d, tfdt.Body + 4);
            var trun = Child(d, traf.Body, traf.End, "trun");
            if ((U32(d, trun.Body) & 0xFFFFFF) != 0x000701) throw new NotSupportedException("Unexpected track run layout.");
            int count = checked((int)U32(d, trun.Body + 4));
            int dataOffset = BinaryPrimitives.ReadInt32BigEndian(d.AsSpan(trun.Body + 8));
            if (trun.Body + 12 + 12L * count > trun.End) throw new InvalidDataException("Track run is truncated.");
            if (count == 0) continue;
            if (t.FirstDecodeTime < 0) t.FirstDecodeTime = decode;
            else
            {
                // Fragments are contiguous by construction; absorb any gap into the previous sample's duration.
                long gap = decode - (t.FirstDecodeTime + t.TotalDuration);
                if (gap < 0 || gap > uint.MaxValue - t.Durations[^1]) throw new InvalidDataException("Fragment timestamps overlap.");
                t.Durations[^1] += (uint)gap; t.TotalDuration += gap;
            }
            long bytes = 0;
            for (int i = 0, p = trun.Body + 12; i < count; i++, p += 12)
            {
                uint duration = U32(d, p), size = U32(d, p + 4), flags = U32(d, p + 8);
                t.Durations.Add(duration); t.Sizes.Add(size); t.TotalDuration += duration; bytes += size;
                if ((flags & 0x00010000) == 0) t.Keys.Add((uint)t.Sizes.Count);
            }
            t.Chunks.Add((moof + dataOffset, count, bytes));
        }
    }

    static byte[] BuildMovie(List<Track> tracks, Track video, bool wide)
    {
        // The movie timescale is the video frame rate, so track and edit durations land on exact frame boundaries.
        // A later-GOP clip whose audio starts a few samples after the video needs an empty edit; that uses a
        // timescale exact for both tracks (e.g. 528000 for 165 fps and 48 kHz) when the clip length allows it.
        uint movieScale = video.Timescale;
        if (tracks.Any(t => !t.Video && t.FirstDecodeTime > Math.Max(0, t.EditMediaTime)))
        {
            var audioTrack = tracks.First(t => !t.Video);
            long common = (long)video.Timescale / Gcd(video.Timescale, audioTrack.Timescale) * audioTrack.Timescale;
            long longest = Math.Max(video.TotalDuration * common / video.Timescale, (audioTrack.TotalDuration + audioTrack.FirstDecodeTime) * common / audioTrack.Timescale);
            if (common <= uint.MaxValue && longest * 2 < uint.MaxValue) movieScale = (uint)common;
        }
        uint Ms(long units, uint timescale) => checked((uint)((units * movieScale + timescale - 1) / timescale));
        uint videoMs = Ms(video.TotalDuration, video.Timescale);
        var layout = new Dictionary<Track, (uint Empty, uint Segment, long MediaTime)>();
        foreach (var t in tracks)
        {
            if (t.Video) { layout[t] = (0, videoMs, 0); continue; }
            // Map the fragmented edit (media time relative to the first decode time) onto a timeline starting at zero.
            long start = Math.Max(0, t.EditMediaTime), mediaTime = Math.Max(0, start - t.FirstDecodeTime);
            uint empty = start < t.FirstDecodeTime ? Ms(t.FirstDecodeTime - start, t.Timescale) : 0;
            uint segment = Math.Min(Ms(Math.Max(0, t.TotalDuration - mediaTime), t.Timescale), videoMs > empty ? videoMs - empty : 0);
            layout[t] = (empty, segment, mediaTime);
        }
        uint movieMs = layout.Values.Max(v => v.Empty + v.Segment);
        return Box("moov", b =>
        {
            b.Full("mvhd", 0, 0, x => { x.Zero(8); x.U32(movieScale); x.U32(movieMs); x.U32(0x10000); x.U16(0x100); x.Zero(10); x.Matrix(); x.Zero(24); x.U32(tracks.Max(t => t.Id) + 1); });
            foreach (var t in tracks)
            {
                var (empty, segment, mediaTime) = layout[t];
                b.Box("trak", k =>
                {
                    k.Full("tkhd", 0, 7, x => { x.Zero(8); x.U32(t.Id); x.U32(0); x.U32(empty + segment); x.Zero(8); x.U16(0); x.U16(0); x.U16(t.Video ? 0 : 0x100); x.U16(0); x.Matrix(); x.U32(t.Video ? (uint)t.Width << 16 : 0); x.U32(t.Video ? (uint)t.Height << 16 : 0); });
                    if (!t.Video)
                        k.Box("edts", e => e.Full("elst", 0, 0, x =>
                        {
                            x.U32(empty > 0 ? 2u : 1u);
                            if (empty > 0) { x.U32(empty); x.U32(uint.MaxValue); x.U16(1); x.U16(0); }
                            x.U32(segment); x.U32(checked((uint)mediaTime)); x.U16(1); x.U16(0);
                        }));
                    k.Box("mdia", m =>
                    {
                        m.Full("mdhd", 0, 0, x => { x.Zero(8); x.U32(t.Timescale); x.U32(checked((uint)t.TotalDuration)); x.U16(0x55c4); x.U16(0); });
                        m.Bytes(t.Hdlr);
                        m.Box("minf", n =>
                        {
                            n.Bytes(t.MediaHeader); n.Bytes(t.Dinf);
                            n.Box("stbl", s =>
                            {
                                s.Bytes(t.Stsd);
                                var stts = new List<(uint Count, uint Delta)>();
                                foreach (var duration in t.Durations)
                                    if (stts.Count > 0 && stts[^1].Delta == duration) stts[^1] = (stts[^1].Count + 1, duration); else stts.Add((1, duration));
                                s.Full("stts", 0, 0, x => { x.U32((uint)stts.Count); foreach (var (count, delta) in stts) { x.U32(count); x.U32(delta); } });
                                if (t.Keys.Count != t.Sizes.Count) s.Full("stss", 0, 0, x => { x.U32((uint)t.Keys.Count); foreach (var key in t.Keys) x.U32(key); });
                                var stsc = new List<(uint First, uint Samples)>();
                                for (int i = 0; i < t.Chunks.Count; i++)
                                    if (stsc.Count == 0 || stsc[^1].Samples != t.Chunks[i].Count) stsc.Add(((uint)i + 1, (uint)t.Chunks[i].Count));
                                s.Full("stsc", 0, 0, x => { x.U32((uint)stsc.Count); foreach (var (first, samples) in stsc) { x.U32(first); x.U32(samples); x.U32(1); } });
                                s.Full("stsz", 0, 0, x => { x.U32(0); x.U32((uint)t.Sizes.Count); foreach (var size in t.Sizes) x.U32(size); });
                                if (wide) s.Full("co64", 0, 0, x => { x.U32((uint)t.Placed.Length); foreach (var o in t.Placed) x.U64((ulong)o); });
                                else s.Full("stco", 0, 0, x => { x.U32((uint)t.Placed.Length); foreach (var o in t.Placed) x.U32((uint)o); });
                            });
                        });
                    });
                });
            }
        });
    }

    static uint U32(byte[] d, int offset) => BinaryPrimitives.ReadUInt32BigEndian(d.AsSpan(offset));
    static long Gcd(long a, long b) { while (b != 0) (a, b) = (b, a % b); return a; }

    static List<(string Type, int Box, int Body, int End)> Children(byte[] d, int start, int end)
    {
        var list = new List<(string Type, int Box, int Body, int End)>();
        for (int p = start; p + 8 <= end;)
        {
            long size = U32(d, p); int body = p + 8;
            if (size == 1) { size = checked((long)BinaryPrimitives.ReadUInt64BigEndian(d.AsSpan(p + 8))); body = p + 16; }
            else if (size == 0) size = end - p;
            if (size < body - p || p + size > end) throw new InvalidDataException("Malformed MP4 box.");
            list.Add((Encoding.ASCII.GetString(d, p + 4, 4), p, body, (int)(p + size)));
            p += (int)size;
        }
        return list;
    }
    static (string Type, int Box, int Body, int End) Child(byte[] d, int start, int end, string type)
    {
        var found = Children(d, start, end).FirstOrDefault(c => c.Type == type);
        return found.Type == type ? found : throw new InvalidDataException("Missing " + type + " box.");
    }

    static byte[] Box(string name, Action<Writer> contents) { using var memory = new MemoryStream(); new Writer(memory).Box(name, contents); return memory.ToArray(); }
    static void WriteU32(Stream s, uint value) { Span<byte> data = stackalloc byte[4]; BinaryPrimitives.WriteUInt32BigEndian(data, value); s.Write(data); }
    static void WriteU64(Stream s, ulong value) { Span<byte> data = stackalloc byte[8]; BinaryPrimitives.WriteUInt64BigEndian(data, value); s.Write(data); }
    sealed class Writer(MemoryStream stream)
    {
        public void U32(uint n) => WriteU32(stream, n);
        public void U64(ulong n) => WriteU64(stream, n);
        public void U16(int n) { Span<byte> b = stackalloc byte[2]; BinaryPrimitives.WriteUInt16BigEndian(b, checked((ushort)n)); stream.Write(b); }
        public void Bytes(ReadOnlySpan<byte> b) => stream.Write(b);
        public void Zero(int length) { for (int i = 0; i < length; i++) stream.WriteByte(0); }
        public void Matrix() { U32(0x10000); U32(0); U32(0); U32(0); U32(0x10000); U32(0); U32(0); U32(0); U32(0x40000000); }
        public void Box(string name, Action<Writer> contents) { long start = stream.Position; U32(0); Bytes(Encoding.ASCII.GetBytes(name)); contents(this); long end = stream.Position; stream.Position = start; U32(checked((uint)(end - start))); stream.Position = end; }
        public void Full(string name, byte version, uint flags, Action<Writer> contents) => Box(name, b => { b.U32((uint)version << 24 | flags); contents(b); });
    }
}
