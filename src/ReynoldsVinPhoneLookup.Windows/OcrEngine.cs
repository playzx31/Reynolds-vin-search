using System.Drawing;
using ReynoldsVinPhoneLookup.Core.Phone;
using Tesseract;

namespace ReynoldsVinPhoneLookup.Windows;

/// <summary>
/// Local/offline OCR via Tesseract — no image or text ever leaves the machine. Reads at
/// line granularity by default so "Home Phone: 586-555-1234" comes back as one block (matching
/// how <see cref="PhoneLabelMatcher"/> looks for inline label:value text), while a label and its
/// value in separate table cells on the same visual row still come back as two blocks that the
/// matcher associates spatially. Requires an eng.traineddata file in <see cref="TessDataDirectory"/>
/// (see docs/FIRST_DAY_TEST.md) — this cannot be verified without a Windows machine.
/// </summary>
public sealed class OcrEngine : IDisposable
{
    private readonly TesseractEngine _engine;

    public string TessDataDirectory { get; }

    public OcrEngine(string tessDataDirectory)
    {
        TessDataDirectory = tessDataDirectory;
        _engine = new TesseractEngine(tessDataDirectory, "eng", EngineMode.Default);
    }

    public IReadOnlyList<TextBlock> Recognize(Bitmap bitmap, PageIteratorLevel level = PageIteratorLevel.TextLine)
    {
        var blocks = new List<TextBlock>();

        // The Tesseract package's netstandard2.0 build (what a net8.0-windows project resolves)
        // has no Bitmap-to-Pix helper, so the bitmap is round-tripped through PNG bytes instead.
        using var memoryStream = new MemoryStream();
        bitmap.Save(memoryStream, System.Drawing.Imaging.ImageFormat.Png);
        using var pix = Pix.LoadFromMemory(memoryStream.ToArray());
        using var page = _engine.Process(pix);
        using var iterator = page.GetIterator();

        iterator.Begin();
        do
        {
            if (!iterator.TryGetBoundingBox(level, out var rect))
            {
                continue;
            }

            var text = iterator.GetText(level)?.Trim();
            if (string.IsNullOrEmpty(text))
            {
                continue;
            }

            // Tesseract's GetConfidence already returns a 0-100 scale, matching TextBlock.Confidence.
            var confidence = (double)iterator.GetConfidence(level);
            blocks.Add(new TextBlock(text, new TextRect(rect.X1, rect.Y1, rect.Width, rect.Height), confidence));
        } while (iterator.Next(level));

        return blocks;
    }

    public void Dispose() => _engine.Dispose();
}
