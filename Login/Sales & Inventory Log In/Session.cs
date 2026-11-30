namespace Sales___Inventory_Log_In
{
    public static class Session
    {
        public static string Username;
        public static string Role;
        public static string FullName;

        public static string DisplayName
        {
            get { return string.IsNullOrWhiteSpace(FullName) ? Username : FullName; }
        }
    }
}
