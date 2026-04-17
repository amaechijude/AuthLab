namespace AuthLab.Common.Entities;

public sealed class Role
{
    public Guid Id { get; init; }
    public string Name { get; set; } = string.Empty;
    public DateTimeOffset CreateAt { get; init; }
    public ICollection<User> Users { get; set; } = [];

    public static Role Create(string name)
    {
        return new Role
        {
            Id = Guid.CreateVersion7(),
            Name = name,
            CreateAt = DateTimeOffset.UtcNow,
        };
    }
}
