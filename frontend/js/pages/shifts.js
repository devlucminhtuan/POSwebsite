/**
 * Shifts Management JS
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
let shifts = [];
let currentShift = null;
let pagination = { page: 1, pageSize: 10, totalCount: 0, totalPages: 0 };
let filters = { status: "all", cashierId: "", fromDate: "", toDate: "" };
let cashiersList = [];

// DOM Elements
const getElements = () => ({
  tableBody: document.getElementById("shiftTableBody"),
  currentCount: document.getElementById("currentCount"),
  pagination: document.getElementById("pagination"),
  btnOpenShift: document.getElementById("btnOpenShift"),
  btnCloseShift: document.getElementById("btnCloseShift"),
  openShiftModal: document.getElementById("openShiftModal"),
  closeShiftModal: document.getElementById("closeShiftModal"),
  reportModal: document.getElementById("reportModal"),
  cashierFilterBox: document.getElementById("cashierFilterBox"),
  openShiftCashierBox: document.getElementById("openShiftCashierBox"),
  openCashierId: document.getElementById("openCashierId"),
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

  // Check permissions
  const isAdminOrManager = hasPermission("admin") || hasPermission("manager");
  if (isAdminOrManager) {
    const filterBox = document.getElementById("cashierFilterBox");
    const openBox = document.getElementById("openShiftCashierBox");
    if (filterBox) filterBox.style.display = "block";
    if (openBox) openBox.style.display = "block";
    await loadCashiers();
  }

  await Promise.all([checkCurrentShift(), loadShifts()]);

  initEventListeners();
});

// Check if current user has an open shift
async function checkCurrentShift() {
  try {
    const res = await fetch(`${window.CONFIG.API_BASE_URL}/Shifts/current`, {
      headers: {
        Authorization: `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`,
      },
    });
    const response = await res.json();

    const btnOpen = document.getElementById("btnOpenShift");
    const btnClose = document.getElementById("btnCloseShift");

    if (response.success && response.hasOpenShift) {
      currentShift = response.data;
      if (btnOpen) btnOpen.style.display = "none";
      if (btnClose) btnClose.style.display = "block";
    } else {
      currentShift = null;
      if (btnOpen) btnOpen.style.display = "block";
      if (btnClose) btnClose.style.display = "none";
    }
  } catch (e) {
    console.error("Error checking current shift:", e);
  }
}

// Load List
async function loadShifts() {
  showLoading(true);
  try {
    const params = {
      page: pagination.page,
      pageSize: pagination.pageSize,
    };
    if (filters.status !== "all") params.status = filters.status;
    if (filters.cashierId) params.cashierId = filters.cashierId;
    if (filters.fromDate) params.fromDate = filters.fromDate;
    if (filters.toDate) params.toDate = filters.toDate;

    const queryParams = new URLSearchParams(params);
    const res = await fetch(
      `${window.CONFIG.API_BASE_URL}/Shifts?${queryParams.toString()}`,
      {
        headers: {
          Authorization: `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`,
        },
      },
    );
    const response = await res.json();

    if (response.success) {
      shifts = response.data || [];
      pagination.totalCount = response.totalCount || 0;
      pagination.totalPages = response.totalPages || 0;
      renderShifts();
      renderPagination();
    }
  } catch (e) {
    showToast("Lỗi kết nối máy chủ", "error");
  } finally {
    showLoading(false);
  }
}

function renderShifts() {
  const { tableBody, currentCount } = getElements();
  if (!tableBody) return;

  if (!shifts || shifts.length === 0) {
    tableBody.innerHTML = `<tr><td colspan="8" class="text-center py-20 text-gray-500">Không tìm thấy ca làm việc nào</td></tr>`;
    if (currentCount) currentCount.textContent = "0";
    return;
  }

  tableBody.innerHTML = shifts
    .map(
      (s) => `
        <tr onclick="viewShiftReport(${s.id})">
            <td class="font-bold text-gray-500">#${s.id}</td>
            <td class="font-medium text-gray-900">${s.cashierName || "N/A"}</td>
            <td><div class="text-sm">${formatDate(s.startedAt, true)}</div></td>
            <td><div class="text-sm">${s.endedAt ? formatDate(s.endedAt, true) : "---"}</div></td>
            <td class="text-right">${formatVND(s.openingCash)}</td>
            <td class="text-right font-bold text-green-600">${formatVND(s.totalSales)}</td>
            <td class="text-right">${s.totalInvoices}</td>
            <td class="text-center"><span class="badge ${s.status === "OPEN" ? "badge-open" : "badge-closed"}">${s.status === "OPEN" ? "Đang mở" : "Đã đóng"}</span></td>
        </tr>
    `,
    )
    .join("");
  if (currentCount) currentCount.textContent = shifts.length.toString();
}

async function loadCashiers() {
  try {
    const res = await fetch(`${window.CONFIG.API_BASE_URL}/users`, {
      headers: {
        Authorization: `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`,
      },
    });
    const response = await res.json();
    const users = response.data || response || [];

    // Filter users who are cashiers
    cashiersList = Array.isArray(users)
      ? users.filter(
          (u) =>
            u.role === "Cashier" || u.role === "Admin" || u.role === "Manager",
        )
      : [];

    const filterSelect = document.getElementById("filterCashier");
    const openSelect = document.getElementById("openCashierId");

    const optionsHtml = cashiersList
      .map(
        (c) => `<option value="${c.id}">${c.fullName} (${c.username})</option>`,
      )
      .join("");

    if (filterSelect)
      filterSelect.innerHTML =
        '<option value="">Tất cả thu ngân</option>' + optionsHtml;
    if (openSelect)
      openSelect.innerHTML =
        '<option value="">-- Chọn nhân viên --</option>' + optionsHtml;
  } catch (e) {
    console.error("Error loading cashiers:", e);
  }
}

// Actions
async function openShift() {
  const openingCash = parseFloat(document.getElementById("openingCash").value);
  const note = document.getElementById("openNote").value;
  const cashierId = document.getElementById("openCashierId").value;

  if (isNaN(openingCash) || openingCash < 0) {
    showToast("Vui lòng nhập số tiền đầu ca hợp lệ", "warning");
    return;
  }

  const payload = { openingCash, note };
  if (cashierId) payload.cashierId = parseInt(cashierId);

  showLoading(true);
  try {
    const res = await fetch(`${window.CONFIG.API_BASE_URL}/Shifts/open`, {
      method: "POST",
      headers: {
        "Content-Type": "application/json",
        Authorization: `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`,
      },
      body: JSON.stringify(payload),
    });
    const response = await res.json();
    if (response.success) {
      showToast("Đã mở ca làm việc thành công", "success");
      document.getElementById("openShiftModal").classList.remove("show");
      await checkCurrentShift();
      loadShifts();
    } else {
      showToast(response.message, "error");
    }
  } catch (e) {
    showToast("Lỗi máy chủ", "error");
  } finally {
    showLoading(false);
  }
}

async function closeShift() {
  const closingCash = parseFloat(document.getElementById("closingCash").value);
  const note = document.getElementById("closeNote").value;

  if (isNaN(closingCash) || closingCash < 0) {
    showToast("Vui lòng nhập số tiền cuối ca hợp lệ", "warning");
    return;
  }

  showLoading(true);
  try {
    const res = await fetch(
      `${window.CONFIG.API_BASE_URL}/Shifts/${currentShift.id}/close`,
      {
        method: "POST",
        headers: {
          "Content-Type": "application/json",
          Authorization: `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`,
        },
        body: JSON.stringify({ closingCash, note }),
      },
    );
    const response = await res.json();
    if (response.success) {
      showToast("Đã đóng ca thành công", "success");
      document.getElementById("closeShiftModal").classList.remove("show");
      await checkCurrentShift();
      loadShifts();
      viewShiftReport(response.data.id);
    } else {
      showToast(response.message, "error");
    }
  } catch (e) {
    showToast("Lỗi máy chủ", "error");
  } finally {
    showLoading(false);
  }
}

window.viewShiftReport = async (id) => {
  const modal = document.getElementById("reportModal");
  const content = document.getElementById("reportContent");
  if (!modal || !content) return;

  content.innerHTML =
    '<div class="text-center py-10"><i class="fas fa-spinner fa-spin mr-2"></i>Đang tổng hợp báo cáo...</div>';
  modal.classList.add("show");

  try {
    const res = await fetch(
      `${window.CONFIG.API_BASE_URL}/Shifts/${id}/report`,
      {
        headers: {
          Authorization: `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`,
        },
      },
    );
    const response = await res.json();
    if (response.success) {
      const r = response.data;
      const diff = r.cashDifference || 0;
      const diffClass =
        diff === 0
          ? "text-green-600"
          : diff > 0
            ? "text-blue-600"
            : "text-red-600";
      const diffText =
        diff === 0 ? "Cân bằng" : diff > 0 ? "Dư tiền" : "Thiếu tiền";

      content.innerHTML = `
                <div style="display: grid; grid-template-columns: 1fr 1fr; gap: 15px; margin-bottom: 20px;">
                    <div class="info-item"><label style="font-size: 11px; color: #64748b; display: block;">THU NGÂN</label><span>${r.cashierName}</span></div>
                    <div class="info-item"><label style="font-size: 11px; color: #64748b; display: block;">TRẠNG THÁI</label><span class="badge ${r.status === "OPEN" ? "badge-open" : "badge-closed"}">${r.status}</span></div>
                    <div class="info-item"><label style="font-size: 11px; color: #64748b; display: block;">BẮT ĐẦU</label><span>${formatDate(r.startedAt, true)}</span></div>
                    <div class="info-item"><label style="font-size: 11px; color: #64748b; display: block;">KẾT THÚC</label><span>${r.endedAt ? formatDate(r.endedAt, true) : "---"}</span></div>
                </div>

                <div class="report-section">
                    <div class="report-title"><i class="fas fa-money-bill-wave"></i> TỔNG KẾT DÒNG TIỀN</div>
                    <div class="stats-grid">
                        <div class="stat-card"><div class="stat-label">Tiền đầu ca</div><div class="stat-value">${formatVND(r.openingCash)}</div></div>
                        <div class="stat-card"><div class="stat-label">Doanh thu (Máy)</div><div class="stat-value text-green-600">${formatVND(r.totalSales)}</div></div>
                        <div class="stat-card"><div class="stat-label">Tiền cuối (Thực tế)</div><div class="stat-value">${formatVND(r.closingCash || 0)}</div></div>
                        <div class="stat-card"><div class="stat-label">Chênh lệch</div><div class="stat-value ${diffClass}">${formatVND(diff)} (${diffText})</div></div>
                    </div>
                </div>

                <div class="report-section">
                    <div class="report-title"><i class="fas fa-credit-card"></i> DOANH THU THEO PHƯƠNG THỨC</div>
                    <ul class="summary-list">
                        ${(r.paymentSummary || [])
                          .map(
                            (p) => `
                            <li class="summary-item">
                                <span>${translatePaymentMethod(p.method)} (${p.count} đơn)</span>
                                <span class="font-bold">${formatVND(p.totalAmount)}</span>
                            </li>
                        `,
                          )
                          .join("")}
                    </ul>
                </div>

                <div class="report-section">
                    <div class="report-title"><i class="fas fa-star"></i> TOP SẢN PHẨM</div>
                    <ul class="summary-list">
                        ${(r.topProducts || [])
                          .map(
                            (p) => `
                            <li class="summary-item">
                                <span style="max-width: 70%; overflow: hidden; text-overflow: ellipsis; white-space: nowrap;">${p.productName}</span>
                                <span>x${p.quantity} - <span class="font-bold">${formatVND(p.totalAmount)}</span></span>
                            </li>
                        `,
                          )
                          .join("")}
                    </ul>
                </div>
            `;
      const printBtn = document.getElementById("btnPrintReport");
      if (printBtn) printBtn.onclick = () => window.print();
    }
  } catch (e) {
    content.innerHTML = '<div class="text-red-500">Lỗi khi tải báo cáo</div>';
  }
};

// Event Listeners
function initEventListeners() {
  const { btnOpenShift, btnCloseShift, btnSearch, btnReset } = getElements();

  if (btnOpenShift) {
    btnOpenShift.addEventListener("click", () => {
      document.getElementById("openingCash").value = 0;
      document.getElementById("openNote").value = "";
      const select = document.getElementById("openCashierId");
      if (select) select.value = "";
      document.getElementById("openShiftModal").classList.add("show");
    });
  }

  if (btnCloseShift) {
    btnCloseShift.addEventListener("click", () => {
      if (!currentShift) return;
      const expectedCash =
        (currentShift.openingCash || 0) + (currentShift.totalSales || 0);
      document.getElementById("closingCash").value = expectedCash;
      document.getElementById("closeNote").value = "";
      document.getElementById("closeShiftModal").classList.add("show");
    });
  }

  document
    .getElementById("btnConfirmOpen")
    ?.addEventListener("click", openShift);
  document
    .getElementById("btnConfirmClose")
    ?.addEventListener("click", closeShift);

  btnSearch?.addEventListener("click", () => {
    filters.status = document.getElementById("filterStatus").value;
    filters.cashierId = document.getElementById("filterCashier")?.value || "";
    filters.fromDate = document.getElementById("filterFromDate").value;
    filters.toDate = document.getElementById("filterToDate").value;
    pagination.page = 1;
    loadShifts();
  });

  btnReset?.addEventListener("click", () => {
    document.getElementById("filterStatus").value = "all";
    const cashierSelect = document.getElementById("filterCashier");
    if (cashierSelect) cashierSelect.value = "";
    document.getElementById("filterFromDate").value = "";
    document.getElementById("filterToDate").value = "";
    filters = { status: "all", cashierId: "", fromDate: "", toDate: "" };
    pagination.page = 1;
    loadShifts();
  });

  document.querySelectorAll(".modal-close").forEach((btn) => {
    btn.addEventListener("click", () => {
      document
        .querySelectorAll(".modal")
        .forEach((m) => m.classList.remove("show"));
    });
  });
}

// Helpers
function translatePaymentMethod(method) {
  const map = {
    CASH: "Tiền mặt",
    CARD: "Thẻ ngân hàng",
    TRANSFER: "Chuyển khoản",
    QR: "Quét mã QR",
  };
  return map[method] || method;
}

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

window.changePage = (page) => {
  if (page >= 1 && page <= pagination.totalPages) {
    pagination.page = page;
    loadShifts();
  }
};
