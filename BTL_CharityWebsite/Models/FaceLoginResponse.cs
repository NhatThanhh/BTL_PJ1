using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace BTL_CharityWebsite.Models
{
    public class FaceLoginResponse
    {
        public bool success { get; set; }
        public int? MaND { get; set; }
        public string Username { get; set; }
        public double? distance { get; set; }
        public string message { get; set; }
    }
}