using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace clldongmocuatudong
{
    internal class Program
    {
        static  dongmocuatudong reader = new dongmocuatudong();
        static void Main(string[] args)
        {
            string tempStr = "";
            bool processing = false;
            DateTime lastTimeProcessing = DateTime.Now;
            reader.Connect("COM5");
            TimeSpan startDay = new TimeSpan(18, 0, 0);  
            TimeSpan endDay = new TimeSpan(18, 14, 0);   
            while (true)
            {
                if (reader.dataBuffer.Count > 0)
                {
                    tempStr += reader.dataBuffer.Dequeue();
                    int posEnd = tempStr.IndexOf("}");
                    if (posEnd < 0) continue;
                    {
                        int posStart = tempStr.LastIndexOf("{", posEnd);
                        posEnd++;
                        string completed = tempStr.Substring(posStart, posEnd - posStart);
                        DateTime now = DateTime.Now;
                        // lệnh trangj thái;
                        //Console.WriteLine("Received: " + completed + "       Time:" + now.ToString("HH:mm:ss.fff"));
                        tempStr = tempStr.Substring(posEnd);



                        //Boolean thời gian mở lệnh; = 15 giây;=> vẫn check nhưng nếu đang lệnh thì không hoạt động 
                        if (processing)
                        {
                            TimeSpan elapsed = DateTime.Now - lastTimeProcessing;
                            //Console.WriteLine("dang tien trinh ko lam, Time:" + now.ToString("HH: mm:ss.fff"));
                            if (elapsed.TotalSeconds >= 15) { processing = false;}
                        }
                        else
                        {   //cắt trạng thái cửa mở-đóng:(mở-status=true, đóng-status=false)
                            bool statusOpen = !(completed.Contains("\"TARGET_X\":0") && completed.Contains("\"TARGET_Y\":0"));
                            //cắt trạng thái mưa: A7 < 400 => mưa; A7 >= 400 => không mưa
                            bool isRaining = false;
                            int posA7 = completed.IndexOf("\"A7\":");
                            if (posA7 >= 0)
                            {
                                int start = posA7 + 5; // bỏ qua "A7":
                                int end = completed.IndexOf("}", start);
                                string a7Str = completed.Substring(start, end - start).Trim();
                                int a7Value = int.Parse(a7Str);

                                isRaining = a7Value < 400;
                            }
                            //cắt thời gian: giờ >= startDay hoặc < endDay => ban đêm; ngược lại ban ngày
                            TimeSpan currentTime = now.TimeOfDay;
                            bool isDay = currentTime >= startDay && currentTime < endDay;
                            /* mở điện:đóng cửa
                             * 3 trường hợp: cần xử lý:
                             * 1: sáng startDay-endDay+mưa+bị mở -> đóng(bị mở)
                             * 2: sáng startDay-endDay+ko mưa+đóng-> mở;
                             * 3: tối endDay-startDay(cửa mở)-> đóng;
                            */

                            //TH1:
                            if (isDay && isRaining && statusOpen)
                            {
                                reader.Send("{\"AXIS\":\"X\",\"SetAngle\":0}");
                                Thread.Sleep(1000);
                                reader.Send("{\"AXIS\":\"Y\",\"SetAngle\":0}");
                                processing = true;// đang xử lý lệnh
                                Console.WriteLine("Received: " + completed + "       Time:" + now.ToString("HH:mm:ss.fff"));
                                Console.WriteLine("Ngay mua khoa");
                                //sửa lại thời gian lastTimeProcessing để tránh hỏng máy:
                                lastTimeProcessing = DateTime.Now;
                            }
                            //TH2:
                            if (isDay && !isRaining && !statusOpen)
                            {
                                reader.Send("{\"AXIS\":\"X\",\"SetAngle\":180}");
                                Thread.Sleep(1000);
                                reader.Send("{\"AXIS\":\"Y\",\"SetAngle\":180}");
                                processing = true;// đang xử lý lệnh
                                Console.WriteLine("Received: " + completed + "       Time:" + now.ToString("HH:mm:ss.fff"));
                                Console.WriteLine("Ngay nang mo");
                                //sửa lại thời gian lastTimeProcessing để tránh hỏng máy:
                                lastTimeProcessing = DateTime.Now;
                            }
                            //TH3:
                            if ((!isDay) && statusOpen)
                            {
                                reader.Send("{\"AXIS\":\"X\",\"SetAngle\":0}");
                                Thread.Sleep(1000);
                                reader.Send("{\"AXIS\":\"Y\",\"SetAngle\":0}");
                                processing = true;// đang xử lý lệnh
                                Console.WriteLine("Received: " + completed + "       Time:" + now.ToString("HH:mm:ss.fff"));
                                Console.WriteLine("Ban dem khóa");
                                //sửa lại thời gian lastTimeProcessing để tránh hỏng máy:
                                lastTimeProcessing = DateTime.Now;
                            }
                        }
                    }
                }
                else Thread.Sleep(1000);
            }
        }
    }
}
