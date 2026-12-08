# Makes logo.png (512x512, embedded in the launcher) and logo.ico (the exe's icon) from the artwork.
# Run with Windows PowerShell:  powershell -ExecutionPolicy Bypass -File make-logo.ps1 [-From <image>]
#   -Crop x,y,size   the square of the source to use, in pixels of a 1254-wide image (the duck sits low in the frame)
param([string]$From = (Join-Path $PSScriptRoot 'logo-pato-original.png'), [int[]]$Crop = @(97, 194, 1060))
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing @'
using System; using System.Drawing; using System.Drawing.Drawing2D; using System.Drawing.Imaging; using System.IO; using System.Runtime.InteropServices;
public static class DuckIcon {
    public static Bitmap Scale(Image src, Rectangle crop, int size) {
        var b = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(b)) {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.SmoothingMode = SmoothingMode.HighQuality;
            using (var a = new ImageAttributes()) { a.SetWrapMode(WrapMode.TileFlipXY); g.DrawImage(src, new Rectangle(0, 0, size, size), crop.X, crop.Y, crop.Width, crop.Height, GraphicsUnit.Pixel, a); }
        }
        return b;
    }
    // 256 px as PNG, the smaller sizes as 32-bit bitmaps (what every Windows shell reads)
    public static void WriteIco(string path, Image src, Rectangle crop, int[] sizes) {
        var blobs = new byte[sizes.Length][];
        for (int i = 0; i < sizes.Length; i++) {
            int n = sizes[i];
            using (var b = Scale(src, crop, n)) using (var ms = new MemoryStream()) {
                if (n >= 256) b.Save(ms, ImageFormat.Png);
                else {
                    var w = new BinaryWriter(ms);
                    w.Write(40); w.Write(n); w.Write(n * 2); w.Write((short)1); w.Write((short)32); w.Write(0); w.Write(0); w.Write(0); w.Write(0); w.Write(0); w.Write(0);
                    var d = b.LockBits(new Rectangle(0, 0, n, n), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                    var row = new byte[n * 4];
                    for (int y = n - 1; y >= 0; y--) { Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), row, 0, row.Length); w.Write(row); }
                    b.UnlockBits(d);
                    w.Write(new byte[((n + 31) / 32) * 4 * n]);   // AND mask: all opaque
                }
                blobs[i] = ms.ToArray();
            }
        }
        using (var f = new BinaryWriter(File.Create(path))) {
            f.Write((short)0); f.Write((short)1); f.Write((short)sizes.Length);
            int at = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++) {
                int n = sizes[i];
                f.Write((byte)(n >= 256 ? 0 : n)); f.Write((byte)(n >= 256 ? 0 : n)); f.Write((byte)0); f.Write((byte)0); f.Write((short)1); f.Write((short)32); f.Write(blobs[i].Length); f.Write(at);
                at += blobs[i].Length;
            }
            foreach (var b in blobs) f.Write(b);
        }
    }
}
'@
$img = [Drawing.Image]::FromFile($From)
$k = $img.Width / 1254.0
$rect = New-Object Drawing.Rectangle ([int]($Crop[0] * $k)), ([int]($Crop[1] * $k)), ([int]($Crop[2] * $k)), ([int]($Crop[2] * $k))
$b = [DuckIcon]::Scale($img, $rect, 512); $b.Save((Join-Path $PSScriptRoot 'logo.png'), [Drawing.Imaging.ImageFormat]::Png); $b.Dispose()
[DuckIcon]::WriteIco((Join-Path $PSScriptRoot 'logo.ico'), $img, $rect, @(256, 128, 64, 48, 40, 32, 24, 20, 16))
"logo: $($img.Width)x$($img.Height) -> logo.png 512x512, logo.ico"
$img.Dispose()
