/**
 * Audit Logs Management JS
 */

import { showToast, showLoading, formatDate, confirmDialog } from "../utils.js";

// State
let currentPage = 1;
const pageSize = 50;
let totalPages = 1;

let filters = {
  userId: "",
  action: "",
  tableName: "",
  fromDate: "",
  toDate: "",
};

// DOM Elements
const tableBody = document.getElementById("auditLogTableBody");
const filterUser = document.getElementById("filterUser");
const filterAction = document.getElementById("filterAction");
const filterTable = document.getElementById("filterTable");
const fromDateInput = document.getElementById("fromDate");
const toDateInput = document.getElementById("toDate");
const btnFilter = document.getElementById("btnFilter");
const btnPrev = document.getElementById("btnPrev");
const btnNext = document.getElementById("btnNext");
const pageInfo = document.getElementById("pageInfo");
const btnCleanup = document.getElementById("btnCleanup");

// Modal Elements
const logModal = document.getElementById("logModal");
const btnCloseModal = document.getElementById("btnCloseModal");

// Initialize
document.addEventListener("DOMContentLoaded", async () => {
  // Check auth
  const token = localStorage.getItem(
    window.CONFIG?.TOKEN_KEY || "supermarket_token",
  );
  if (!token) {
    window.top.location.href = "../../index.html";
    return;
  }

  // Load initial data
  await Promise.all([
    loadUsers(),
    loadActionTypes(),
    loadTableNames(),
    loadStatistics(),
    loadAuditLogs(),
  ]);

  initEventListeners();
});

function initEventListeners() {
  btnFilter.addEventListener("click", () => {
    currentPage = 1;
    updateFilters();
    loadAuditLogs();
  });

  btnPrev.addEventListener("click", () => {
    if (currentPage > 1) {
      currentPage--;
      loadAuditLogs();
    }
  });

  btnNext.addEventListener("click", () => {
    if (currentPage < totalPages) {
      currentPage++;
      loadAuditLogs();
    }
  });

  btnCloseModal.addEventListener("click", () => {
    logModal.classList.remove("show");
  });

  if (btnCleanup) {
    btnCleanup.addEventListener("click", handleCleanup);
  }
}

function updateFilters() {
  filters.userId = filterUser.value;
  filters.action = filterAction.value;
  filters.tableName = filterTable.value;
  filters.fromDate = fromDateInput.value;
  filters.toDate = toDateInput.value;
}

async function fetchAPI(endpoint, params = {}) {
  const token = localStorage.getItem(window.CONFIG.TOKEN_KEY);
  const queryString = new URLSearchParams(params).toString();
  const url = `${window.CONFIG.API_BASE_URL}/AuditLogs${endpoint ? "/" + endpoint : ""}${queryString ? "?" + queryString : ""}`;

  try {
    const res = await fetch(url, {
      headers: { Authorization: `Bearer ${token}` },
    });
    if (!res.ok) throw new Error("API Error");
    return await res.json();
  } catch (e) {
    console.error(`Error fetching ${url}:`, e);
    return null;
  }
}

async function loadUsers() {
  const token = localStorage.getItem(window.CONFIG.TOKEN_KEY);
  try {
    const res = await fetch(`${window.CONFIG.API_BASE_URL}/Users`, {
      headers: { Authorization: `Bearer ${token}` },
    });
    const users = await res.json();
    if (users) {
      filterUser.innerHTML =
        '<option value="">Tất cả nhân viên</option>' +
        users
          .map((u) => `<option value="${u.id}">${u.fullName}</option>`)
          .join("");
    }
  } catch (e) {}
}

async function loadActionTypes() {
  const data = await fetchAPI("actions");
  if (data && data.success) {
    filterAction.innerHTML =
      '<option value="">Tất cả</option>' +
      data.data.map((a) => `<option value="${a}">${a}</option>`).join("");
  }
}

async function loadTableNames() {
  const data = await fetchAPI("tables");
  if (data && data.success) {
    filterTable.innerHTML =
      '<option value="">Tất cả</option>' +
      data.data.map((t) => `<option value="${t}">${t}</option>`).join("");
  }
}

async function loadStatistics() {
  const data = await fetchAPI("statistics");
  if (data && data.success) {
    const s = data.summary;
    document.getElementById("statTotal").textContent =
      s.totalLogs.toLocaleString();
    document.getElementById("statToday").textContent =
      s.todayLogs.toLocaleString();
    document.getElementById("stat7Days").textContent =
      s.last7DaysLogs.toLocaleString();
  }
}

async function loadAuditLogs() {
  showLoading(true);
  const params = {
    page: currentPage,
    pageSize: pageSize,
    ...filters,
  };

  const data = await fetchAPI("", params);
  if (data && data.success) {
    renderLogs(data.data);
    totalPages = data.totalPages;
    updatePaginationUI(data);
  } else {
    tableBody.innerHTML =
      '<tr><td colspan="7" class="text-center text-danger">Không thể tải dữ liệu nhật ký</td></tr>';
  }
  showLoading(false);
}

const TABLE_NAME_MAP = {
  Product: "Sản phẩm",
  Category: "Danh mục",
  User: "Người dùng",
  Role: "Vai trò",
  Inventory: "Kho hàng",
  InventoryLog: "Nhật ký kho",
  Supplier: "Nhà cung cấp",
  Customer: "Khách hàng",
  Invoice: "Hóa đơn",
  InvoiceItem: "Chi tiết hóa đơn",
  PurchaseOrder: "Đơn nhập hàng",
  PurchaseOrderItem: "Chi tiết nhập hàng",
  Shift: "Ca làm việc",
  PaymentAccount: "Tài khoản thanh toán",
  QRPaymentLog: "Nhật ký QR",
  AuditLog: "Nhật ký hệ thống",
  RolePermission: "Phân quyền vai trò",
  UserRole: "Gán quyền người dùng",
};

const ACTION_MAP = {
  CREATE: "THÊM MỚI",
  UPDATE: "CẬP NHẬT",
  DELETE: "XÓA",
  LOGIN: "ĐĂNG NHẬP",
  LOGOUT: "ĐĂNG XUẤT",
};

function renderLogs(logs) {
  if (logs.length === 0) {
    tableBody.innerHTML =
      '<tr><td colspan="7" class="text-center">Không tìm thấy nhật ký nào khớp với bộ lọc</td></tr>';
    return;
  }

  tableBody.innerHTML = logs
    .map(
      (log) => `
        <tr>
            <td class="text-sm">${formatDate(log.createdAt, true)}</td>
            <td class="font-medium">${log.userName || "Hệ thống"}</td>
            <td><span class="action-badge ${getActionClass(log.action)}">${ACTION_MAP[log.action.toUpperCase()] || log.action}</span></td>
            <td><span class="text-muted text-xs font-bold">${TABLE_NAME_MAP[log.tableName] || log.tableName || "-"}</span></td>
            <td class="text-center"><code>${log.recordId || "-"}</code></td>
            <td class="text-xs">${log.ipAddress || "-"}</td>
            <td class="text-center">
                <button class="btn btn-secondary btn-sm" onclick="viewLogDetail(${log.id})">
                    <i class="fas fa-eye"></i>
                </button>
            </td>
        </tr>
    `,
    )
    .join("");
}

function getActionClass(action) {
  switch (action.toUpperCase()) {
    case "CREATE":
      return "action-create";
    case "UPDATE":
      return "action-update";
    case "DELETE":
      return "action-delete";
    case "LOGIN":
      return "action-login";
    default:
      return "action-other";
  }
}

function updatePaginationUI(data) {
  const start = (data.page - 1) * data.pageSize + 1;
  const end = Math.min(data.page * data.pageSize, data.totalCount);
  pageInfo.textContent = `Hiển thị ${data.totalCount > 0 ? start : 0} - ${end} của ${data.totalCount} bản ghi`;

  btnPrev.disabled = data.page <= 1;
  btnNext.disabled = data.page >= data.totalPages;
}

window.viewLogDetail = async (id) => {
  showLoading(true);
  const data = await fetchAPI(id.toString());
  showLoading(false);

  if (data && data.success) {
    const log = data.data;
    document.getElementById("detailUser").textContent =
      `${log.userFullName || "Hệ thống"} (${log.userUsername || "N/A"})`;
    document.getElementById("detailAction").textContent =
      `${log.action} trên bảng ${log.tableName || "N/A"}`;
    document.getElementById("detailTime").textContent = formatDate(
      log.createdAt,
      true,
    );

    document.getElementById("oldValue").textContent = formatJSON(log.oldValue);
    document.getElementById("newValue").textContent = formatJSON(log.newValue);

    logModal.classList.add("show");
  } else {
    showToast("Không thể tải chi tiết nhật ký", "error");
  }
};

function formatJSON(jsonStr) {
  if (!jsonStr) return "N/A";
  try {
    const obj = JSON.parse(jsonStr);
    return JSON.stringify(obj, null, 2);
  } catch (e) {
    return jsonStr;
  }
}

async function handleCleanup() {
  confirmDialog(
    "Bạn có chắc chắn muốn xóa tất cả nhật ký cũ (trước 1 năm)? Hành động này không thể hoàn tác.",
    async () => {
      showLoading(true, "Đang dọn dẹp...");
      const token = localStorage.getItem(window.CONFIG.TOKEN_KEY);
      try {
        const res = await fetch(
          `${window.CONFIG.API_BASE_URL}/AuditLogs/cleanup`,
          {
            method: "DELETE",
            headers: { Authorization: `Bearer ${token}` },
          },
        );
        const data = await res.json();
        if (data.success) {
          showToast(data.message, "success");
          await loadStatistics();
          await loadAuditLogs();
        } else {
          showToast(data.message, "error");
        }
      } catch (e) {
        showToast("Lỗi kết nối server", "error");
      } finally {
        showLoading(false);
      }
    },
  );
}

// Expose global for onclick
window.viewLogDetail = window.viewLogDetail;
