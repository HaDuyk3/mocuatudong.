using System;
using System.Collections.Generic;
using System.IO.Ports;
using System.Linq;
using System.Text;

namespace clldongmocuatudong
{
    public class dongmocuatudong
    {
        private SerialPort serial;

        private byte[] buffer = new byte[4096];
        public Queue<string> dataBuffer = new Queue<string>();
   


        public void Connect(string portName)
        {
            serial = new SerialPort();

            serial.PortName = portName;
            serial.BaudRate = 115200;
            serial.DataBits = 8;
            serial.Parity = Parity.None;
            serial.StopBits = StopBits.One;

            serial.DataReceived += Serial_DataReceived;

            serial.Open();
           
        }

        private void Serial_DataReceived(object sender,
            SerialDataReceivedEventArgs e)
        {
            int data = serial.Read(buffer,0,4096);
            dataBuffer.Enqueue(UTF8Encoding.UTF8.GetString(buffer, 0, data));
            
        }

      
        public void Send(string b)
        {
            if (serial != null && serial.IsOpen)
            {
                byte[] bytesToSend = Encoding.UTF8.GetBytes(b+"\n");
                serial.Write(bytesToSend,0,bytesToSend.Length);

                Console.WriteLine("Da gui va khong loi: " + b);
            }
        }
    }
}