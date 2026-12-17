using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;

namespace ClientStudent
{
    public class JsonExceptions
    {
        public IPAddress id { get; set; }
        public string message { get; set; } = "";
        public DateTime time { get; set; }
    }
}
