/*
 * Fixed version-4/L byte-mode QR encoder, adapted from Project Nayuki's
 * QR Code generator (https://www.nayuki.io/page/qr-code-generator-library).
 * Copyright (c) Project Nayuki. MIT License:
 * Permission is hereby granted, free of charge, to any person obtaining a copy
 * of this software and associated documentation files (the "Software"), to deal
 * in the Software without restriction, including without limitation the rights
 * to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies
 * of the Software, and to permit persons to whom the Software is furnished to
 * do so, subject to the following conditions:
 * The above copyright notice and this permission notice shall be included in
 * all copies or substantial portions of the Software.
 * THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
 * IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
 * FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
 * AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
 * LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
 * OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN
 * THE SOFTWARE.
 */
using System;
using System.Collections.Generic;
using System.Text;

namespace Sawada.Cordex.ScreenShare
{
    // No Unity dependency: the returned grid uses top-left coordinates [x, y].
    // IPv4 viewer URLs fit within the 78-byte payload limit.
    public sealed class SCREEN_SHARE_QR
    {
        public const int SIZE = 33;
        private const int DATA_COUNT = 80;
        private const int ECC_COUNT = 20;
        private readonly bool[,] m_modules = new bool[SIZE, SIZE];
        private readonly bool[,] m_reserved = new bool[SIZE, SIZE];

        public static bool[,] Encode(string text)
        {
            var payload = Encoding.UTF8.GetBytes(text);
            if (payload.Length > 78) throw new ArgumentException("QR URL must fit in 78 UTF-8 bytes.");
            var bits = new List<bool>();
            AppendBits(bits, 4, 4); // Byte mode.
            AppendBits(bits, payload.Length, 8);
            foreach (byte value in payload) AppendBits(bits, value, 8);
            AppendBits(bits, 0, Math.Min(4, DATA_COUNT * 8 - bits.Count));
            while (bits.Count % 8 != 0) bits.Add(false);
            var data = new byte[DATA_COUNT];
            int count = bits.Count / 8;
            for (int index = 0; index < bits.Count; index++)
                if (bits[index]) data[index / 8] |= (byte)(1 << (7 - index % 8));
            for (int index = count; index < DATA_COUNT; index++)
                data[index] = (byte)((index - count) % 2 == 0 ? 0xec : 0x11);

            var codewords = new byte[DATA_COUNT + ECC_COUNT];
            Array.Copy(data, codewords, DATA_COUNT);
            Array.Copy(CalculateRemainder(data), 0, codewords, DATA_COUNT, ECC_COUNT);
            var qr = new SCREEN_SHARE_QR();
            qr.DrawPatterns();
            qr.DrawData(codewords);
            return qr.m_modules;
        }

        private static void AppendBits(List<bool> bits, int value, int count)
        {
            for (int bit = count - 1; bit >= 0; bit--) bits.Add(((value >> bit) & 1) != 0);
        }

        private static byte Multiply(int left, int right)
        {
            int product = 0;
            for (int bit = 7; bit >= 0; bit--)
            {
                product = (product << 1) ^ ((product >> 7) * 0x11d);
                product ^= ((right >> bit) & 1) * left;
            }
            return (byte)product;
        }

        private static byte[] CalculateRemainder(byte[] data)
        {
            var divisor = new byte[ECC_COUNT];
            divisor[ECC_COUNT - 1] = 1;
            byte root = 1;
            for (int index = 0; index < ECC_COUNT; index++)
            {
                for (int term = 0; term < ECC_COUNT; term++)
                {
                    divisor[term] = Multiply(divisor[term], root);
                    if (term + 1 < ECC_COUNT) divisor[term] ^= divisor[term + 1];
                }
                root = Multiply(root, 2);
            }
            var remainder = new byte[ECC_COUNT];
            foreach (byte value in data)
            {
                byte factor = (byte)(value ^ remainder[0]);
                Array.Copy(remainder, 1, remainder, 0, ECC_COUNT - 1);
                remainder[ECC_COUNT - 1] = 0;
                for (int index = 0; index < ECC_COUNT; index++)
                    remainder[index] ^= Multiply(divisor[index], factor);
            }
            return remainder;
        }

        private void SetPattern(int x, int y, bool darkFlag)
        {
            m_modules[x, y] = darkFlag;
            m_reserved[x, y] = true;
        }

        private void DrawFinder(int centerX, int centerY)
        {
            for (int offsetY = -4; offsetY <= 4; offsetY++)
                for (int offsetX = -4; offsetX <= 4; offsetX++)
                {
                    int x = centerX + offsetX, y = centerY + offsetY;
                    if (x < 0 || x >= SIZE || y < 0 || y >= SIZE) continue;
                    int distance = Math.Max(Math.Abs(offsetX), Math.Abs(offsetY));
                    SetPattern(x, y, distance != 2 && distance != 4);
                }
        }

        private void DrawPatterns()
        {
            for (int index = 0; index < SIZE; index++)
            {
                SetPattern(6, index, index % 2 == 0);
                SetPattern(index, 6, index % 2 == 0);
            }
            DrawFinder(3, 3);
            DrawFinder(SIZE - 4, 3);
            DrawFinder(3, SIZE - 4);
            for (int offsetY = -2; offsetY <= 2; offsetY++)
                for (int offsetX = -2; offsetX <= 2; offsetX++)
                    SetPattern(26 + offsetX, 26 + offsetY,
                        Math.Max(Math.Abs(offsetX), Math.Abs(offsetY)) != 1);

            // Error correction L, mask 0; BCH-protected format word.
            const int FORMAT = 0x77c4;
            for (int index = 0; index <= 5; index++) SetPattern(8, index, ((FORMAT >> index) & 1) != 0);
            SetPattern(8, 7, ((FORMAT >> 6) & 1) != 0);
            SetPattern(8, 8, ((FORMAT >> 7) & 1) != 0);
            SetPattern(7, 8, ((FORMAT >> 8) & 1) != 0);
            for (int index = 9; index < 15; index++) SetPattern(14 - index, 8, ((FORMAT >> index) & 1) != 0);
            for (int index = 0; index < 8; index++) SetPattern(SIZE - 1 - index, 8, ((FORMAT >> index) & 1) != 0);
            for (int index = 8; index < 15; index++) SetPattern(8, SIZE - 15 + index, ((FORMAT >> index) & 1) != 0);
            SetPattern(8, SIZE - 8, true);
        }

        private void DrawData(byte[] codewords)
        {
            int bit = 0;
            for (int right = SIZE - 1; right >= 1; right -= 2)
            {
                if (right == 6) right = 5;
                for (int vertical = 0; vertical < SIZE; vertical++)
                    for (int column = 0; column < 2; column++)
                    {
                        int x = right - column;
                        int y = ((right + 1) & 2) == 0 ? SIZE - 1 - vertical : vertical;
                        if (m_reserved[x, y]) continue;
                        bool darkFlag = bit < codewords.Length * 8 &&
                            ((codewords[bit / 8] >> (7 - bit % 8)) & 1) != 0;
                        m_modules[x, y] = darkFlag ^ ((x + y) % 2 == 0);
                        bit++;
                    }
            }
        }
    }
}
