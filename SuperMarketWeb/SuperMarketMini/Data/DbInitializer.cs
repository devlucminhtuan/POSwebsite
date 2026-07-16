using Microsoft.EntityFrameworkCore;
using SuperMarketMini.Models;

namespace SuperMarketMini.Data
{
    public static class DbInitializer
    {
        public static async Task SeedAsync(ApplicationDbContext context)
        {
            // Seed Roles
            if (!await context.Roles.AnyAsync())
            {
                var roles = new List<Role>
                {
                    new Role { Name = "Admin", Description = "System Administrator with full access" },
                    new Role { Name = "Manager", Description = "Store Manager" },
                    new Role { Name = "Cashier", Description = "Cashier staff" },
                    new Role { Name = "Warehouse", Description = "Warehouse staff" }
                };
                await context.Roles.AddRangeAsync(roles);
                await context.SaveChangesAsync();
            }

            // Seed Permissions
            if (!await context.Permissions.AnyAsync())
            {
                var permissions = new List<Permission>
                {
                    // User Management
                    new Permission { Code = "users.view", Name = "View Users", Module = "Users" },
                    new Permission { Code = "users.create", Name = "Create Users", Module = "Users" },
                    new Permission { Code = "users.edit", Name = "Edit Users", Module = "Users" },
                    new Permission { Code = "users.delete", Name = "Delete Users", Module = "Users" },

                    // Product Management
                    new Permission { Code = "products.view", Name = "View Products", Module = "Products" },
                    new Permission { Code = "products.create", Name = "Create Products", Module = "Products" },
                    new Permission { Code = "products.edit", Name = "Edit Products", Module = "Products" },
                    new Permission { Code = "products.delete", Name = "Delete Products", Module = "Products" },

                    // Invoice Management
                    new Permission { Code = "invoices.view", Name = "View Invoices", Module = "Invoices" },
                    new Permission { Code = "invoices.create", Name = "Create Invoices", Module = "Invoices" },
                    new Permission { Code = "invoices.edit", Name = "Edit Invoices", Module = "Invoices" },
                    new Permission { Code = "invoices.delete", Name = "Delete Invoices", Module = "Invoices" },

                    // Inventory Management
                    new Permission { Code = "inventory.view", Name = "View Inventory", Module = "Inventory" },
                    new Permission { Code = "inventory.create", Name = "Create Inventory", Module = "Inventory" },
                    new Permission { Code = "inventory.edit", Name = "Edit Inventory", Module = "Inventory" },

                    // Reports
                    new Permission { Code = "reports.view", Name = "View Reports", Module = "Reports" },
                    new Permission { Code = "reports.export", Name = "Export Reports", Module = "Reports" },

                    // Settings
                    new Permission { Code = "settings.view", Name = "View Settings", Module = "Settings" },
                    new Permission { Code = "settings.edit", Name = "Edit Settings", Module = "Settings" },

                    // Categories
                    new Permission { Code = "categories.view", Name = "View Categories", Module = "Categories" },
                    new Permission { Code = "categories.create", Name = "Create Categories", Module = "Categories" },
                    new Permission { Code = "categories.edit", Name = "Edit Categories", Module = "Categories" },
                    new Permission { Code = "categories.delete", Name = "Delete Categories", Module = "Categories" },

                    // Customers
                    new Permission { Code = "customers.view", Name = "View Customers", Module = "Customers" },
                    new Permission { Code = "customers.create", Name = "Create Customers", Module = "Customers" },
                    new Permission { Code = "customers.update", Name = "Update Customers", Module = "Customers" },
                    new Permission { Code = "customers.delete", Name = "Delete Customers", Module = "Customers" },

                    // Suppliers
                    new Permission { Code = "suppliers.view", Name = "View Suppliers", Module = "Suppliers" },
                    new Permission { Code = "suppliers.create", Name = "Create Suppliers", Module = "Suppliers" },
                    new Permission { Code = "suppliers.update", Name = "Update Suppliers", Module = "Suppliers" },
                    new Permission { Code = "suppliers.delete", Name = "Delete Suppliers", Module = "Suppliers" }
                };
                await context.Permissions.AddRangeAsync(permissions);
                await context.SaveChangesAsync();
            }

            // Seed RolePermissions
            if (!await context.RolePermissions.AnyAsync())
            {
                var adminRole = await context.Roles.FirstOrDefaultAsync(r => r.Name == "Admin");
                var managerRole = await context.Roles.FirstOrDefaultAsync(r => r.Name == "Manager");
                var cashierRole = await context.Roles.FirstOrDefaultAsync(r => r.Name == "Cashier");
                var warehouseRole = await context.Roles.FirstOrDefaultAsync(r => r.Name == "Warehouse");

                var allPermissions = await context.Permissions.ToListAsync();

                var rolePermissions = new List<RolePermission>();

                // Admin gets all permissions
                if (adminRole != null)
                {
                    foreach (var perm in allPermissions)
                    {
                        rolePermissions.Add(new RolePermission { RoleId = adminRole.Id, PermissionId = perm.Id });
                    }
                }

                // Manager gets most permissions except user management
                if (managerRole != null)
                {
                    var managerPerms = allPermissions.Where(p => 
                        !p.Code.StartsWith("users.") && 
                        !p.Code.StartsWith("settings.")).ToList();
                    foreach (var perm in managerPerms)
                    {
                        rolePermissions.Add(new RolePermission { RoleId = managerRole.Id, PermissionId = perm.Id });
                    }
                }

                // Cashier gets invoice and product view permissions
                if (cashierRole != null)
                {
                    var cashierPerms = allPermissions.Where(p =>
                        p.Code == "invoices.view" ||
                        p.Code == "invoices.create" ||
                        p.Code == "products.view").ToList();
                    foreach (var perm in cashierPerms)
                    {
                        rolePermissions.Add(new RolePermission { RoleId = cashierRole.Id, PermissionId = perm.Id });
                    }
                }

                // Warehouse gets inventory permissions
                if (warehouseRole != null)
                {
                    var warehousePerms = allPermissions.Where(p =>
                        p.Code.StartsWith("inventory.") ||
                        p.Code == "products.view" ||
                        p.Code == "products.create" ||
                        p.Code == "products.edit").ToList();
                    foreach (var perm in warehousePerms)
                    {
                        rolePermissions.Add(new RolePermission { RoleId = warehouseRole.Id, PermissionId = perm.Id });
                    }
                }

                await context.RolePermissions.AddRangeAsync(rolePermissions);
                await context.SaveChangesAsync();
            }

            // Seed Admin User
            if (!await context.Users.AnyAsync(u => u.Username == "admin"))
            {
                var adminRole = await context.Roles.FirstOrDefaultAsync(r => r.Name == "Admin");

                var adminUser = new User
                {
                    FullName = "System Administrator",
                    Username = "admin",
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword("Admin@123"),
                    Role = "Admin",
                    Phone = "0123456789",
                    IsActive = true,
                    CreatedAt = DateTime.Now
                };

                await context.Users.AddAsync(adminUser);
                await context.SaveChangesAsync();

                // Assign Admin role to admin user
                if (adminRole != null)
                {
                    await context.UserRoles.AddAsync(new UserRole
                    {
                        UserId = adminUser.Id,
                        RoleId = adminRole.Id,
                        AssignedAt = DateTime.Now
                    });
                    await context.SaveChangesAsync();
                }
            }

            // Seed Cashier User (for testing)
            if (!await context.Users.AnyAsync(u => u.Username == "cashier"))
            {
                var cashierRole = await context.Roles.FirstOrDefaultAsync(r => r.Name == "Cashier");

                var cashierUser = new User
                {
                    FullName = "Test Cashier",
                    Username = "cashier",
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword("Cashier@123"),
                    Role = "Cashier",
                    Phone = "0987654321",
                    IsActive = true,
                    CreatedAt = DateTime.Now
                };

                await context.Users.AddAsync(cashierUser);
                await context.SaveChangesAsync();

                if (cashierRole != null)
                {
                    await context.UserRoles.AddAsync(new UserRole
                    {
                        UserId = cashierUser.Id,
                        RoleId = cashierRole.Id,
                        AssignedAt = DateTime.Now
                    });
                    await context.SaveChangesAsync();
                }
            }

            // ✅ FIX: Seed missing Categories permissions for existing databases
            await SeedMissingCategoriesPermissionsAsync(context);

            // ✅ Seed default Payment Account (BIDV - 5020694030)
            await SeedDefaultPaymentAccountAsync(context);
        }

        /// <summary>
        /// Seed tài khoản ngân hàng mặc định cho thanh toán QR
        /// </summary>
        private static async Task SeedDefaultPaymentAccountAsync(ApplicationDbContext context)
        {
            // Kiểm tra xem đã có tài khoản mặc định chưa
            var hasDefaultAccount = await context.PaymentAccounts.AnyAsync(a => a.IsDefault);
            
            if (!hasDefaultAccount)
            {
                // Tạo tài khoản MB mặc định
                var defaultAccount = new PaymentAccount
                {
                    AccountName = "Tài khoản MB",           // Tên hiển thị
                    AccountHolderName = "LUC MINH TUAN",     // Tên chủ TK (in hoa không dấu)
                    AccountNumber = "0828376689",                // Số tài khoản MB của bạn
                    BankName = "MB",                           // Tên ngân hàng
                    BankBin = "970422",                          // Mã BIN của MB
                    BankCode = "BID",                            // Mã ngân hàng
                    IsDefault = true,                            // Đặt làm mặc định
                    IsActive = true,                             // Đang hoạt động
                    Description = "Tài khoản MB nhận thanh toán QR - Số TK: 0828376689",
                    CreatedAt = DateTime.Now
                };

                context.PaymentAccounts.Add(defaultAccount);
                await context.SaveChangesAsync();
                
                Console.WriteLine("[DbInitializer] Đã tạo tài khoản thanh toán mặc định: MB - 0828376689");
            }
        }

        /// <summary>
        /// Seed missing permissions for existing databases
        /// </summary>
        private static async Task SeedMissingCategoriesPermissionsAsync(ApplicationDbContext context)
        {
            // Define all missing permissions
            var missingPermissions = new List<Permission>
            {
                // Categories
                new Permission { Code = "categories.view", Name = "View Categories", Module = "Categories" },
                new Permission { Code = "categories.create", Name = "Create Categories", Module = "Categories" },
                new Permission { Code = "categories.edit", Name = "Edit Categories", Module = "Categories" },
                new Permission { Code = "categories.delete", Name = "Delete Categories", Module = "Categories" },
                // Customers
                new Permission { Code = "customers.view", Name = "View Customers", Module = "Customers" },
                new Permission { Code = "customers.create", Name = "Create Customers", Module = "Customers" },
                new Permission { Code = "customers.update", Name = "Update Customers", Module = "Customers" },
                new Permission { Code = "customers.delete", Name = "Delete Customers", Module = "Customers" },
                // Suppliers
                new Permission { Code = "suppliers.view", Name = "View Suppliers", Module = "Suppliers" },
                new Permission { Code = "suppliers.create", Name = "Create Suppliers", Module = "Suppliers" },
                new Permission { Code = "suppliers.update", Name = "Update Suppliers", Module = "Suppliers" },
                new Permission { Code = "suppliers.delete", Name = "Delete Suppliers", Module = "Suppliers" }
            };

            bool addedAny = false;
            foreach (var perm in missingPermissions)
            {
                if (!await context.Permissions.AnyAsync(p => p.Code == perm.Code))
                {
                    await context.Permissions.AddAsync(perm);
                    addedAny = true;
                }
            }

            if (addedAny)
            {
                await context.SaveChangesAsync();
                Console.WriteLine("[DbInitializer] Added missing permissions");
            }

            // Assign all permissions to Admin role
            var adminRole = await context.Roles.FirstOrDefaultAsync(r => r.Name == "Admin");
            if (adminRole != null)
            {
                var allPerms = await context.Permissions.ToListAsync();

                foreach (var perm in allPerms)
                {
                    var exists = await context.RolePermissions
                        .AnyAsync(rp => rp.RoleId == adminRole.Id && rp.PermissionId == perm.Id);
                    
                    if (!exists)
                    {
                        await context.RolePermissions.AddAsync(new RolePermission
                        {
                            RoleId = adminRole.Id,
                            PermissionId = perm.Id
                        });
                        addedAny = true;
                    }
                }

                if (addedAny)
                {
                    await context.SaveChangesAsync();
                    Console.WriteLine("[DbInitializer] Assigned all permissions to Admin role");
                }
            }
        }
    }
}