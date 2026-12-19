# Cuts the screen out of a CRT TV photo: the picture area becomes transparent, so the game shows through it.
#
#   powershell -File CutScreen.ps1 -Source crt_tv_texture_original.png -Dest crt_tv_texture.png
#
# crt_tv_texture_original.png (next to this script) is the untouched TV photo. The result goes to
# Assets/Game 4 - 3D breakout/Upgrade/Resources/Game4UpgradeCrt/crt_tv_texture.png, which the game loads.
#
# How: the glass is the big light region in the middle of the photo (the casing is dark). It is found with a
# flood fill from the centre, specks inside it are filled, its wobbly border is smoothed, it is grown by a few
# pixels so no light fringe is left at the border, and the border is softened by one pixel.
#
# Prints the opening's bounding box in photo pixels. The game uses it to place the camera: copy it into
# CrtScreen.cs (photoGlass = left, top, width, height). The same file also lists the positions of the LED, knobs
# and power button, which were measured by eye on the photo and only change if the photo does.
param(
    [Parameter(Mandatory = $true)][string]$Source,
    [Parameter(Mandatory = $true)][string]$Dest,
    [int]$Threshold = 80,
    [int]$Grow = 3,
    [int]$Smooth = 6
)

Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Text;

public static class CutScreen
{
    public static string Run(string sourcePath, string destPath, int threshold, int grow, int smooth)
    {
        StringBuilder sb = new StringBuilder();
        Bitmap bmp = new Bitmap(sourcePath);
        int w = bmp.Width, h = bmp.Height;
        BitmapData data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        byte[] px = new byte[data.Stride * h];
        System.Runtime.InteropServices.Marshal.Copy(data.Scan0, px, 0, px.Length);
        int stride = data.Stride;
        bmp.UnlockBits(data);
        bmp.Dispose();

        byte[] luma = new byte[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * stride + x * 4;
                luma[y * w + x] = (byte)((px[i + 2] * 299 + px[i + 1] * 587 + px[i] * 114) / 1000);
            }

        // 1. The light region around the centre.
        bool[] glass = Flood(w, h, w / 2, h / 2, delegate (int p) { return luma[p] > threshold; });

        // 2. Fill specks inside it: everything not reachable from the image corner without crossing the glass is hole.
        bool[] outside = Flood(w, h, 0, 0, delegate (int p) { return !glass[p]; });
        bool[] hole = new bool[w * h];
        for (int p = 0; p < hole.Length; p++) hole[p] = !outside[p];

        // 2b. The photo's glass border is fuzzy, which makes the cut wobble. Blur the mask and cut it again at 50%:
        //     that rounds off the wobble and leaves the overall shape (including the corners) alone.
        if (smooth > 0)
        {
            float[] mask = new float[w * h];
            for (int p = 0; p < mask.Length; p++) mask[p] = hole[p] ? 1.0f : 0.0f;
            mask = BoxBlur(mask, w, h, smooth, true);
            mask = BoxBlur(mask, w, h, smooth, false);
            for (int p = 0; p < mask.Length; p++) hole[p] = mask[p] > 0.5f;
        }

        // 3. Grow it, so the light fringe at the border ends up inside the hole.
        for (int n = 0; n < grow; n++)
        {
            bool[] next = (bool[])hole.Clone();
            for (int y = 1; y < h - 1; y++)
                for (int x = 1; x < w - 1; x++)
                {
                    int p = y * w + x;
                    if (!hole[p] && (hole[p - 1] || hole[p + 1] || hole[p - w] || hole[p + w])) next[p] = true;
                }
            hole = next;
        }

        // 4. Soften the border by one pixel (3x3 box blur of the 0/1 mask).
        float[] soft = new float[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float sum = 0.0f; int count = 0;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int xx = x + dx, yy = y + dy;
                        if (xx < 0 || yy < 0 || xx >= w || yy >= h) continue;
                        sum += hole[yy * w + xx] ? 1.0f : 0.0f; count++;
                    }
                soft[y * w + x] = sum / count;
            }

        // 5. Write: alpha is the inverse of the mask; fully transparent pixels get a near-black colour so that
        //    texture filtering at the border can't pull in the light grey of the old glass.
        Bitmap output = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        BitmapData outData = output.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        byte[] outPx = new byte[outData.Stride * h];
        int minX = w, maxX = -1, minY = h, maxY = -1;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int p = y * w + x;
                int i = y * outData.Stride + x * 4;
                float a = soft[p];
                bool clear = a > 0.999f;
                outPx[i] = clear ? (byte)9 : px[y * stride + x * 4];
                outPx[i + 1] = clear ? (byte)8 : px[y * stride + x * 4 + 1];
                outPx[i + 2] = clear ? (byte)8 : px[y * stride + x * 4 + 2];
                outPx[i + 3] = (byte)Math.Round(255.0f * (1.0f - a));
                if (a > 0.5f)
                {
                    if (x < minX) minX = x; if (x > maxX) maxX = x;
                    if (y < minY) minY = y; if (y > maxY) maxY = y;
                }
            }
        System.Runtime.InteropServices.Marshal.Copy(outPx, 0, outData.Scan0, outPx.Length);
        output.UnlockBits(outData);
        output.Save(destPath, ImageFormat.Png);
        output.Dispose();

        int bw = maxX - minX + 1, bh = maxY - minY + 1;
        sb.AppendLine("image " + w + "x" + h);
        sb.AppendLine("hole bbox: left " + minX + " top " + minY + " right(excl) " + (maxX + 1) + " bottom(excl) " + (maxY + 1) +
                      "  size " + bw + "x" + bh + "  aspect " + ((float)bw / bh).ToString("0.000"));

        // How far the hole border sits inside its bounding box, at distances along the top and left edges.
        int[] offsets = new int[] { 0, 10, 20, 30, 40, 60, 80, 100, 150, 200, 300, 600 };
        sb.Append("top border depth (px below bbox top) at x offsets " + string.Join(",", Array.ConvertAll(offsets, delegate (int o) { return o.ToString(); })) + ": ");
        foreach (int o in offsets)
        {
            int x = minX + o; int y = minY;
            while (y < h && soft[y * w + x] <= 0.5f) y++;
            sb.Append((y - minY) + " ");
        }
        sb.AppendLine();
        sb.Append("left border depth (px right of bbox left) at y offsets: ");
        foreach (int o in offsets)
        {
            int y = minY + o; int x = minX;
            while (x < w && soft[y * w + x] <= 0.5f) x++;
            sb.Append((x - minX) + " ");
        }
        sb.AppendLine();
        sb.Append("bottom border depth at x offsets: ");
        foreach (int o in offsets)
        {
            int x = minX + o; int y = maxY;
            while (y >= 0 && soft[y * w + x] <= 0.5f) y--;
            sb.Append((maxY - y) + " ");
        }
        sb.AppendLine();

        // Smallest inset m such that the whole rectangle inset by m from the bbox lies inside the hole.
        for (int m = 0; m < 400; m++)
        {
            bool ok = true;
            for (int x = minX + m; x <= maxX - m && ok; x++)
                if (soft[(minY + m) * w + x] <= 0.5f || soft[(maxY - m) * w + x] <= 0.5f) ok = false;
            for (int y = minY + m; y <= maxY - m && ok; y++)
                if (soft[y * w + minX + m] <= 0.5f || soft[y * w + maxX - m] <= 0.5f) ok = false;
            if (ok) { sb.AppendLine("smallest inset with the whole rectangle inside the hole: " + m + " px (" + (m * 100.0 / bh).ToString("0.0") + "% of hole height)"); break; }
        }
        return sb.ToString();
    }

    // One direction of a box blur with the given radius; pixels outside the image count as 0.
    private static float[] BoxBlur(float[] src, int w, int h, int r, bool horizontal)
    {
        float[] dst = new float[w * h];
        int length = horizontal ? w : h;
        int lines = horizontal ? h : w;
        float[] prefix = new float[length + 1];
        for (int line = 0; line < lines; line++)
        {
            for (int i = 0; i < length; i++)
            {
                int p = horizontal ? line * w + i : i * w + line;
                prefix[i + 1] = prefix[i] + src[p];
            }
            for (int i = 0; i < length; i++)
            {
                int lo = Math.Max(i - r, 0), hi = Math.Min(i + r, length - 1);
                int p = horizontal ? line * w + i : i * w + line;
                dst[p] = (prefix[hi + 1] - prefix[lo]) / (2 * r + 1);
            }
        }
        return dst;
    }

    private static bool[] Flood(int w, int h, int startX, int startY, Func<int, bool> allowed)
    {
        bool[] mark = new bool[w * h];
        int[] queue = new int[w * h];
        int head = 0, tail = 0;
        int start = startY * w + startX;
        if (!allowed(start)) return mark;
        queue[tail++] = start; mark[start] = true;
        while (head < tail)
        {
            int p = queue[head++];
            int x = p % w, y = p / w;
            if (x > 0 && !mark[p - 1] && allowed(p - 1)) { mark[p - 1] = true; queue[tail++] = p - 1; }
            if (x < w - 1 && !mark[p + 1] && allowed(p + 1)) { mark[p + 1] = true; queue[tail++] = p + 1; }
            if (y > 0 && !mark[p - w] && allowed(p - w)) { mark[p - w] = true; queue[tail++] = p - w; }
            if (y < h - 1 && !mark[p + w] && allowed(p + w)) { mark[p + w] = true; queue[tail++] = p + w; }
        }
        return mark;
    }
}
'@

[CutScreen]::Run($Source, $Dest, $Threshold, $Grow, $Smooth)
