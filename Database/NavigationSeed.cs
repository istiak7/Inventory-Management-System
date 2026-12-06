using Inventory_Management_System.Entities;
using Microsoft.EntityFrameworkCore;

namespace Inventory_Management_System.Database
{
    // The first menu tree, written once when the Modules table is empty. After that the menus
    // belong to the admins (System Setup -> Module / Submodule / Menu) and are never overwritten.
    // Icons are lucide icon names; the frontend maps them to components.
    public static class NavigationSeed
    {
        private const string InventoryModuleName = "Inventory";
        private const string PosSubmoduleName = "POS";
        private const string PosRoute = "/pos";
        private const string PosSettingsRoute = "/pos-settings";
        private const string PosSubmoduleSeedName = "MenuModule.PosInInventory";
        private const string PosSettingsSeedName = "MenuModule.PosSettingsInAdmin";
        private const string AdminModuleName = "Admin Panel";
        private const string ConfigurationFolderName = "Configuration";

        private sealed record Item(
            string Name,
            string Route = "",
            string Icon = "",
            string Permission = "",
            Item[]? Children = null);

        private static Item Page(string name, string route, string icon, string permission = "") =>
            new(name, route, icon, permission);

        private static Item Folder(string name, string icon, params Item[] children) =>
            new(name, Icon: icon, Children: children);

        // One entry per submodule; entries with the same module name share that module. A module
        // with two or more submodules shows them as a switch in the header (Operations | POS).
        private static readonly (string Module, string Icon, string Submodule, Item[] Menus)[] Tree =
        [
            (InventoryModuleName, "Boxes", "Operations",
            [
                Folder("General", "",
                    Page("Dashboard", "/dashboard", "LayoutDashboard", "dashboard.view")),
                Folder("Catalog", "",
                    Page("Products", "/products", "Package", "products.view"),
                    Page("Product Variants", "/products/variants", "Boxes", "products.view"),
                    Page("Categories", "/categories", "Tags", "products.view"),
                    Page("Brands", "/brands", "Tag", "products.view"),
                    Page("Unit of Measurement", "/units-of-measure", "Ruler", "products.view"),
                    Page("Print Barcode", "/barcode-labels", "Barcode", "products.view")),
                Folder("Operations", "",
                    Folder("Purchasing", "ShoppingCart",
                        Page("Purchase", "/purchases", "", "purchases.view"),
                        // The supplier ledger is a tab of the Purchase page (MenuActionSeed.PageMerges).
                        Page("Suppliers", "/suppliers", "", "suppliers.view")),
                    Folder("Sales", "Receipt",
                        Page("Sales", "/sales", "", "sales.view"),
                        Page("Price Quotation", "/quotations", "", "sales.view"),
                        Page("Customers", "/customers", "", "customers.view"),
                        Page("Customer Ledger", "/customers/ledger", "", "customers.view")),
                    Folder("Accounts", "Wallet",
                        Page("Supplier Account", "/suppliers/accounts", "", "suppliers.view"),
                        Page("Customer Account", "/customers/accounts", "", "customers.view")),
                    // The Office Expense endpoints have no permission, so neither do their menus.
                    Folder("Office Expense", "HandCoins",
                        Page("Expenses", "/office-expenses", ""),
                        Page("Expense Categories", "/office-expenses/categories", ""))),
                Folder("After Sales", "",
                    Folder("Warranty", "BadgeCheck",
                        Page("Warranty Lookup", "/warranty", "", "warranty.view"),
                        Page("Warranty Claims", "/warranty/claims", "", "warranty.view"))),
                Folder("Stock", "",
                    Page("Inventory", "/inventory", "Boxes", "inventory.view"),
                    Page("Warehouses", "/warehouses", "Warehouse", "branches.view"),
                    Folder("Stock Transfers", "ArrowLeftRight",
                        Page("New Transfer", "/transfers/new", "", "transfers.manage"),
                        Page("All Transfers", "/transfers", "", "transfers.view"))),
                Folder("Insights", "",
                    Folder("Reports", "BarChart3",
                        Page("Report Center", "/reports", "", "reports.view"),
                        Page("Party Ledger", "/reports/ledger", "", "reports.view"),
                        Page("Customer Sales", "/reports/party-sales", "", "reports.view"),
                        Page("Due List", "/reports/due-list", "", "reports.view"),
                        Page("Supplier Purchases", "/reports/party-purchase", "", "reports.view"),
                        Page("Payments", "/reports/payments", "", "reports.view"),
                        Page("Office Expenses", "/reports/expenses", "", "reports.view"),
                        Page("Stock Movement", "/reports/stock", "", "reports.view"))),
                Folder("Data Upload", "",
                    Page("Data Upload", "/data-upload", "FileUp")),
            ]),
            // The till is its own part of Inventory: a cashier opens it and sees nothing else.
            (InventoryModuleName, "Boxes", PosSubmoduleName,
            [
                Page("POS", PosRoute, "Store", "sales.view"),
            ]),
            (AdminModuleName, "ShieldCheck", "Administration",
            [
                // "admin" = admins only (no permission grants it).
                Folder("System Setup", "",
                    Page("Module", "/module", "Boxes", "admin"),
                    Page("Submodule", "/submodule", "Layers", "admin"),
                    Page("Menu", "/menu", "ListTree", "admin"),
                    Page("Menu Action", "/menu-action", "MousePointerClick", "admin")),
                Folder(ConfigurationFolderName, "",
                    Page("Company Setup", "/company-setup", "Building2", "admin"),
                    Page("POS Settings", PosSettingsRoute, "Settings", "admin"),
                    Page("Barcode & Label Settings", "/barcode-settings", "ScanBarcode", "admin")),
                Folder("System", "",
                    Page("Users & Roles", "/users", "ShieldCheck", "admin"),
                    Page("Settings", "/settings", "Settings")),
            ]),
        ];

        public static async Task SeedAsync(AppDbContext db, CancellationToken cancellationToken)
        {
            if (await db.AppModules.AnyAsync(cancellationToken)) return;

            var modules = new List<AppModule>();
            foreach (var (moduleName, icon, submoduleName, menus) in Tree)
            {
                var module = modules.FirstOrDefault(m => m.Name == moduleName);
                if (module == null)
                {
                    module = new AppModule { Name = moduleName, Icon = icon, DisplayOrder = modules.Count + 1 };
                    modules.Add(module);
                    db.AppModules.Add(module);
                }

                var submodule = new AppSubmodule { Name = submoduleName, DisplayOrder = module.Submodules.Count + 1, Module = module };
                module.Submodules.Add(submodule);

                for (var i = 0; i < menus.Length; i++)
                    submodule.Menus.Add(ToMenu(menus[i], i + 1, submodule, null));
            }

            await db.SaveChangesAsync(cancellationToken);
        }

        // POS is a submodule of Inventory, beside Operations (the header's "Operations | POS"
        // switch), not a module of its own. A database where the POS page is anywhere else (its
        // own "POS" module, or under Sales on the oldest ones) gets it moved, once (SeedHistory).
        // The menu keeps its id, so its actions and every role's grants stay. The module the page
        // leaves is removed when nothing else is left in it.
        public static async Task MovePosIntoInventoryAsync(AppDbContext db, ILogger logger, CancellationToken cancellationToken)
        {
            if (await db.SeedHistory.AnyAsync(s => s.Name == PosSubmoduleSeedName, cancellationToken)) return;

            const int active = (int)Entities.Common.EntityConstant.EntityStatus.Active;
            const int deleted = (int)Entities.Common.EntityConstant.EntityStatus.Deleted;
            var outcome = "POS page not found";

            var page = await db.AppMenus
                .Include(m => m.Submodule).ThenInclude(s => s.Module)
                .FirstOrDefaultAsync(m => m.IsActive == active && m.FrontendRoute == PosRoute, cancellationToken);

            // Inventory by its name; if an admin renamed it, the module that holds the Sales page.
            var inventory = await db.AppModules
                .Include(m => m.Submodules)
                .FirstOrDefaultAsync(m => m.IsActive == active && m.Name == InventoryModuleName, cancellationToken);
            if (inventory == null)
            {
                var inventoryId = await db.AppMenus
                    .Where(m => m.IsActive == active && m.FrontendRoute == "/sales")
                    .Select(m => (int?)m.Submodule.ModuleId)
                    .FirstOrDefaultAsync(cancellationToken);
                inventory = await db.AppModules
                    .Include(m => m.Submodules)
                    .FirstOrDefaultAsync(m => m.IsActive == active && m.Id == inventoryId, cancellationToken);
            }

            if (page != null && inventory == null)
            {
                outcome = "Inventory module not found, POS page left where it is";
            }
            else if (page != null && inventory != null)
            {
                var from = page.Submodule;
                var target = from.ModuleId == inventory.Id && page.ParentId == null && from.Name == PosSubmoduleName
                    ? from
                    : inventory.Submodules.FirstOrDefault(s => s.IsActive == active && s.Name == PosSubmoduleName);

                if (target == from)
                {
                    outcome = "already in place";
                }
                else
                {
                    if (target == null)
                    {
                        var last = inventory.Submodules.Where(s => s.IsActive != deleted).Max(s => (int?)s.DisplayOrder) ?? 0;
                        target = new AppSubmodule { Name = PosSubmoduleName, DisplayOrder = last + 1, Module = inventory, CreatedAt = DateTime.UtcNow };
                        inventory.Submodules.Add(target);
                    }

                    page.Submodule = target;
                    page.ParentId = null;
                    page.Parent = null;
                    page.MenuOrder = 1;
                    // Top-level pages show an icon; under the Sales folder the POS page had none.
                    if (string.IsNullOrWhiteSpace(page.Icon)) page.Icon = "Store";
                    page.UpDatedAt = DateTime.UtcNow;
                    outcome = $"moved from {from.Module.Name} > {from.Name}";

                    // The old "POS" module: gone once it is empty. A module that still has other
                    // menus (or was Inventory itself) is left alone.
                    if (from.ModuleId != inventory.Id)
                    {
                        var submoduleBusy = await db.AppMenus
                            .AnyAsync(m => m.SubmoduleId == from.Id && m.Id != page.Id && m.IsActive != deleted, cancellationToken);
                        if (!submoduleBusy)
                        {
                            from.Delete();
                            from.UpDatedAt = DateTime.UtcNow;

                            var moduleBusy = await db.AppSubmodules
                                .AnyAsync(s => s.ModuleId == from.ModuleId && s.Id != from.Id && s.IsActive != deleted, cancellationToken);
                            if (!moduleBusy)
                            {
                                from.Module.Delete();
                                from.Module.UpDatedAt = DateTime.UtcNow;
                                outcome += ", empty module removed";
                            }
                        }
                    }
                }
            }

            db.SeedHistory.Add(new SeedHistory { Name = PosSubmoduleSeedName, CreatedAt = DateTime.UtcNow });
            await db.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Menu module seed {SeedName}: {Outcome}", PosSubmoduleSeedName, outcome);
        }

        // POS Settings belongs in Admin Panel > Configuration. A database where it was put in the
        // POS module gets it moved back, once (SeedHistory). The menu keeps its id and its actions.
        public static async Task MovePosSettingsToAdminAsync(AppDbContext db, ILogger logger, CancellationToken cancellationToken)
        {
            if (await db.SeedHistory.AnyAsync(s => s.Name == PosSettingsSeedName, cancellationToken)) return;

            const int active = (int)Entities.Common.EntityConstant.EntityStatus.Active;
            var page = await db.AppMenus
                .Include(m => m.Submodule).ThenInclude(s => s.Module)
                .FirstOrDefaultAsync(m => m.IsActive == active && m.FrontendRoute == PosSettingsRoute, cancellationToken);

            var moved = false;
            if (page != null && page.Submodule.Module.Name != AdminModuleName)
            {
                var folder = await db.AppMenus
                    .Include(m => m.Submodule)
                    .Where(m => m.IsActive == active && m.Name == ConfigurationFolderName
                        && m.Submodule.IsActive == active && m.Submodule.Module.IsActive == active
                        && m.Submodule.Module.Name == AdminModuleName)
                    .OrderBy(m => m.Id)
                    .FirstOrDefaultAsync(cancellationToken);

                // No Configuration folder (the admin changed the menus): leave the page where it is.
                if (folder != null)
                {
                    var last = await db.AppMenus
                        .Where(m => m.ParentId == folder.Id)
                        .MaxAsync(m => (int?)m.MenuOrder, cancellationToken) ?? 0;
                    page.Submodule = folder.Submodule;
                    page.Parent = folder;
                    page.MenuOrder = last + 1;
                    moved = true;
                }
            }

            db.SeedHistory.Add(new SeedHistory { Name = PosSettingsSeedName, CreatedAt = DateTime.UtcNow });
            await db.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Menu module seed {SeedName}: POS Settings moved to Admin Panel = {Moved}", PosSettingsSeedName, moved);
        }

        private static AppMenu ToMenu(Item item, int order, AppSubmodule submodule, AppMenu? parent)
        {
            var menu = new AppMenu
            {
                Name = item.Name,
                FrontendRoute = item.Route,
                Icon = item.Icon,
                Permission = item.Permission,
                MenuOrder = order,
                IsLeaf = item.Children is null,
                Submodule = submodule,
                Parent = parent,
            };

            if (item.Children is not null)
            {
                for (var i = 0; i < item.Children.Length; i++)
                {
                    var child = ToMenu(item.Children[i], i + 1, submodule, menu);
                    menu.Children.Add(child);
                    submodule.Menus.Add(child);
                }
            }
            return menu;
        }
    }
}
