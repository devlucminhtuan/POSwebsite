/**
 * QR Payment Logs Management JS
 */

import {
  showToast,
  showLoading,
  formatDate,
  formatVND,
  confirmDialog,
  hasRole,
} from "../utils.js";

// State
let currentPage = 1;
const pageSize = 20;
let totalPages = 1;
const isAdmin = hasRole("Admin") || hasRole("Manager");

let filters = {
  userId: "",
  accountId: "",
  isConfirmed: "",
  fromDate: "",
  toDate: "",
};

// DOM Elements
const tableBody = document.getElementById("qrLogTableBody");
const filterUser = document.getElementById("filterUser");
const filterAccount = document.getElementById("filterAccount");
const filterStatus = document.getElementById("filterStatus");
const fromDateInput = document.getElementById("fromDate");
const toDateInput = document.getElementById("toDate");
const btnFilter = document.getElementById("btnFilter");
const btnPrev = document.getElementById("btnPrev");
const btnNext = document.getElementById("btnNext");
const pageInfo = document.getElementById("pageInfo");

// Modals
const confirmModal = document.getElementById("confirmModal");
const confirmForm = document.getElementById("confirmForm");
const detailModal = document.getElementById("detailModal");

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

  // Set default dates (today)
  const today = new Date().toISOString().split("T")[0];
  fromDateInput.value = today;
  toDateInput.value = today;
  filters.fromDate = today;
  filters.toDate = today;

  // Load setup data
  if (isAdmin) {
    await Promise.all([loadUsers(), loadAccounts(), loadStats()]);
    document.getElementById("statsArea").style.display = "grid";
  } else {
    document.getElementById("accountFilterGroup").style.display = "none";
  }

  await loadQrLogs();
  initEventListeners();
});

function initEventListeners() {
  btnFilter.addEventListener("click", () => {
    currentPage = 1;
    updateFilters();
    loadQrLogs();
    if (isAdmin) loadStats();
  });

  btnReset.addEventListener("click", () => {
    // Reset inputs to empty
    filterUser.value = "";
    filterAccount.value = "";
    filterStatus.value = "";
    fromDateInput.value = "";
    toDateInput.value = "";

    // Reset state
    currentPage = 1;
    updateFilters();

    // Reload
    loadQrLogs();
    if (isAdmin) loadStats();
    showToast("Đã làm mới dữ liệu (Xem tất cả)", "info");
  });

  btnPrev.addEventListener("click", () => {
    if (currentPage > 1) {
      currentPage--;
      loadQrLogs();
    }
  });

  btnNext.addEventListener("click", () => {
    if (currentPage < totalPages) {
      currentPage++;
      loadQrLogs();
    }
  });

  // Modal closures
  document
    .getElementById("btnCloseModal")
    .addEventListener("click", () => confirmModal.classList.remove("show"));
  document
    .getElementById("btnCancelModal")
    .addEventListener("click", () => confirmModal.classList.remove("show"));
  document
    .getElementById("btnCloseDetail")
    .addEventListener("click", () => detailModal.classList.remove("show"));

  confirmForm.addEventListener("submit", handleConfirmSubmit);
}

function updateFilters() {
  filters.userId = filterUser.value;
  filters.accountId = filterAccount.value;
  filters.isConfirmed = filterStatus.value;
  filters.fromDate = fromDateInput.value;
  filters.toDate = toDateInput.value;
}

async function loadUsers() {
  try {
    const res = await fetch(`${window.CONFIG.API_BASE_URL}/Users`, {
      headers: {
        Authorization: `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`,
      },
    });
    const users = await res.json();
    filterUser.innerHTML =
      '<option value="">Tất cả nhân viên</option>' +
      users
        .map((u) => `<option value="${u.id}">${u.fullName}</option>`)
        .join("");
  } catch (e) {}
}

async function loadAccounts() {
  try {
    const res = await fetch(`${window.CONFIG.API_BASE_URL}/PaymentAccounts`, {
      headers: {
        Authorization: `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`,
      },
    });
    const data = await res.json();
    filterAccount.innerHTML =
      '<option value="">Tất cả tài khoản</option>' +
      data.data
        .map((a) => `<option value="${a.id}">${a.accountName}</option>`)
        .join("");
  } catch (e) {}
}

async function loadStats() {
  try {
    const res = await fetch(
      `${window.CONFIG.API_BASE_URL}/QrLogs/statistics/by-account?fromDate=${filters.fromDate}&toDate=${filters.toDate}`,
      {
        headers: {
          Authorization: `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`,
        },
      },
    );
    const data = await res.json();
    if (data.success && data.data.length > 0) {
      const totalAmount = data.data.reduce(
        (sum, item) => sum + item.totalAmount,
        0,
      );
      const totalCount = data.data.reduce(
        (sum, item) => sum + item.totalTransactions,
        0,
      );

      document.getElementById("statTotalAmount").textContent =
        formatVND(totalAmount);
      document.getElementById("statTotalCount").textContent = totalCount;
      document.getElementById("statTopAccount").textContent =
        data.data[0].accountHolderName + " (" + data.data[0].bankName + ")";
    } else {
      document.getElementById("statTotalAmount").textContent = "0đ";
      document.getElementById("statTotalCount").textContent = "0";
      document.getElementById("statTopAccount").textContent = "Chưa có dữ liệu";
    }
  } catch (e) {}
}

async function loadQrLogs() {
  showLoading(true);
  const queryString = new URLSearchParams({
    page: currentPage,
    pageSize: pageSize,
    ...filters,
  }).toString();

  try {
    const res = await fetch(
      `${window.CONFIG.API_BASE_URL}/QrLogs?${queryString}`,
      {
        headers: {
          Authorization: `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`,
        },
      },
    );
    const data = await res.json();

    if (data.success) {
      renderLogs(data.data);
      totalPages = data.totalPages;
      updatePaginationUI(data);
    }
  } catch (e) {
    tableBody.innerHTML =
      '<tr><td colspan="7" class="text-center text-danger">Lỗi kết nối server</td></tr>';
  } finally {
    showLoading(false);
  }
}

function renderLogs(logs) {
  if (logs.length === 0) {
    tableBody.innerHTML =
      '<tr><td colspan="7" class="text-center">Không tìm thấy giao dịch nào</td></tr>';
    return;
  }

  tableBody.innerHTML = logs
    .map((log) => {
      const isExpired =
        !log.isConfirmed && new Date(log.expiresAt) < new Date();
      let statusHtml = "";
      if (log.isConfirmed) {
        statusHtml =
          '<span class="status-badge status-confirmed">Thành công</span>';
      } else if (isExpired) {
        statusHtml = '<span class="status-badge status-expired">Hết hạn</span>';
      } else {
        statusHtml =
          '<span class="status-badge status-pending">Chờ nhận tiền</span>';
      }

      return `
            <tr>
                <td class="text-sm">
                    <div class="font-medium">${formatDate(log.createdAt, true)}</div>
                    <div class="text-xs text-muted">Hết hạn: ${new Date(log.expiresAt).toLocaleTimeString("vi-VN")}</div>
                </td>
                <td><div class="font-medium">${log.createdByUserName}</div></td>
                <td>
                    <div class="text-sm font-bold">${log.accountName || "N/A"}</div>
                    <div class="text-xs text-muted">${log.bankName} - ${log.accountNumber}</div>
                </td>
                <td class="text-right font-bold text-primary">${formatVND(log.amount)}</td>
                <td class="text-sm"><code>${log.description}</code></td>
                <td class="text-center">${statusHtml}</td>
                <td class="text-center">
                    <div class="flex justify-center gap-2">
                        <button class="btn btn-secondary btn-sm" onclick="viewDetail(${log.id})" title="Xem chi tiết">
                            <i class="fas fa-info-circle"></i>
                        </button>
                        ${
                          !log.isConfirmed
                            ? `
                            <button class="btn btn-primary btn-sm" onclick="openConfirmModal(${log.id}, ${log.amount}, '${log.description}')" title="Xác nhận đã nhận tiền">
                                <i class="fas fa-check"></i>
                            </button>
                        `
                            : ""
                        }
                    </div>
                </td>
            </tr>
        `;
    })
    .join("");
}

function updatePaginationUI(data) {
  const start = (data.page - 1) * data.pageSize + 1;
  const end = Math.min(data.page * data.pageSize, data.totalCount);
  pageInfo.textContent = `Hiển thị ${data.totalCount > 0 ? start : 0} - ${end} của ${data.totalCount} bản ghi`;

  btnPrev.disabled = data.page <= 1;
  btnNext.disabled = data.page >= data.totalPages;
}

window.openConfirmModal = (id, amount, desc) => {
  document.getElementById("confirmLogId").value = id;
  document.getElementById("confirmAmount").textContent = formatVND(amount);
  document.getElementById("confirmDesc").textContent = desc;
  confirmModal.classList.add("show");
};

async function handleConfirmSubmit(e) {
  e.preventDefault();
  const id = document.getElementById("confirmLogId").value;
  const request = {
    referenceCode: document.getElementById("refCode").value,
    note: document.getElementById("note").value,
  };

  try {
    showLoading(true, "Đang xác nhận...");
    const res = await fetch(
      `${window.CONFIG.API_BASE_URL}/QrLogs/${id}/confirm`,
      {
        method: "POST",
        headers: {
          "Content-Type": "application/json",
          Authorization: `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`,
        },
        body: JSON.stringify(request),
      },
    );

    const data = await res.json();
    if (data.success) {
      showToast("Đã xác nhận thanh toán thành công!", "success");
      confirmModal.classList.remove("show");
      await loadQrLogs();
      if (isAdmin) loadStats();
    } else {
      showToast(data.message || "Không thể xác nhận", "error");
    }
  } catch (e) {
    showToast("Lỗi kết nối server", "error");
  } finally {
    showLoading(false);
  }
}

window.viewDetail = async (id) => {
  showLoading(true);
  try {
    const res = await fetch(`${window.CONFIG.API_BASE_URL}/QrLogs/${id}`, {
      headers: {
        Authorization: `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`,
      },
    });
    const data = await res.json();
    if (data.success) {
      const log = data.data;
      let html = `
                <div class="space-y-4">
                    <div class="grid grid-cols-2 gap-4">
                        <div><p class="text-xs text-muted uppercase font-bold">Mã Hóa đơn</p><p class="font-medium">#${log.invoiceId || "N/A"}</p></div>
                        <div><p class="text-xs text-muted uppercase font-bold">Số tiền</p><p class="font-bold text-primary text-lg">${formatVND(log.amount)}</p></div>
                    </div>
                    <div class="border-top border-gray-100 pt-3">
                        <p class="text-xs text-muted uppercase font-bold mb-1">Tài khoản thụ hưởng</p>
                        <p class="font-medium">${log.bankName} - ${log.accountNumber}</p>
                        <p class="text-sm uppercase">${log.accountHolderName}</p>
                        <p class="text-sm text-gray-500">Nội dung: <code>${log.description}</code></p>
                    </div>
                    <div class="border-top border-gray-100 pt-3">
                        <p class="text-xs text-muted uppercase font-bold mb-1">Thông tin tạo</p>
                        <p class="text-sm">Người tạo: <b>${log.createdByUserName}</b></p>
                        <p class="text-sm">Lúc: ${formatDate(log.createdAt, true)}</p>
                    </div>
                    ${
                      log.isConfirmed
                        ? `
                    <div class="mt-4 p-3 bg-green-50 rounded-lg border border-green-100">
                        <p class="text-xs text-green-600 uppercase font-bold mb-2">Thông tin xác nhận</p>
                        <div class="space-y-1">
                            <p class="text-sm">Người xác nhận: <b>${log.confirmedByUserName}</b></p>
                            <p class="text-sm">Lúc: ${formatDate(log.confirmedAt, true)}</p>
                            <p class="text-sm">Mã tham chiếu: <code class="text-green-700">${log.referenceCode || "N/A"}</code></p>
                            ${log.note ? `<p class="text-sm italic">Ghi chú: ${log.note}</p>` : ""}
                        </div>
                    </div>
                    `
                        : `
                    <div class="mt-4 p-3 bg-orange-50 rounded-lg border border-orange-100">
                        <p class="text-sm text-orange-700"><i class="fas fa-clock mr-2"></i>Chờ khách hàng chuyển khoản hoặc nhân viên xác nhận thủ công.</p>
                    </div>
                    `
                    }
                </div>
            `;
      document.getElementById("detailBody").innerHTML = html;
      detailModal.classList.add("show");
    }
  } catch (e) {
    showToast("Không thể tải chi tiết", "error");
  } finally {
    showLoading(false);
  }
};

// Global exports
window.viewDetail = window.viewDetail;
window.openConfirmModal = window.openConfirmModal;
