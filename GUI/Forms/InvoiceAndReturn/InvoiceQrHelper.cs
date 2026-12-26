using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using PdfSharpCore.Drawing;

namespace GUI.Forms.InvoiceAndReturn
{
    /// <summary>
    /// Tạo ma trận QR chuẩn ISO/IEC 18004 (Byte mode, ECC Level L, Version 2 hoặc 3)
    /// không phụ thuộc thư viện ngoài để in trực tiếp lên hóa đơn và file PDF.
    /// </summary>
    internal static class InvoiceQrHelper
    {
        public static bool[,] GenerateMatrix(string text)
        {
            byte[] payload = Encoding.UTF8.GetBytes(string.IsNullOrEmpty(text) ? "TECH-STORE-POS" : text);

            // Version 2-L: max 32 bytes (34 data cw, 10 ec cw, align 18)
            // Version 3-L: max 53 bytes (55 data cw, 15 ec cw, align 22)
            int version = payload.Length <= 32 ? 2 : 3;
            int dataCodewords = version == 2 ? 34 : 55;
            int ecCodewords = version == 2 ? 10 : 15;
            int alignCenter = version == 2 ? 18 : 22;
            int size = 17 + version * 4;

            if (payload.Length > 53)
                payload = payload[..53];

            // 1. Encode bit stream: Mode 0100 (Byte), 8-bit length, payload, terminator, pad bytes
            var bits = new List<bool>(dataCodewords * 8);
            AppendBits(bits, 0b0100, 4);
            AppendBits(bits, payload.Length, 8);
            foreach (byte b in payload) AppendBits(bits, b, 8);

            int maxBits = dataCodewords * 8;
            int termLen = Math.Min(4, maxBits - bits.Count);
            for (int i = 0; i < termLen; i++) bits.Add(false);
            while (bits.Count % 8 != 0) bits.Add(false);

            byte[] data = new byte[dataCodewords];
            for (int i = 0; i < bits.Count / 8; i++)
            {
                byte val = 0;
                for (int j = 0; j < 8; j++)
                    if (bits[i * 8 + j]) val |= (byte)(1 << (7 - j));
                data[i] = val;
            }
            for (int i = bits.Count / 8, k = 0; i < dataCodewords; i++, k++)
                data[i] = (k % 2 == 0) ? (byte)0xEC : (byte)0x11;

            // 2. Reed-Solomon ECC
            byte[] ecc = ComputeReedSolomon(data, ecCodewords);
            byte[] allCodewords = new byte[dataCodewords + ecCodewords];
            Buffer.BlockCopy(data, 0, allCodewords, 0, dataCodewords);
            Buffer.BlockCopy(ecc, 0, allCodewords, dataCodewords, ecCodewords);

            // 3. Matrix setup
            bool[,] modules = new bool[size, size];
            bool[,] isFunc = new bool[size, size];

            DrawFinderPattern(modules, isFunc, 0, 0);
            DrawFinderPattern(modules, isFunc, size - 7, 0);
            DrawFinderPattern(modules, isFunc, 0, size - 7);
            DrawAlignmentPattern(modules, isFunc, alignCenter, alignCenter);

            // Timing patterns
            for (int i = 8; i < size - 8; i++)
            {
                bool dark = i % 2 == 0;
                SetFunc(modules, isFunc, i, 6, dark);
                SetFunc(modules, isFunc, 6, i, dark);
            }

            // Dark module
            SetFunc(modules, isFunc, 8, 4 * version + 9, true);

            // Reserve format info areas before placing data
            for (int i = 0; i < 9; i++)
            {
                if (i != 6)
                {
                    isFunc[8, i] = true;
                    isFunc[i, 8] = true;
                }
            }
            for (int i = size - 8; i < size; i++)
            {
                isFunc[8, i] = true;
                isFunc[i, 8] = true;
            }

            // 4. Zigzag data placement + Mask 0 ((row + col) % 2 == 0)
            int bitIdx = 0;
            int totalBits = allCodewords.Length * 8;
            bool upward = true;
            for (int rightCol = size - 1; rightCol >= 1; rightCol -= 2)
            {
                if (rightCol == 6) rightCol--;
                for (int vert = 0; vert < size; vert++)
                {
                    int row = upward ? (size - 1 - vert) : vert;
                    for (int dx = 0; dx < 2; dx++)
                    {
                        int col = rightCol - dx;
                        if (isFunc[col, row]) continue;

                        bool bit = false;
                        if (bitIdx < totalBits)
                        {
                            bit = ((allCodewords[bitIdx >> 3] >> (7 - (bitIdx & 7))) & 1) != 0;
                            bitIdx++;
                        }

                        if ((row + col) % 2 == 0) bit = !bit; // Mask 0
                        modules[col, row] = bit;
                    }
                }
                upward = !upward;
            }

            // 5. Write Format Information for ECL=L (01), Mask=0 (000) => 0x77C4
            const int fmt = 0x77C4;
            for (int i = 0; i < 15; i++)
            {
                bool dark = ((fmt >> i) & 1) != 0;
                // Copy 1 (vertical top-left, horizontal top-right)
                if (i < 6) modules[8, i] = dark;
                else if (i < 8) modules[8, i + 1] = dark;
                else modules[size - 15 + i, 8] = dark;

                // Copy 2 (vertical bottom-left, horizontal top-left)
                if (i < 8) modules[size - 1 - i, 8] = dark;
                else if (i == 8) modules[8, 7] = dark;
                else modules[14 - i, 8] = dark;
            }

            return modules;
        }

        public static void DrawQr(Graphics g, RectangleF bounds, string text, Color darkColor, Color lightColor)
        {
            bool[,] matrix = GenerateMatrix(text);
            int n = matrix.GetLength(0);
            float quiet = bounds.Width * 0.04f;
            float cell = (bounds.Width - quiet * 2f) / n;

            using var bgBrush = new SolidBrush(lightColor);
            using var fgBrush = new SolidBrush(darkColor);
            g.FillRectangle(bgBrush, bounds);

            for (int r = 0; r < n; r++)
            {
                for (int c = 0; c < n; c++)
                {
                    if (matrix[c, r])
                    {
                        g.FillRectangle(
                            fgBrush,
                            bounds.X + quiet + c * cell,
                            bounds.Y + quiet + r * cell,
                            cell + 0.35f,
                            cell + 0.35f);
                    }
                }
            }
        }

        public static void DrawQrPdf(XGraphics gfx, XRect bounds, string text, XColor darkColor, XColor lightColor)
        {
            bool[,] matrix = GenerateMatrix(text);
            int n = matrix.GetLength(0);
            double quiet = bounds.Width * 0.04;
            double cell = (bounds.Width - quiet * 2) / n;

            gfx.DrawRectangle(new XSolidBrush(lightColor), bounds);
            var fgBrush = new XSolidBrush(darkColor);

            for (int r = 0; r < n; r++)
            {
                for (int c = 0; c < n; c++)
                {
                    if (matrix[c, r])
                    {
                        gfx.DrawRectangle(
                            fgBrush,
                            bounds.X + quiet + c * cell,
                            bounds.Y + quiet + r * cell,
                            cell + 0.25,
                            cell + 0.25);
                    }
                }
            }
        }

        private static void AppendBits(List<bool> list, int val, int count)
        {
            for (int i = count - 1; i >= 0; i--)
                list.Add(((val >> i) & 1) != 0);
        }

        private static void SetFunc(bool[,] m, bool[,] f, int col, int row, bool dark)
        {
            m[col, row] = dark;
            f[col, row] = true;
        }

        private static void DrawFinderPattern(bool[,] m, bool[,] f, int left, int top)
        {
            int size = m.GetLength(0);
            for (int dy = -1; dy <= 7; dy++)
            {
                for (int dx = -1; dx <= 7; dx++)
                {
                    int x = left + dx, y = top + dy;
                    if (x < 0 || x >= size || y < 0 || y >= size) continue;
                    int dist = Math.Max(Math.Abs(dx - 3), Math.Abs(dy - 3));
                    SetFunc(m, f, x, y, dist != 2 && dist != 4);
                }
            }
        }

        private static void DrawAlignmentPattern(bool[,] m, bool[,] f, int cx, int cy)
        {
            for (int dy = -2; dy <= 2; dy++)
            {
                for (int dx = -2; dx <= 2; dx++)
                {
                    int dist = Math.Max(Math.Abs(dx), Math.Abs(dy));
                    SetFunc(m, f, cx + dx, cy + dy, dist != 1);
                }
            }
        }

        private static byte[] ComputeReedSolomon(byte[] data, int ecCount)
        {
            byte[] gen = BuildGeneratorPoly(ecCount);
            byte[] rem = new byte[ecCount];
            foreach (byte b in data)
            {
                byte factor = (byte)(b ^ rem[0]);
                Buffer.BlockCopy(rem, 1, rem, 0, ecCount - 1);
                rem[ecCount - 1] = 0;
                for (int i = 0; i < ecCount; i++)
                    rem[i] ^= GfMultiply(gen[i], factor);
            }
            return rem;
        }

        private static byte[] BuildGeneratorPoly(int degree)
        {
            byte[] poly = new byte[degree];
            poly[degree - 1] = 1;
            byte root = 1;
            for (int i = 0; i < degree; i++)
            {
                for (int j = 0; j < degree; j++)
                {
                    poly[j] = GfMultiply(poly[j], root);
                    if (j + 1 < degree) poly[j] ^= poly[j + 1];
                }
                root = GfMultiply(root, 2);
            }
            return poly;
        }

        private static byte GfMultiply(byte x, byte y)
        {
            int z = 0;
            for (int i = 7; i >= 0; i--)
            {
                z = (z << 1) ^ ((z >> 7) * 0x11D);
                z ^= ((y >> i) & 1) * x;
            }
            return (byte)z;
        }
    }
}
