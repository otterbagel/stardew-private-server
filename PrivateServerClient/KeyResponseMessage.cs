namespace PrivateServerClient
{
    public class KeyResponseMessage
    {
        public Guid? Guid { get; set; }
        public string? FarmName { get; set; }
        public string? Key { get; set; }

        public KeyResponseMessage(Guid guid, string farmName, string key)
        {
            Guid = guid;
            FarmName = farmName;
            Key = key;
        }
    }
}
