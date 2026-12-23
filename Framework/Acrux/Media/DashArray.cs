using System;
using System.Collections.Generic;
using System.Globalization;

namespace Acrux.Media
{
    /// <summary>
    /// Shape.StrokeDashArray (Avalonia's AvaloniaList&lt;double&gt;): dash and gap lengths in turn, in multiples of the
    /// stroke's thickness. Parsed from "4,2" or "4 2".
    /// </summary>
    public sealed class DashArray : List<float>
    {
        public DashArray()
        {
        }

        public DashArray(IEnumerable<float> values)
            : base(values)
        {
        }

        public static DashArray Parse(string value)
        {
            var result = new DashArray();
            if (value == null)
                return result;
            foreach (string part in value.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries))
                result.Add(float.Parse(part, NumberStyles.Float, CultureInfo.InvariantCulture));
            return result;
        }
    }
}
