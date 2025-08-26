namespace Astra.Core.Entities
{

    public class LockedChats : BaseEntity
    {
        public Guid ProjectId { get; set; }
        public List<string> Ids { get; set; } = new();

    }
}