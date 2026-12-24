using System;

namespace ZenithOptimizer.Services.Sniper
{
    public static class TrackCorridorScanner
    {
        private static readonly int[] NeedleYOffsets = { 0, -3, 3 };
        private static readonly int[] ZoneYOffsets = { 0, -4, 4, -8, 8 };
        [ThreadStatic] private static int[] _lumScratch;

        public static bool IsWhiteNeedlePixel(int r, int g, int b)
        {
            return r >= 210 && g >= 210 && b >= 210 && Math.Abs(r - g) <= 35 && Math.Abs(r - b) <= 35 && Math.Abs(g - b) <= 35;
        }

        public static int ComputeLuminance(uint pixel)
        {
            return (int)(0.299 * (pixel & 0xFF) + 0.587 * ((pixel >> 8) & 0xFF) + 0.114 * ((pixel >> 16) & 0xFF) + 0.5);
        }

        public static bool DetectNeedleLuminanceGradient(uint[] buffer, int width, int height, out int needleX)
        {
            needleX = width / 2;
            if (buffer == null || width < 7 || height < 1 || buffer.Length < width * height) return false;

            int centerY = height / 2;
            int[] avgL = _lumScratch;
            if (avgL == null || avgL.Length < width) avgL = _lumScratch = new int[width];

            for (int x = 0; x < width; x++)
            {
                int sum = 0, count = 0;
                for (int i = 0; i < NeedleYOffsets.Length; i++)
                {
                    int y = centerY + NeedleYOffsets[i];
                    if (y >= 0 && y < height) { uint p = buffer[y * width + x]; if (p != 0xFFFFFFFF) { sum += ComputeLuminance(p); count++; } }
                }
                avgL[x] = count > 0 ? (sum / count) : 0;
            }

            int maxContrast = 0, bestX = -1;
            for (int x = 3; x < width - 3; x++)
            {
                int c = Math.Max(2 * avgL[x] - avgL[x - 2] - avgL[x + 2], 2 * avgL[x] - avgL[x - 3] - avgL[x + 3]);
                if (c > maxContrast) { maxContrast = c; bestX = x; }
            }

            if (maxContrast >= 22 && bestX >= 0)
            {
                long wSum = 0, wPos = 0;
                for (int i = -1; i <= 1; i++)
                {
                    int cx = bestX + i;
                    if (cx < 3 || cx >= width - 3) continue;
                    int c = Math.Max(2 * avgL[cx] - avgL[cx - 2] - avgL[cx + 2], 2 * avgL[cx] - avgL[cx - 3] - avgL[cx + 3]);
                    if (c > 0) { wSum += c; wPos += (long)cx * c; }
                }
                needleX = wSum > 0 ? (int)(wPos / wSum) : bestX;
                return true;
            }

            long whiteSum = 0; int whiteCnt = 0;
            for (int x = 0; x < width; x++)
                for (int i = 0; i < NeedleYOffsets.Length; i++)
                {
                    int y = centerY + NeedleYOffsets[i];
                    if (y < 0 || y >= height) continue;
                    uint p = buffer[y * width + x];
                    if (IsWhiteNeedlePixel((int)(p & 0xFF), (int)((p >> 8) & 0xFF), (int)((p >> 16) & 0xFF))) { whiteSum += x; whiteCnt++; }
                }
            if (whiteCnt > 0) { needleX = (int)(whiteSum / whiteCnt); return true; }
            return false;
        }

        public static bool ScanCorridorBuffer(uint[] buffer, int width, int height, Func<int, int, int, bool> isMatch, out int zoneLeft, out int zoneRight, out int needleX)
        {
            zoneLeft = zoneRight = needleX = width / 2;
            if (buffer == null || width <= 0 || height <= 0 || buffer.Length < width * height) return false;

            int centerY = height / 2, minX = int.MaxValue, maxX = int.MinValue, matchCount = 0;
            for (int yi = 0; yi < ZoneYOffsets.Length; yi++)
            {
                int cy = centerY + ZoneYOffsets[yi];
                if (cy < 0 || cy >= height) continue;
                int row = cy * width;
                for (int cx = 0; cx < width; cx += 2)
                {
                    uint px = buffer[row + cx];
                    if (px == 0xFFFFFFFF) continue;
                    if (isMatch != null && isMatch((int)(px & 0xFF), (int)((px >> 8) & 0xFF), (int)((px >> 16) & 0xFF)))
                    {
                        if (cx < minX) minX = cx;
                        if (cx > maxX) maxX = cx;
                        matchCount++;
                    }
                }
                if (matchCount >= 4 && yi == 0) break;
            }

            bool hasZone = matchCount > 0 && minX <= maxX;
            if (hasZone) { zoneLeft = minX; zoneRight = maxX; }
            bool hasNeedle = DetectNeedleLuminanceGradient(buffer, width, height, out needleX);
            if (!hasNeedle && hasZone) needleX = (zoneLeft + zoneRight) / 2;
            return hasZone || hasNeedle;
        }

        public static bool ScanStorageHuntersMeter(uint[] buffer, int centerX, int centerY, int cw, int ch, Func<int, int, int, bool> isTargetMatch, out int zoneLeft, out int zoneRight, out int needleX, out bool isInsideSweetSpot)
        {
            int rZL, rZR, rN;
            bool det = ScanCorridorBuffer(buffer, cw, ch, isTargetMatch, out rZL, out rZR, out rN);
            int startX = centerX - cw / 2;
            zoneLeft = startX + rZL; zoneRight = startX + rZR; needleX = startX + rN;
            isInsideSweetSpot = rZR > rZL && needleX >= zoneLeft && needleX <= zoneRight;
            return rZR > rZL || det;
        }

        public static bool ScanCorridorForTarget(Func<int, int, uint> sampler, int cx, int cy, int cw, int ch, int step, Func<int, int, int, bool> isMatch, out int targetX, out int targetY)
        {
            int zl, zr;
            bool found = ScanCorridorForZone(sampler, cx, cy, cw, ch, step, isMatch, out zl, out zr, out targetY);
            targetX = found ? (zl + zr) / 2 : cx;
            return found;
        }

        public static bool ScanCorridorForZone(Func<int, int, uint> sampler, int cx, int cy, int cw, int ch, int step, Func<int, int, int, bool> isMatch, out int zoneLeft, out int zoneRight, out int targetY)
        {
            zoneLeft = zoneRight = cx; targetY = cy;
            if (sampler == null || cw <= 0 || ch <= 0) return false;
            if (step < 1) step = 4;

            int halfW = cw / 2, halfH = ch / 2, startX = cx - halfW, endX = cx + halfW;
            int minX = int.MaxValue, maxX = int.MinValue, count = 0; long sumY = 0;
            for (int yi = 0; yi < ZoneYOffsets.Length; yi++)
            {
                int y = cy + ZoneYOffsets[yi];
                if (y < cy - halfH || y > cy + halfH) continue;
                for (int x = startX; x <= endX; x += step)
                {
                    uint px = sampler(x, y);
                    if (px != 0xFFFFFFFF && isMatch((int)(px & 0xFF), (int)((px >> 8) & 0xFF), (int)((px >> 16) & 0xFF)))
                    { if (x < minX) minX = x; if (x > maxX) maxX = x; sumY += y; count++; }
                }
                if (count >= 4 && yi == 0) break;
            }
            if (count > 0 && minX <= maxX) { zoneLeft = minX; zoneRight = maxX; targetY = (int)(sumY / count); return true; }
            return false;
        }

        public static bool ScanCorridorForNeedle(Func<int, int, uint> sampler, int cx, int cy, int cw, int ch, int step, out int needleX)
        {
            needleX = cx;
            if (sampler == null || cw <= 0 || ch <= 0) return false;
            if (step < 1) step = 2;
            int startX = cx - cw / 2, endX = cx + cw / 2, count = 0; long sumX = 0;
            for (int yi = 0; yi < NeedleYOffsets.Length; yi++)
            {
                int y = cy + NeedleYOffsets[yi];
                for (int x = startX; x <= endX; x += step)
                {
                    uint px = sampler(x, y);
                    if (px != 0xFFFFFFFF && IsWhiteNeedlePixel((int)(px & 0xFF), (int)((px >> 8) & 0xFF), (int)((px >> 16) & 0xFF))) { sumX += x; count++; }
                }
                if (count >= 2 && yi == 0) break;
            }
            if (count > 0) { needleX = (int)(sumX / count); return true; }
            return false;
        }

        public static bool ScanStorageHuntersMeter(Func<int, int, uint> sampler, int cx, int cy, int cw, int ch, int step, Func<int, int, int, bool> isMatch, out int zl, out int zr, out int nx, out bool inside)
        {
            bool z = ScanCorridorForZone(sampler, cx, cy, cw, ch, step, isMatch, out zl, out zr, out cy);
            bool n = ScanCorridorForNeedle(sampler, cx, cy, cw, ch, Math.Max(1, step / 2), out nx);
            inside = z && n && nx >= zl && nx <= zr;
            return z || n;
        }
    }
}
