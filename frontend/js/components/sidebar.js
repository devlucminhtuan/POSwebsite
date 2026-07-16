/**
 * Sidebar Component
 * Tự động tạo Sidebar dựa trên quyền hạn và xử lý đường dẫn linh hoạt
 */

import { CONFIG } from "../core/config.js";
import { hasPermission, hasRole } from "../utils.js";

/**
 * Xử lý đường dẫn linh hoạt
 */
function resolvePath(path) {
  const isRoot =
    window.location.pathname.endsWith("dashboard.html") ||
    window.location.pathname.endsWith("index.html") ||
    !window.location.pathname.includes("/pages/");
  if (isRoot) {
    return path.startsWith("./") ? path : `./${path.replace(/^\//, "")}`;
  } else {
    return path.startsWith("./")
      ? `../../${path.replace("./", "")}`
      : `../../${path.replace(/^\//, "")}`;
  }
}

const MENU_ITEMS = [
  {
    id: "dashboard",
    title: "Tổng quan",
    icon: "fas fa-chart-pie",
    href: "dashboard.html",
    roles: ["Admin", "Manager", "Cashier"],
  },
  {
    id: "pos",
    title: "Bán hàng (POS)",
    icon: "fas fa-cash-register",
    href: "pages/pos/index.html",
    roles: ["Admin", "Manager", "Cashier"],
    highlight: true,
  },
  {
    id: "products",
    title: "Sản phẩm",
    icon: "fas fa-box",
    href: "pages/products/list.html",
    permission: "products.view",
    children: [
      { title: "Danh sách sản phẩm", href: "pages/products/list.html" },
      { title: "Quản lý danh mục", href: "pages/categories/list.html" },
    ],
  },
  {
    id: "inventory",
    title: "Tồn kho",
    icon: "fas fa-boxes-stacked",
    href: "pages/inventory/list.html",
    permission: "inventory.view",
  },
  {
    id: "invoices",
    title: "Hóa đơn",
    icon: "fas fa-file-invoice",
    href: "pages/invoices/list.html",
    permission: "invoices.view",
  },
  {
    id: "customers",
    title: "Khách hàng",
    icon: "fas fa-users",
    href: "pages/customers/list.html",
    permission: "customers.view",
  },
  {
    id: "purchase-orders",
    title: "Nhập hàng",
    icon: "fas fa-cart-plus",
    href: "pages/purchase-orders/list.html",
    permission: "purchaseorders.view",
  },
  {
    id: "suppliers",
    title: "Nhà cung cấp",
    icon: "fas fa-truck",
    href: "pages/suppliers/list.html",
    permission: "suppliers.view",
  },
  {
    id: "reports",
    title: "Báo cáo",
    icon: "fas fa-chart-bar",
    href: "pages/reports/index.html",
    permission: "reports.view",
  },
  {
    id: "admin",
    title: "Hệ thống",
    icon: "fas fa-user-cog",
    roles: ["Admin"],
    children: [
      { title: "Người dùng", href: "pages/users/list.html" },
      { title: "Vai trò & Quyền", href: "pages/roles/list.html" },
      { title: "Nhật ký hệ thống", href: "pages/audit-logs/list.html" },
      { title: "Nhật ký QR", href: "pages/qr-logs/list.html" },
    ],
  },
];

function isMenuVisible(item) {
  if (item.roles && !hasRole(item.roles)) return false;
  if (item.permission && !hasPermission(item.permission)) return false;
  return true;
}

function renderSidebar() {
  const placeholder = document.getElementById("sidebar-placeholder");
  if (!placeholder) {
    console.error("Sidebar placeholder not found!");
    return;
  }

  const currentPath = window.location.pathname;

  // Tạo nội dung Sidebar
  let menuHtml = "";
  MENU_ITEMS.forEach((item) => {
    if (!isMenuVisible(item)) return;

    const resolvedHref = resolvePath(item.href);
    const isActive = currentPath.includes(item.href);

    if (item.children) {
      const hasActiveChild = item.children.some((child) =>
        currentPath.includes(child.href),
      );
      menuHtml += `
                <div class="nav-item ${hasActiveChild ? "active expanded" : ""}">
                    <a href="#" class="nav-link submenu-toggle" data-id="${item.id}">
                        <i class="${item.icon}"></i>
                        <span>${item.title}</span>
                        <i class="fas fa-chevron-right submenu-arrow"></i>
                    </a>
                    <div class="submenu" id="submenu-${item.id}" style="${hasActiveChild ? "display: block;" : "display: none;"}">
                        ${item.children
                          .map(
                            (child) => `
                            <a href="${resolvePath(child.href)}" class="submenu-link ${currentPath.includes(child.href) ? "active" : ""}">
                                ${child.title}
                            </a>
                        `,
                          )
                          .join("")}
                    </div>
                </div>
            `;
    } else {
      menuHtml += `
                <div class="nav-item ${isActive ? "active" : ""} ${item.highlight ? "highlight" : ""}">
                    <a href="${resolvedHref}" class="nav-link">
                        <i class="${item.icon}"></i>
                        <span>${item.title}</span>
                    </a>
                </div>
            `;
    }
  });

  // Thay thế placeholder bằng cấu trúc sidebar chuẩn
  const sidebarHtml = `
        <div class="sidebar-header">
            <a href="${resolvePath("dashboard.html")}" class="sidebar-brand">
                <i class="fas fa-store"></i>
                <span>SuperMarket</span>
            </a>
        </div>
        <nav class="sidebar-nav">
            ${menuHtml}
        </nav>
    `;

  placeholder.className = "sidebar";
  placeholder.id = "sidebar"; // Trả lại ID gốc nếu cần
  placeholder.innerHTML = sidebarHtml;

  // Gán sự kiện
  document.querySelectorAll(".submenu-toggle").forEach((el) => {
    el.addEventListener("click", (e) => {
      e.preventDefault();
      const id = el.dataset.id;
      const submenu = document.getElementById(`submenu-${id}`);
      const navItem = el.closest(".nav-item");
      const isVisible = submenu.style.display === "block";
      submenu.style.display = isVisible ? "none" : "block";
      navItem.classList.toggle("expanded", !isVisible);
    });
  });
}

// Khởi chạy
if (document.readyState === "loading") {
  document.addEventListener("DOMContentLoaded", renderSidebar);
} else {
  renderSidebar();
}

// Mobile toggle
document.addEventListener("click", (e) => {
  if (e.target.closest("#sidebarToggle")) {
    document.body.classList.toggle("sidebar-open");
  } else if (
    document.body.classList.contains("sidebar-open") &&
    !e.target.closest(".sidebar")
  ) {
    document.body.classList.remove("sidebar-open");
  }
});

export { renderSidebar };
