using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Security.Cryptography;
using ReynoldsVinPhoneLookup.Core.Automation;
using ReynoldsVinPhoneLookup.Core.Phone;

namespace ReynoldsVinPhoneLookup.Windows;

/// <summary>
/// Drives the real Reynolds application against a <see cref="CalibrationProfile"/> gathered by
/// the Calibration Wizard. Every Reynolds-specific detail (window title, VIN field position,
/// customer-info region, how to return to search, how to tell the result screen is ready) comes
/// from that profile — nothing about Reynolds's actual screens is hard-coded here, since none of
/// it could be verified without a real Reynolds session.
///
/// Read path preference is UI Automation first (exact text, if Reynolds exposes it), OCR second
/// (see <see cref="OcrEngine"/>). This class has NOT been built or run against a Windows machine
/// or real Reynolds — see docs/FIRST_DAY_TEST.md for the required real-environment validation.
/// </summary>
public sealed class WindowsReynoldsDriver : IReynoldsDriver, IDisposable
{
    private readonly CalibrationProfile _profile;
    private readonly UiAutomationReader _uia;
    private readonly OcrEngine _ocr;

    public WindowsReynoldsDriver(CalibrationProfile profile, UiAutomationReader uiaReader, OcrEngine ocrEngine)
    {
        _profile = profile;
        _uia = uiaReader;
        _ocr = ocrEngine;
    }

    public Task<bool> IsReynoldsForegroundAsync(CancellationToken cancellationToken)
    {
        var window = ResolveWindow();
        return Task.FromResult(window is not null && WindowLocator.IsForeground(window.Handle));
    }

    public Task<bool> BringReynoldsToForegroundAsync(CancellationToken cancellationToken)
    {
        var window = ResolveWindow();
        if (window is null)
        {
            return Task.FromResult(false);
        }

        return Task.FromResult(WindowLocator.BringToForeground(window.Handle));
    }

    public Task ClearVinFieldAsync(CancellationToken cancellationToken)
    {
        var point = GetVinFieldScreenPoint()
            ?? throw new InvalidOperationException("Calibration is missing a VIN field position or the Reynolds window could not be found.");

        InputSender.ClickAt(point.X, point.Y);
        InputSender.SendCtrlA();
        InputSender.SendBackspace();
        return Task.CompletedTask;
    }

    public Task EnterVinAsync(string vin, CancellationToken cancellationToken)
    {
        InputSender.TypeText(vin);
        return Task.CompletedTask;
    }

    public Task SubmitAsync(CancellationToken cancellationToken)
    {
        InputSender.SendEnter();
        return Task.CompletedTask;
    }

    public async Task<ReynoldsWaitResult> WaitForResultAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        string? previousHash = null;
        var everChanged = false;

        while (stopwatch.Elapsed < timeout)
        {
            var region = GetCustomerRegionScreenRect();
            if (region is null)
            {
                return new ReynoldsWaitResult(false, stopwatch.Elapsed, "Calibration is missing the customer-info region.");
            }

            switch (_profile.WaitStrategy)
            {
                case WaitStrategy.AnchorTextAppears:
                    if (!string.IsNullOrEmpty(_profile.AnchorText))
                    {
                        var blocks = ReadRegionTextBlocks(region.Value);
                        if (blocks.Any(b => b.Text.Contains(_profile.AnchorText, StringComparison.OrdinalIgnoreCase)))
                        {
                            return new ReynoldsWaitResult(true, stopwatch.Elapsed, "Anchor text detected.");
                        }
                    }

                    break;

                case WaitStrategy.PhoneLabelAppears:
                    var scan = PhoneLabelMatcher.Scan(ReadRegionTextBlocks(region.Value));
                    if (scan.Candidates.Count > 0 || scan.HasUnresolvedLabel)
                    {
                        return new ReynoldsWaitResult(true, stopwatch.Elapsed, "A phone label was detected.");
                    }

                    break;

                case WaitStrategy.RegionStopsChanging:
                default:
                    using (var bitmap = ScreenCapture.CaptureRegion(region.Value.X, region.Value.Y, region.Value.Width, region.Value.Height))
                    {
                        var hash = ComputeHash(bitmap);
                        if (previousHash is not null && everChanged && hash == previousHash)
                        {
                            return new ReynoldsWaitResult(true, stopwatch.Elapsed, "Screen region stopped changing.");
                        }

                        if (previousHash is not null && hash != previousHash)
                        {
                            everChanged = true;
                        }

                        previousHash = hash;
                    }

                    break;
            }

            await Task.Delay(_profile.WaitPollIntervalMilliseconds, cancellationToken).ConfigureAwait(false);
        }

        return new ReynoldsWaitResult(false, stopwatch.Elapsed, $"Timed out after {timeout.TotalSeconds:0}s waiting for the Reynolds result screen.");
    }

    public Task<PhoneScanResult> ReadPhoneRegionAsync(CancellationToken cancellationToken)
    {
        var region = GetCustomerRegionScreenRect();
        if (region is null)
        {
            return Task.FromResult(PhoneScanResult.Empty);
        }

        var blocks = ReadRegionTextBlocks(region.Value);
        return Task.FromResult(PhoneLabelMatcher.Scan(blocks));
    }

    public Task ReturnToSearchAsync(CancellationToken cancellationToken)
    {
        switch (_profile.ReturnToSearch.Type)
        {
            case ReturnToSearchActionType.None:
                break;

            case ReturnToSearchActionType.KeyPress:
                if (_profile.ReturnToSearch.Key is { } key)
                {
                    InputSender.TrySendNamedKey(key);
                }

                break;

            case ReturnToSearchActionType.Click:
                if (_profile.ReturnToSearch.ClickPosition is { } clickPosition)
                {
                    var window = ResolveWindow();
                    if (window is not null)
                    {
                        var client = WindowLocator.GetClientAreaInScreenCoordinates(window.Handle);
                        var x = client.Left + (int)Math.Round(clickPosition.FractionX * client.Width);
                        var y = client.Top + (int)Math.Round(clickPosition.FractionY * client.Height);
                        InputSender.ClickAt(x, y);
                    }
                }

                break;
        }

        return Task.CompletedTask;
    }

    private WindowInfo? ResolveWindow() => WindowLocator.FindByTitleSubstring(_profile.WindowTitleContains);

    private (int X, int Y)? GetVinFieldScreenPoint()
    {
        var window = ResolveWindow();
        if (window is null || _profile.VinFieldPosition is null)
        {
            return null;
        }

        var client = WindowLocator.GetClientAreaInScreenCoordinates(window.Handle);
        var x = client.Left + (int)Math.Round(_profile.VinFieldPosition.FractionX * client.Width);
        var y = client.Top + (int)Math.Round(_profile.VinFieldPosition.FractionY * client.Height);
        return (x, y);
    }

    private (int X, int Y, int Width, int Height)? GetCustomerRegionScreenRect()
    {
        var window = ResolveWindow();
        if (window is null || _profile.CustomerInfoRegion is null)
        {
            return null;
        }

        var client = WindowLocator.GetClientAreaInScreenCoordinates(window.Handle);
        var (rx, ry, rw, rh) = _profile.CustomerInfoRegion.ToPixels(client.Width, client.Height);
        return (client.Left + rx, client.Top + ry, rw, rh);
    }

    private IReadOnlyList<TextBlock> ReadRegionTextBlocks((int X, int Y, int Width, int Height) region)
    {
        var uiaWindow = _uia.FindWindowByTitleSubstring(_profile.WindowTitleContains);
        if (uiaWindow is not null)
        {
            var screenRegion = new Rectangle(region.X, region.Y, region.Width, region.Height);
            var uiaBlocks = _uia.ReadRegionText(uiaWindow, screenRegion);
            if (uiaBlocks.Count > 0)
            {
                return uiaBlocks;
            }
        }

        using var bitmap = ScreenCapture.CaptureRegion(region.X, region.Y, region.Width, region.Height);
        return _ocr.Recognize(bitmap);
    }

    private static string ComputeHash(Bitmap bitmap)
    {
        using var small = new Bitmap(bitmap, new Size(32, 32));
        using var stream = new MemoryStream();
        small.Save(stream, ImageFormat.Bmp);
        return Convert.ToHexString(MD5.HashData(stream.ToArray()));
    }

    public void Dispose()
    {
        _uia.Dispose();
        _ocr.Dispose();
    }
}
