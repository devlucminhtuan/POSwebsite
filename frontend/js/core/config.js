/**
 * Global Configuration
 * Phase 1: Foundation
 */

const CONFIG = {
  // API Configuration
  API_BASE_URL: "http://localhost:5071/api",

  // Storage Keys
  TOKEN_KEY: "supermarket_token",
  REFRESH_TOKEN_KEY: "supermarket_refresh_token",
  USER_KEY: "supermarket_user",

  // App Settings
  APP_NAME: "SuperMarket Mini",
  APP_VERSION: "1.0.0",

  // Pagination
  DEFAULT_PAGE_SIZE: 10,
  PAGE_SIZE_OPTIONS: [10, 25, 50, 100],

  // Date Format
  DATE_FORMAT: "DD/MM/YYYY",
  DATETIME_FORMAT: "DD/MM/YYYY HH:mm:ss",

  // Currency
  CURRENCY: "VND",
  CURRENCY_SYMBOL: "₫",

  // Roles
  ROLES: {
    ADMIN: "Admin",
    MANAGER: "Manager",
    CASHIER: "Cashier",
    WAREHOUSE: "Warehouse",
  },

  // Permissions
  PERMISSIONS: {
    USERS: ["users.view", "users.create", "users.update", "users.delete"],
    PRODUCTS: [
      "products.view",
      "products.create",
      "products.update",
      "products.delete",
    ],
    CATEGORIES: [
      "categories.view",
      "categories.create",
      "categories.update",
      "categories.delete",
    ],
    INVENTORY: ["inventory.view", "inventory.adjust"],
    INVOICES: ["invoices.view", "invoices.create", "invoices.cancel"],
    SUPPLIERS: ["suppliers.view", "suppliers.create", "suppliers.update"],
    PURCHASE_ORDERS: [
      "purchaseorders.view",
      "purchaseorders.create",
      "purchaseorders.receive",
    ],
    CUSTOMERS: ["customers.view", "customers.create"],
    REPORTS: ["reports.view"],
    SHIFTS: ["shifts.manage"],
  },
};

// Make available globally
window.CONFIG = CONFIG;
