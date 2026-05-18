using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace clldongmocuatudong
{
    internal class Program
    {
        // ─── Cấu hình thời gian ban ngày ───────────────────────────────────────────
        static readonly TimeSpan START_DAY = new TimeSpan(18, 0, 0);   // 18:00
        static readonly TimeSpan END_DAY = new TimeSpan(18, 14, 0);  // 18:14

        // ─── Cấu hình cảm biến mưa ─────────────────────────────────────────────────
        const int RAIN_THRESHOLD = 400;  // A7 < 400 => có thể mưa
        const int RAIN_CONFIRM_COUNT = 5;    // Số gói liên tiếp A7 < 400 để xác nhận mưa
        const int RAIN_CONFIRM_SEC = 5;    // Số giây liên tiếp tối thiểu để xác nhận mưa

        // ─── Cấu hình chung ─────────────────────────────────────────────────────────
        const int COMMAND_DELAY_MS = 1000;
        const int PROCESSING_TIMEOUT_S = 60;

        // ─── Đối tượng đọc cổng serial ──────────────────────────────────────────────
        static readonly dongmocuatudong reader = new dongmocuatudong();

        // ─── Bộ lọc mưa: trạng thái nội bộ ─────────────────────────────────────────
        static int rainConsecutiveCount = 0;   // Đếm số gói liên tiếp A7 < 400
        static DateTime? rainStartTime = null; // Thời điểm bắt đầu phát hiện mưa

        // ───────────────────────────────────────────────────────────────────────────

        static void Main(string[] args)
        {
            reader.Connect("COM5");

            string tempStr = "";
            bool processing = false;
            DateTime lastTimeProcessing = DateTime.Now;

            Console.WriteLine("Hệ thống cửa tự động đã khởi động.");

            while (true)
            {
                if (reader.dataBuffer.Count == 0)
                {
                    Thread.Sleep(COMMAND_DELAY_MS);
                    continue;
                }

                // ── Ghép & trích gói JSON ────────────────────────────────────────
                tempStr += reader.dataBuffer.Dequeue();

                int posEnd = tempStr.IndexOf("}");
                if (posEnd < 0) continue;

                int posStart = tempStr.LastIndexOf("{", posEnd);
                posEnd++;

                string packet = tempStr.Substring(posStart, posEnd - posStart);
                tempStr = tempStr.Substring(posEnd);

                DateTime now = DateTime.Now;

                // ── Kiểm tra timeout xử lý lệnh ─────────────────────────────────
                if (processing)
                {
                    if ((now - lastTimeProcessing).TotalSeconds >= PROCESSING_TIMEOUT_S)
                        processing = false;
                    else
                        continue;
                }

                // ── Phân tích trạng thái ─────────────────────────────────────────
                bool isOpen = !(packet.Contains("\"TARGET_X\":0")
                                && packet.Contains("\"TARGET_Y\":0"));
                bool isRaining = ParseRainSensor(packet, now);

                TimeSpan currentTime = now.TimeOfDay;
                bool isDay = currentTime >= START_DAY && currentTime < END_DAY;

                // ── Xử lý 3 tình huống ───────────────────────────────────────────

                // TH1: Ban ngày + đang mưa + cửa mở → đóng cửa
                if (isDay && isRaining && isOpen)
                {
                    SendCloseCommand();
                    Log(packet, now, "BAN NGÀY - MƯA  → Đóng cửa");
                }
                // TH2: Ban ngày + không mưa + cửa đóng → mở cửa
                else if (isDay && !isRaining && !isOpen)
                {
                    SendOpenCommand();
                    Log(packet, now, "BAN NGÀY - NẮNG → Mở cửa");
                }
                // TH3: Ban đêm + cửa mở → đóng cửa
                else if (!isDay && isOpen)
                {
                    SendCloseCommand();
                    Log(packet, now, "BAN ĐÊM         → Đóng cửa");
                }
                else
                {
                    continue;
                }

                processing = true;
                lastTimeProcessing = DateTime.Now;
            }
        }

        // ─── Bộ lọc mưa: kết hợp đếm liên tiếp + thời gian ──────────────────────
        //
        //   Chỉ trả về true khi CẢ HAI điều kiện thỏa:
        //   1. A7 < 400 liên tiếp ít nhất RAIN_CONFIRM_COUNT gói
        //   2. Trạng thái đó kéo dài ít nhất RAIN_CONFIRM_SEC giây
        //
        //   Nếu chỉ có 1 giọt nước rơi vào cảm biến → rainConsecutiveCount reset về 0
        //   ngay ở gói tiếp theo → không bao giờ đủ điều kiện.
        //
        static bool ParseRainSensor(string packet, DateTime now)
        {
            int posA7 = packet.IndexOf("\"A7\":");
            if (posA7 < 0) return false;

            int start = posA7 + 5;
            int end = packet.IndexOf("}", start);
            string a7Str = packet.Substring(start, end - start).Trim();

            if (!int.TryParse(a7Str, out int a7Value)) return false;

            if (a7Value < RAIN_THRESHOLD)
            {
                // Tăng đếm liên tiếp và ghi nhận thời điểm bắt đầu (nếu chưa có)
                if (rainConsecutiveCount==0) rainStartTime = now;
                rainConsecutiveCount++;

                bool enoughCount = rainConsecutiveCount >= RAIN_CONFIRM_COUNT;
                bool enoughDuration = (now - rainStartTime.Value).TotalSeconds >= RAIN_CONFIRM_SEC;

                if (enoughCount && enoughDuration)
                    return true;

                // Chưa đủ — log để dễ debug
                Console.WriteLine($"[Bộ lọc mưa] Gói #{rainConsecutiveCount}, " +
                                  $"thời gian: {(now - rainStartTime.Value).TotalSeconds:F1}s, " +
                                  $"A7={a7Value} — chưa xác nhận");
                return false;
            }
            else
            {
                // Cảm biến khô → reset bộ đếm
                if (rainConsecutiveCount > 0)
                    Console.WriteLine($"[Bộ lọc mưa] Reset — A7={a7Value} >= {RAIN_THRESHOLD}");

                rainConsecutiveCount = 0;
                rainStartTime = null;
                return false;
            }
        }

        // ─── Gửi lệnh đóng cửa ────────────────────────────────────────────────────
        static void SendCloseCommand()
        {
            reader.Send("{\"AXIS\":\"X\",\"SetAngle\":0}");
            Thread.Sleep(COMMAND_DELAY_MS);
            reader.Send("{\"AXIS\":\"Y\",\"SetAngle\":0}");
        }

        // ─── Gửi lệnh mở cửa ──────────────────────────────────────────────────────
        static void SendOpenCommand()
        {
            reader.Send("{\"AXIS\":\"X\",\"SetAngle\":180}");
            Thread.Sleep(COMMAND_DELAY_MS);
            reader.Send("{\"AXIS\":\"Y\",\"SetAngle\":180}");
        }

        // ─── In log ra console ─────────────────────────────────────────────────────
        static void Log(string packet, DateTime time, string message)
        {
            Console.WriteLine($"[{time:HH:mm:ss.fff}] {message}");
            Console.WriteLine($"           Packet: {packet}");
            Console.WriteLine();
        }
    }
}
