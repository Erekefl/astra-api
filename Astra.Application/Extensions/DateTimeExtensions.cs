using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Astra.Application.Extensions
{
    public static class DateTimeExtensions
    {
        public static string ToStringUtc(this DateTime time)
        {
            var utcTime = time.ToUniversalTime();
            return $"DateTime({utcTime.Ticks}, DateTimeKind.Utc)";
        }
    }
}
