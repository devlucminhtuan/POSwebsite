/**
 * Invoices Management JS
 */

import {
  showToast,
  showLoading,
  formatVND,
  formatDate,
  confirmDialog,
  debounce,
  hasPermission,
} from "../utils.js";

// State
let invoices = [];
let pagination = {
  page: 1,
  pageSize: 10,
  totalCount: 0,
  totalPages: 0,
};
let filters = {
  keyword: "",
  status: "all",
  fromDate: "",
  toDate: "",
};

// DOM Elements
const getElements = () => ({
  tableBody: document.getElementById("invoiceTableBody"),
  modal: document.getElementById("invoiceModal"),
  detailsContainer: document.getElementById("invoiceDetails"),
  currentCount: document.getElementById("currentCount"),
  pagination: document.getElementById("pagination"),
  btnSearch: document.getElementById("btnSearch"),
  btnReset: document.getElementById("btnReset"),
  cancelActionContainer: document.getElementById("cancelActionContainer"),
});

// Initialize
document.addEventListener("DOMContentLoaded", async () => {
  const token = localStorage.getItem(
    window.CONFIG?.TOKEN_KEY || "supermarket_token",
  );
  if (!token) {
    window.top.location.href = "../../index.html";
    return;
  }

  // Không tự động gán ngày hôm nay, để người dùng tự chọn
  await loadInvoices();
  initEventListeners();
});

// Load Invoices
async function loadInvoices() {
  showLoading(true);
  try {
    let url = `${window.CONFIG.API_BASE_URL}/invoices`;
    const params = new URLSearchParams({
      page: pagination.page,
      pageSize: pagination.pageSize,
    });

    // Nếu có từ khóa tìm kiếm (Số hóa đơn), sử dụng endpoint search
    if (filters.keyword && filters.keyword.trim() !== "") {
      url = `${window.CONFIG.API_BASE_URL}/invoices/search`;
      params.append("keyword", filters.keyword.trim());
    } else {
      // Nếu không có từ khóa, lọc theo ngày và trạng thái
      if (filters.status !== "all") params.append("status", filters.status);
      if (filters.fromDate) params.append("fromDate", filters.fromDate);
      if (filters.toDate) params.append("toDate", filters.toDate);
    }

    const res = await fetch(`${url}?${params.toString()}`, {
      headers: {
        Authorization: `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`,
      },
    });

    if (res.status === 401) {
      window.top.location.href = "../../index.html";
      return;
    }

    const response = await res.json();

    if (response.success) {
      // Endpoint /search trả về Data trực tiếp, GetAllInvoices trả về Data bên trong phân trang
      invoices = response.data || [];
      pagination.totalCount = response.totalCount || invoices.length;
      pagination.totalPages = response.totalPages || 1;

      renderInvoices();
      renderPagination();
    } else {
      showToast(response.message || "Không thể tải danh sách hóa đơn", "error");
    }
  } catch (e) {
    console.error("Error loading invoices:", e);
    showToast("Lỗi kết nối máy chủ", "error");
  } finally {
    showLoading(false);
  }
}

// Render Invoices
function renderInvoices() {
  const { tableBody, currentCount } = getElements();
  if (!tableBody) return;

  if (invoices.length === 0) {
    tableBody.innerHTML = `
            <tr>
                <td colspan="7" class="text-center py-20 text-gray-500">
                    <div class="flex flex-col items-center">
                        <i class="fas fa-file-invoice text-4xl mb-4 opacity-20"></i>
                        <p>Không tìm thấy hóa đơn nào</p>
                    </div>
                </td>
            </tr>
        `;
    if (currentCount) currentCount.textContent = "0";
    return;
  }

  tableBody.innerHTML = invoices
    .map(
      (inv) => `
        <tr onclick="viewInvoiceDetail(${inv.id})">
            <td class="font-bold text-primary-600">${inv.invoiceNo}</td>
            <td>
                <div class="text-sm text-gray-900">${formatDate(inv.createdAt, true)}</div>
            </td>
            <td>
                <div class="font-medium text-gray-900">${inv.customerName || '<span class="text-gray-400">Khách lẻ</span>'}</div>
            </td>
            <td>
                <div class="text-sm text-gray-600">${inv.cashierName}</div>
            </td>
            <td>
                <div class="font-bold text-gray-900">${formatVND(inv.totalAmount)}</div>
                <div class="text-xs text-gray-500">${inv.itemCount || 0} mặt hàng</div>
            </td>
            <td>
                <span class="badge ${getPaymentMethodBadgeClass(inv.paymentMethod)}">
                    ${translatePaymentMethod(inv.paymentMethod)}
                </span>
            </td>
            <td class="text-center">
                <span class="badge ${inv.status === "PAID" ? "badge-paid" : "badge-cancelled"}">
                    ${inv.status === "PAID" ? "Đã thanh toán" : "Đã hủy"}
                </span>
            </td>
        </tr>
    `,
    )
    .join("");

  if (currentCount) currentCount.textContent = invoices.length.toString();
}

// Render Pagination
function renderPagination() {
  const { pagination: container } = getElements();
  if (!container) return;

  let html = "";
  const { page, totalPages } = pagination;

  if (totalPages <= 1) {
    container.innerHTML = "";
    return;
  }

  html += `<button type="button" class="btn btn-outline p-2 ${page === 1 ? "disabled" : ""}" onclick="changePage(${page - 1})" ${page === 1 ? "disabled" : ""}><i class="fas fa-chevron-left"></i></button>`;

  for (let i = 1; i <= totalPages; i++) {
    if (i === 1 || i === totalPages || (i >= page - 1 && i <= page + 1)) {
      html += `<button type="button" class="btn ${i === page ? "btn-primary" : "btn-outline"} px-4 py-2" onclick="changePage(${i})">${i}</button>`;
    } else if (i === page - 2 || i === page + 2) {
      html += `<span class="px-2">...</span>`;
    }
  }

  html += `<button type="button" class="btn btn-outline p-2 ${page === totalPages ? "disabled" : ""}" onclick="changePage(${page + 1})" ${page === totalPages ? "disabled" : ""}><i class="fas fa-chevron-right"></i></button>`;

  container.innerHTML = html;
}

// Global functions
window.changePage = (page) => {
  if (page >= 1 && page <= pagination.totalPages) {
    pagination.page = page;
    loadInvoices();
  }
};

window.viewInvoiceDetail = async (id) => {
  const { modal, detailsContainer, cancelActionContainer } = getElements();
  if (!modal || !detailsContainer) return;

  detailsContainer.innerHTML =
    '<div class="text-center py-10"><i class="fas fa-spinner fa-spin mr-2"></i>Đang tải chi tiết...</div>';
  modal.classList.add("show");
  modal.style.display = "flex";

  try {
    const res = await fetch(`${window.CONFIG.API_BASE_URL}/invoices/${id}`, {
      headers: {
        Authorization: `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`,
      },
    });
    const response = await res.json();

    if (response.success) {
      renderInvoiceDetail(response.data);

      if (hasPermission("invoices.cancel") && response.data.status === "PAID") {
        cancelActionContainer.innerHTML = `
                    <button type="button" class="btn btn-cancel-invoice" onclick="cancelInvoice(${response.data.id})">
                        <i class="fas fa-ban mr-2"></i> Hủy hóa đơn
                    </button>
                `;
      } else {
        cancelActionContainer.innerHTML = "";
      }
    } else {
      showToast(response.message, "error");
      closeInvoiceModal();
    }
  } catch (e) {
    console.error("Error:", e);
    showToast("Lỗi kết nối máy chủ", "error");
  }
};

function renderInvoiceDetail(inv) {
  const { detailsContainer } = getElements();

  let itemsHtml = inv.items
    .map(
      (item, index) => `
        <tr>
            <td class="py-3 text-gray-500">${index + 1}</td>
            <td class="py-3">
                <div class="font-medium text-gray-900">${item.productName}</div>
                <div class="text-xs text-gray-500">${item.barcode || ""}</div>
            </td>
            <td class="py-3 text-right">${formatVND(item.unitPrice)}</td>
            <td class="py-3 text-center">${item.quantity}</td>
            <td class="py-3 text-right font-semibold text-gray-900">${formatVND(item.lineTotal)}</td>
        </tr>
    `,
    )
    .join("");

  detailsContainer.innerHTML = `
        <div class="invoice-info-grid">
            <div class="info-item"><label>Số hóa đơn</label><span>${inv.invoiceNo}</span></div>
            <div class="info-item"><label>Thời gian</label><span>${formatDate(inv.createdAt, true)}</span></div>
            <div class="info-item"><label>Khách hàng</label><span>${inv.customerName || "Khách vãng lai"}</span></div>
            <div class="info-item"><label>Thu ngân</label><span>${inv.cashierName}</span></div>
            <div class="info-item"><label>Thanh toán</label><span class="badge ${getPaymentMethodBadgeClass(inv.paymentMethod)}">${translatePaymentMethod(inv.paymentMethod)}</span></div>
            <div class="info-item"><label>Trạng thái</label><span class="badge ${inv.status === "PAID" ? "badge-paid" : "badge-cancelled"}">${inv.status === "PAID" ? "Đã thanh toán" : "Đã hủy"}</span></div>
        </div>
        <div class="table-responsive">
            <table class="table">
                <thead>
                    <tr><th>#</th><th>Sản phẩm</th><th class="text-right">Đơn giá</th><th class="text-center">SL</th><th class="text-right">Thành tiền</th></tr>
                </thead>
                <tbody>${itemsHtml}</tbody>
            </table>
        </div>
        <div class="summary-box">
            <div class="summary-row"><span>Tạm tính:</span><span>${formatVND(inv.subtotal)}</span></div>
            <div class="summary-row"><span>Giảm giá:</span><span class="text-red-500">-${formatVND(inv.discountAmount)}</span></div>
            <div class="summary-row"><span>TỔNG CỘNG:</span><span>${formatVND(inv.totalAmount)}</span></div>
        </div>
    `;
}

window.cancelInvoice = async (id) => {
  confirmDialog("Hủy hóa đơn này và hoàn trả kho?", async () => {
    showLoading(true);
    try {
      const res = await fetch(
        `${window.CONFIG.API_BASE_URL}/invoices/${id}/cancel`,
        {
          method: "POST",
          headers: {
            "Content-Type": "application/json",
            Authorization: `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`,
          },
          body: JSON.stringify({ reason: "Hủy từ trang quản lý" }),
        },
      );
      const response = await res.json();
      if (response.success) {
        showToast("Hủy hóa đơn thành công", "success");
        closeInvoiceModal();
        loadInvoices();
      } else {
        showToast(response.message, "error");
      }
    } catch (e) {
      showToast("Lỗi máy chủ", "error");
    } finally {
      showLoading(false);
    }
  });
};

function closeInvoiceModal() {
  const modal = document.getElementById("invoiceModal");
  if (modal) {
    modal.classList.remove("show");
    modal.style.display = "none";
  }
}

function initEventListeners() {
  const { btnSearch, btnReset } = getElements();
  const fromDateInput = document.getElementById("fromDate");
  const toDateInput = document.getElementById("toDate");
  const statusFilter = document.getElementById("filterStatus");
  const searchInput = document.getElementById("searchKeyword");

  btnSearch?.addEventListener("click", () => {
    filters.keyword = searchInput.value;
    filters.status = statusFilter.value;
    filters.fromDate = fromDateInput.value;
    filters.toDate = toDateInput.value;
    pagination.page = 1;
    loadInvoices();
  });

  btnReset?.addEventListener("click", () => {
    searchInput.value = "";
    statusFilter.value = "all";
    fromDateInput.value = "";
    toDateInput.value = "";
    filters = { keyword: "", status: "all", fromDate: "", toDate: "" };
    pagination.page = 1;
    loadInvoices();
  });

  searchInput?.addEventListener(
    "keyup",
    debounce(() => {
      filters.keyword = searchInput.value;
      pagination.page = 1;
      loadInvoices();
    }, 500),
  );

  document.querySelectorAll(".modal-close").forEach((btn) => {
    btn.addEventListener("click", closeInvoiceModal);
  });

  window.addEventListener("click", (e) => {
    if (e.target.id === "invoiceModal") closeInvoiceModal();
  });
}

function translatePaymentMethod(method) {
  const methods = { CASH: "Tiền mặt", CARD: "Thẻ", TRANSFER: "Chuyển khoản" };
  return methods[method] || method;
}

function getPaymentMethodBadgeClass(method) {
  const classes = {
    CASH: "badge-cash",
    CARD: "badge-card",
    TRANSFER: "badge-transfer",
  };
  return classes[method] || "";
}
