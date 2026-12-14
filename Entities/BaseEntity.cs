using static Inventory_Management_System.Entities.Common.EntityConstant;

namespace Inventory_Management_System.Entities
{
    public class BaseEntity
    {
        public int Id { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpDatedAt { get; set; }

        // Who created / last changed the row (user id). Null for rows made by the system,
        // e.g. the seeder, or rows that existed before this was added.
        // Filled automatically by AppDbContext.SaveChanges from the logged-in user.
        public int? CreatedById { get; set; }
        public int? UpdatedById { get; set; }

        // Which tenant (organization) this row belongs to.
        // Null = not yet assigned / platform-global row (e.g. SuperAdmin-owned, or a table
        // that is shared by all tenants). For tenant-owned business tables this is filled
        // automatically on save (see AppDbContext.StampTenant) and made required after backfill.
        // It is nullable here so a single column fits every table; AppDbContext decides which
        // tables are actually tenant-scoped (filtered + FK) and which stay global.
        public Guid? TenantId { get; set; }

        // See EntityStatus: 0 = Active, 1 = InActive, 2 = Deleted.
        public int IsActive { get; set; } = (int)EntityStatus.Active;

        public void Active()
        {
            IsActive = (int)EntityStatus.Active;
        }
        public void InActive()
        {
            IsActive = (int)EntityStatus.InActive;
        }
        public void Delete()
        {
            IsActive = (int)EntityStatus.Deleted;
        }
    }
}
