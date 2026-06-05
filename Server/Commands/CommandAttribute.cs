namespace Server.Commands
{
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
    public sealed class CommandAttribute : Attribute
    {
        public string Name { get; }
        public AdminLevel MinLevel { get; init; } = AdminLevel.Observer;
        public bool RequireGM { get; init; } = true;
        public string Description { get; init; } = "";
        public string Usage { get; init; } = "";
        public CommandAttribute(string name) => Name = name;
    }

    public enum AdminLevel
    {
        Observer = 1,
        Operator = 2,
        Admin = 3,
        SuperAdmin = 4
    }
}
