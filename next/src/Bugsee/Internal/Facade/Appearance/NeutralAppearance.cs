namespace BugseePlugin.Internal.Facade.Appearance
{
    /// <summary>Plain net8.0: there is no native store, nothing is kept.</summary>
    internal sealed class NeutralAppearance : INativeAppearance
    {
        public static NeutralAppearance Instance { get; } = new NeutralAppearance();

        public bool SetColor(string key, int? argb) => false;

        public int? GetColor(string key) => null;

        public bool SetString(string key, string? value) => false;

        public string? GetString(string key) => null;
    }
}
