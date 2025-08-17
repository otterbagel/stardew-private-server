namespace PrivateServerClient
{
    public class KeyRequestMessage
    {
        public Guid? Guid { get; set; }
        public string? FarmName { get; set; }

        public KeyRequestMessage(Guid guid, string farmName)
        {
            Guid = guid;
            FarmName = farmName;
        }
    }
}
