using System.Text;
using BenchmarkDotNet.Attributes;

namespace Stringlets.Benchmarks.Reference;

/// <summary>
/// UTF-8 output of a view: <c>GetUtf8ByteCount</c>, <c>EncodeToUtf8</c> (which <c>TryEncodeToUtf8</c> shares) and
/// <c>ToUtf8Bytes</c>, against <see cref="Encoding.UTF8"/> on a string. Non-ASCII text takes the encoder's slower path.
/// </summary>
[Config(typeof(ReferenceConfig))]
[BenchmarkCategory("Reference", "Stringlet")]
public class StringletUtf8Reference
{
    [Params(8, 32, 256)]
    public int Length { get; set; }

    private string _words = "", _nonAscii = "";
    private Stringlet _wordsView, _nonAsciiView;
    private byte[] _buffer = [];

    [GlobalSetup]
    public void Setup()
    {
        string words = ReferenceInput.Words(Length);
        string nonAscii = ReferenceInput.NonAscii(words);
        _words = ReferenceInput.Copy(words);
        _nonAscii = ReferenceInput.Copy(nonAscii);
        _wordsView = ReferenceInput.View(words);
        _nonAsciiView = ReferenceInput.View(nonAscii);
        _buffer = new byte[Length * 3];
    }

    [Benchmark] public int GetUtf8ByteCount_string() => Encoding.UTF8.GetByteCount(_words);
    [Benchmark] public int GetUtf8ByteCount_Stringlet() => _wordsView.GetUtf8ByteCount();
    [Benchmark] public int GetUtf8ByteCount_NonAscii_string() => Encoding.UTF8.GetByteCount(_nonAscii);
    [Benchmark] public int GetUtf8ByteCount_NonAscii_Stringlet() => _nonAsciiView.GetUtf8ByteCount();

#if NETFRAMEWORK
    [Benchmark] public int EncodeToUtf8_string() => Encoding.UTF8.GetBytes(_words, 0, _words.Length, _buffer, 0);
    [Benchmark] public int EncodeToUtf8_NonAscii_string() => Encoding.UTF8.GetBytes(_nonAscii, 0, _nonAscii.Length, _buffer, 0);
#else
    [Benchmark] public int EncodeToUtf8_string() => Encoding.UTF8.GetBytes(_words, _buffer);
    [Benchmark] public int EncodeToUtf8_NonAscii_string() => Encoding.UTF8.GetBytes(_nonAscii, _buffer);
#endif
    [Benchmark] public int EncodeToUtf8_Stringlet() => _wordsView.EncodeToUtf8(_buffer);
    [Benchmark] public int EncodeToUtf8_NonAscii_Stringlet() => _nonAsciiView.EncodeToUtf8(_buffer);

    [Benchmark] public byte[] ToUtf8Bytes_string() => Encoding.UTF8.GetBytes(_words);
    [Benchmark] public byte[] ToUtf8Bytes_Stringlet() => _wordsView.ToUtf8Bytes();
}
