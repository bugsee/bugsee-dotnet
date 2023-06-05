using System;


namespace BugseePlugin.Symbols.Formats.Bsf
{
    internal sealed class BsfMethod : IComparable<BsfMethod>
    {
        public int Token { get; set; }
        public string Name { get; set; }

        public int CompareTo(BsfMethod other)
        {
            if (Token != 0 && other.Token != 0)
            {
                return Token - other.Token;
            }

            return string.Compare(this.Name, other.Name, StringComparison.Ordinal);
        }
    }
}
