using Microsoft.EntityFrameworkCore;
using SuperMarketMini.Models;
using Microsoft.AspNetCore.Http;
using System.Security.Claims;

namespace SuperMarketMini.Data
{
    public class ApplicationDbContext : DbContext
    {
        private readonly IHttpContextAccessor _httpContextAccessor;

        public ApplicationDbContext(
            DbContextOptions<ApplicationDbContext> options,
            IHttpContextAccessor httpContextAccessor)
            : base(options)
        {
            _httpContextAccessor = httpContextAccessor;
        }

        public DbSet<User> Users { get; set; }
        public DbSet<Role> Roles { get; set; }
        public DbSet<Permission> Permissions { get; set; }
        public DbSet<UserRole> UserRoles { get; set; }
        public DbSet<RolePermission> RolePermissions { get; set; }
        public DbSet<Category> Categories { get; set; }
        public DbSet<Product> Products { get; set; }
        public DbSet<Inventory> Inventories { get; set; }
        public DbSet<InventoryLog> InventoryLogs { get; set; }
        public DbSet<Supplier> Suppliers { get; set; }
        public DbSet<PurchaseOrder> PurchaseOrders { get; set; }
        public DbSet<PurchaseOrderItem> PurchaseOrderItems { get; set; }
        public DbSet<Customer> Customers { get; set; }
        public DbSet<Shift> Shifts { get; set; }
        public DbSet<Invoice> Invoices { get; set; }
        public DbSet<InvoiceItem> InvoiceItems { get; set; }
        public DbSet<AuditLog> AuditLogs { get; set; }
        public DbSet<PaymentAccount> PaymentAccounts { get; set; }
        public DbSet<QRPaymentLog> QRPaymentLogs { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // User constraints
            modelBuilder.Entity<User>().HasIndex(u => u.Username).IsUnique();
            modelBuilder.Entity<User>().ToTable(t => t.HasCheckConstraint("CK_Users_Role", "[Role] IN ('Admin', 'Manager', 'Cashier', 'Warehouse')"));

            // Role & Permission constraints
            modelBuilder.Entity<Role>().HasIndex(r => r.Name).IsUnique();
            modelBuilder.Entity<Permission>().HasIndex(p => p.Code).IsUnique();
            modelBuilder.Entity<UserRole>().HasIndex(ur => new { ur.UserId, ur.RoleId }).IsUnique();
            modelBuilder.Entity<RolePermission>().HasIndex(rp => new { rp.RoleId, rp.PermissionId }).IsUnique();

            // Product constraints
            modelBuilder.Entity<Product>().HasIndex(p => p.Barcode).IsUnique();

            // Explicit table mapping
            modelBuilder.Entity<Inventory>().ToTable("Inventory");
            modelBuilder.Entity<PurchaseOrder>().ToTable("PurchaseOrders");
            modelBuilder.Entity<PurchaseOrderItem>().ToTable("PurchaseOrderItems");
            modelBuilder.Entity<Inventory>().HasIndex(i => i.ProductId).IsUnique();

            modelBuilder.Entity<Category>().HasOne(c => c.Parent).WithMany(c => c.Children).HasForeignKey(c => c.ParentId).OnDelete(DeleteBehavior.Restrict);

            // Computed columns
            modelBuilder.Entity<Invoice>().Property(i => i.InvoiceNo).HasComputedColumnSql("'INV'+right('00000'+CONVERT([varchar],[Id]),(5))", stored: true);
            modelBuilder.Entity<InvoiceItem>().Property(ii => ii.LineTotal).HasComputedColumnSql("[Quantity]*[UnitPrice]", stored: true);
            modelBuilder.Entity<PurchaseOrderItem>().Property(poi => poi.LineTotal).HasComputedColumnSql("[Quantity]*[UnitCost]", stored: true);

            // Seed default roles
            modelBuilder.Entity<Role>().HasData(
                new Role { Id = 1, Name = "Admin", Description = "System Administrator", CreatedAt = DateTime.Now },
                new Role { Id = 2, Name = "Manager", Description = "Store Manager", CreatedAt = DateTime.Now },
                new Role { Id = 3, Name = "Cashier", Description = "Cashier Staff", CreatedAt = DateTime.Now },
                new Role { Id = 4, Name = "Warehouse", Description = "Warehouse Staff", CreatedAt = DateTime.Now }
            );

            // Seed admin
            modelBuilder.Entity<User>().HasData(
                new User { Id = 1, FullName = "System Admin", Username = "admin", PasswordHash = "$2a$11$vpZkVuh4SYz8/qZMwI0DaeNQ0ogY8Kglc01DwAiWwXKF3HtPKpK9a", Role = "Admin", IsActive = true, CreatedAt = DateTime.Now }
            );

            for (int i = 1; i <= 27; i++)
            {
                modelBuilder.Entity<RolePermission>().HasData(new RolePermission { Id = i, RoleId = 1, PermissionId = i, GrantedAt = DateTime.Now });
            }
            modelBuilder.Entity<UserRole>().HasData(new UserRole { Id = 1, UserId = 1, RoleId = 1, AssignedAt = DateTime.Now });
        }

        // ==================== Audit Logs Logic ====================
        public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            var auditEntries = OnBeforeSaveChanges();
            var result = await base.SaveChangesAsync(cancellationToken);
            await OnAfterSaveChanges(auditEntries);
            return result;
        }

        private List<AuditEntry> OnBeforeSaveChanges()
        {
            ChangeTracker.DetectChanges();
            var auditEntries = new List<AuditEntry>();
            
            // Lấy UserId từ Claims (Thử nhiều key phổ biến)
            int? currentUserId = null;
            var user = _httpContextAccessor?.HttpContext?.User;
            var userIdClaim = user?.FindFirst("UserId")?.Value 
                            ?? user?.FindFirst(ClaimTypes.NameIdentifier)?.Value
                            ?? user?.FindFirst("id")?.Value;

            if (int.TryParse(userIdClaim, out int id)) currentUserId = id;
            
            string? ipAddress = _httpContextAccessor?.HttpContext?.Connection?.RemoteIpAddress?.ToString();

            foreach (var entry in ChangeTracker.Entries())
            {
                if (entry.Entity is AuditLog || entry.State == EntityState.Detached || entry.State == EntityState.Unchanged)
                    continue;

                var auditEntry = new AuditEntry(entry)
                {
                    TableName = entry.Entity.GetType().Name,
                    UserId = currentUserId,
                    IpAddress = ipAddress
                };
                auditEntries.Add(auditEntry);

                foreach (var property in entry.Properties)
                {
                    string propertyName = property.Metadata.Name;
                    if (property.Metadata.IsPrimaryKey())
                    {
                        auditEntry.KeyValues[propertyName] = property.CurrentValue;
                        continue;
                    }

                    switch (entry.State)
                    {
                        case EntityState.Added:
                            auditEntry.AuditType = "CREATE";
                            auditEntry.NewValues[propertyName] = property.CurrentValue;
                            break;

                        case EntityState.Deleted:
                            auditEntry.AuditType = "DELETE";
                            auditEntry.OldValues[propertyName] = property.OriginalValue;
                            break;

                        case EntityState.Modified:
                            // Kiểm tra nếu là Soft Delete (Cập nhật DeletedAt)
                            if (propertyName == "DeletedAt" && property.IsModified && property.CurrentValue != null)
                            {
                                auditEntry.AuditType = "DELETE";
                            }
                            else if (property.IsModified)
                            {
                                if (string.IsNullOrEmpty(auditEntry.AuditType)) auditEntry.AuditType = "UPDATE";
                                auditEntry.OldValues[propertyName] = property.OriginalValue;
                                auditEntry.NewValues[propertyName] = property.CurrentValue;
                            }
                            break;
                    }
                }
            }

            foreach (var auditEntry in auditEntries.Where(_ => !_.HasTemporaryProperties))
            {
                AuditLogs.Add(auditEntry.ToAuditLog());
            }

            return auditEntries.Where(_ => _.HasTemporaryProperties).ToList();
        }

        private Task OnAfterSaveChanges(List<AuditEntry> auditEntries)
        {
            if (auditEntries == null || auditEntries.Count == 0) return Task.CompletedTask;

            foreach (var auditEntry in auditEntries)
            {
                foreach (var prop in auditEntry.TemporaryProperties)
                {
                    if (prop.Metadata.IsPrimaryKey()) auditEntry.KeyValues[prop.Metadata.Name] = prop.CurrentValue;
                    else auditEntry.NewValues[prop.Metadata.Name] = prop.CurrentValue;
                }
                AuditLogs.Add(auditEntry.ToAuditLog());
            }

            return base.SaveChangesAsync();
        }
    }

    public class AuditEntry
    {
        public AuditEntry(Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry entry) { Entry = entry; }
        public Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry Entry { get; }
        public string TableName { get; set; } = string.Empty;
        public int? UserId { get; set; }
        public string? IpAddress { get; set; }
        public Dictionary<string, object?> KeyValues { get; } = new Dictionary<string, object?>();
        public Dictionary<string, object?> OldValues { get; } = new Dictionary<string, object?>();
        public Dictionary<string, object?> NewValues { get; } = new Dictionary<string, object?>();
        public List<Microsoft.EntityFrameworkCore.ChangeTracking.PropertyEntry> TemporaryProperties { get; } = new List<Microsoft.EntityFrameworkCore.ChangeTracking.PropertyEntry>();
        public string AuditType { get; set; } = string.Empty;
        public bool HasTemporaryProperties => TemporaryProperties.Any();

        public AuditLog ToAuditLog()
        {
            var audit = new AuditLog
            {
                TableName = TableName,
                UserId = UserId,
                IpAddress = IpAddress,
                CreatedAt = DateTime.Now,
                Action = string.IsNullOrEmpty(AuditType) ? "UPDATE" : AuditType,
                RecordId = KeyValues.Count > 0 ? Convert.ToInt32(KeyValues.Values.First()) : 0,
                OldValue = OldValues.Count == 0 ? null : System.Text.Json.JsonSerializer.Serialize(OldValues),
                NewValue = NewValues.Count == 0 ? null : System.Text.Json.JsonSerializer.Serialize(NewValues)
            };
            return audit;
        }
    }
}
