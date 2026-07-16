/**
 * Payment Accounts Management JS
 */

import { showToast, showLoading, confirmDialog } from "../utils.js";

// State
let accounts = [];
let supportedBanks = [];

// DOM Elements
const accountsGrid = document.getElementById("accountsGrid");
const emptyState = document.getElementById("emptyState");
const accountModal = document.getElementById("accountModal");
const accountForm = document.getElementById("accountForm");
const modalTitle = document.getElementById("modalTitle");
const btnAddAccount = document.getElementById("btnAddAccount");
const btnCloseModal = document.getElementById("btnCloseModal");
const btnCancelModal = document.getElementById("btnCancelModal");
const bankSelect = document.getElementById("bankSelect");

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

  await loadBanks();
  await loadAccounts();
  initEventListeners();
});

async function loadBanks() {
  try {
    const res = await fetch(`${window.CONFIG.API_BASE_URL}/POS/banks`);
    const data = await res.json();
    if (data.success) {
      supportedBanks = data.data;
      bankSelect.innerHTML =
        '<option value="">-- Chọn ngân hàng --</option>' +
        supportedBanks
          .map((b) => `<option value="${b.bin}">${b.name} (${b.code})</option>`)
          .join("");
    }
  } catch (e) {
    console.error("Error loading banks:", e);
  }
}

function initEventListeners() {
  btnAddAccount.addEventListener("click", () => openModal("add"));
  btnCloseModal.addEventListener("click", closeModal);
  btnCancelModal.addEventListener("click", closeModal);
  accountForm.addEventListener("submit", handleFormSubmit);

  // Auto fill BIN and Code when bank is selected
  bankSelect.addEventListener("change", (e) => {
    const bin = e.target.value;
    const bank = supportedBanks.find((b) => b.bin === bin);
    if (bank) {
      document.getElementById("bankName").value = bank.name;
      document.getElementById("bankCode").value = bank.code;
      document.getElementById("bankBin").value = bank.bin;
    } else {
      document.getElementById("bankName").value = "";
      document.getElementById("bankCode").value = "";
      document.getElementById("bankBin").value = "";
    }
  });
}

async function loadAccounts() {
  showLoading(true);
  try {
    const res = await fetch(`${window.CONFIG.API_BASE_URL}/PaymentAccounts`, {
      headers: {
        Authorization: `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`,
      },
    });

    if (res.ok) {
      const data = await res.json();
      accounts = data.data;
      renderAccounts();
    } else {
      showToast("Không thể tải danh sách tài khoản", "error");
    }
  } catch (e) {
    console.error("Error loading accounts:", e);
    showToast("Lỗi kết nối server", "error");
  } finally {
    showLoading(false);
  }
}

function renderAccounts() {
  if (accounts.length === 0) {
    accountsGrid.innerHTML = "";
    emptyState.style.display = "block";
    return;
  }

  emptyState.style.display = "none";
  accountsGrid.innerHTML = accounts
    .map(
      (acc) => `
        <div class="account-card ${acc.isDefault ? "is-default" : ""}">
            ${acc.isDefault ? '<span class="default-badge">Mặc định</span>' : ""}
            <div class="flex items-start gap-4 mb-4">
                <div class="bank-logo">
                    <i class="fas fa-university"></i>
                </div>
                <div>
                    <h4 class="font-bold text-gray-900">${acc.accountName}</h4>
                    <p class="text-sm text-primary font-medium">${acc.bankName} ${acc.bankCode ? `(${acc.bankCode})` : ""}</p>
                </div>
            </div>
            
            <div class="space-y-2 mb-6">
                <div class="flex justify-between text-sm">
                    <span class="text-muted">Số tài khoản:</span>
                    <span class="font-mono font-bold">${acc.accountNumber}</span>
                </div>
                <div class="flex justify-between text-sm">
                    <span class="text-muted">Chủ tài khoản:</span>
                    <span class="font-medium uppercase">${acc.accountHolderName}</span>
                </div>
                <div class="flex justify-between text-sm">
                    <span class="text-muted">Trạng thái:</span>
                    <span class="status-badge ${acc.isActive ? "status-active" : "status-inactive"}">
                        ${acc.isActive ? "Đang hoạt động" : "Đã khóa"}
                    </span>
                </div>
            </div>

            <div class="flex gap-2 pt-4 border-top border-gray-100">
                <button class="btn btn-secondary btn-sm flex-1" onclick="editAccount(${acc.id})">
                    <i class="fas fa-edit"></i> Sửa
                </button>
                ${
                  !acc.isDefault
                    ? `
                    <button class="btn btn-secondary btn-sm flex-1" onclick="setDefault(${acc.id})">
                        <i class="fas fa-check-circle"></i> Mặc định
                    </button>
                    <button class="btn btn-secondary btn-sm" style="color: #dc2626;" onclick="deleteAccount(${acc.id})">
                        <i class="fas fa-trash"></i>
                    </button>
                `
                    : ""
                }
            </div>
        </div>
    `,
    )
    .join("");
}

function openModal(mode, data = null) {
  accountForm.reset();
  document.getElementById("accountId").value = "";
  document.getElementById("activeToggle").style.display =
    mode === "add" ? "none" : "flex";

  if (mode === "add") {
    modalTitle.textContent = "Thêm tài khoản thanh toán";
    document.getElementById("isActive").checked = true;
  } else {
    modalTitle.textContent = "Chỉnh sửa tài khoản";
    document.getElementById("accountId").value = data.id;
    document.getElementById("accountName").value = data.accountName;

    // Match bank select by BIN
    if (bankSelect) bankSelect.value = data.bankBin || "";
    document.getElementById("bankName").value = data.bankName;
    document.getElementById("bankCode").value = data.bankCode || "";

    document.getElementById("accountNumber").value = data.accountNumber;
    document.getElementById("bankBin").value = data.bankBin || "";
    document.getElementById("accountHolderName").value = data.accountHolderName;
    document.getElementById("description").value = data.description || "";
    document.getElementById("isDefault").checked = data.isDefault;
    document.getElementById("isActive").checked = data.isActive;
  }

  accountModal.classList.add("show");
}

function closeModal() {
  accountModal.classList.remove("show");
}

async function handleFormSubmit(e) {
  e.preventDefault();

  const id = document.getElementById("accountId").value;
  const isEdit = !!id;

  const accountData = {
    accountName: document.getElementById("accountName").value,
    bankName: document.getElementById("bankName").value,
    bankCode: document.getElementById("bankCode").value,
    accountNumber: document.getElementById("accountNumber").value,
    bankBin: document.getElementById("bankBin").value,
    accountHolderName: document.getElementById("accountHolderName").value,
    description: document.getElementById("description").value,
    isDefault: document.getElementById("isDefault").checked,
    isActive: document.getElementById("isActive").checked,
  };

  try {
    showLoading(true, "Đang lưu thông tin...");
    const url = isEdit
      ? `${window.CONFIG.API_BASE_URL}/PaymentAccounts/${id}`
      : `${window.CONFIG.API_BASE_URL}/PaymentAccounts`;

    const res = await fetch(url, {
      method: isEdit ? "PUT" : "POST",
      headers: {
        "Content-Type": "application/json",
        Authorization: `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`,
      },
      body: JSON.stringify(accountData),
    });

    const data = await res.json();
    if (res.ok || data.success) {
      showToast(
        isEdit ? "Đã cập nhật tài khoản" : "Đã thêm tài khoản mới",
        "success",
      );
      closeModal();
      await loadAccounts();
    } else {
      showToast(data.message || "Lỗi khi lưu tài khoản", "error");
    }
  } catch (e) {
    showToast("Lỗi kết nối server", "error");
  } finally {
    showLoading(false);
  }
}

window.editAccount = async (id) => {
  showLoading(true);
  try {
    const res = await fetch(
      `${window.CONFIG.API_BASE_URL}/PaymentAccounts/${id}`,
      {
        headers: {
          Authorization: `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`,
        },
      },
    );
    const data = await res.json();
    if (data.success) {
      openModal("edit", data.data);
    }
  } catch (e) {
    showToast("Không thể tải thông tin tài khoản", "error");
  } finally {
    showLoading(false);
  }
};

window.setDefault = (id) => {
  confirmDialog("Đặt tài khoản này làm mặc định để thanh toán?", async () => {
    showLoading(true);
    try {
      const res = await fetch(
        `${window.CONFIG.API_BASE_URL}/PaymentAccounts/${id}/set-default`,
        {
          method: "POST",
          headers: {
            Authorization: `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`,
          },
        },
      );
      if (res.ok) {
        showToast("Đã đổi tài khoản mặc định", "success");
        await loadAccounts();
      }
    } catch (e) {
      showToast("Lỗi kết nối server", "error");
    } finally {
      showLoading(false);
    }
  });
};

window.deleteAccount = (id) => {
  confirmDialog("Xóa tài khoản thanh toán này?", async () => {
    showLoading(true);
    try {
      const res = await fetch(
        `${window.CONFIG.API_BASE_URL}/PaymentAccounts/${id}`,
        {
          method: "DELETE",
          headers: {
            Authorization: `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`,
          },
        },
      );
      const data = await res.json();
      if (res.ok || data.success) {
        showToast("Đã xóa tài khoản", "success");
        await loadAccounts();
      } else {
        showToast(data.message || "Không thể xóa tài khoản", "error");
      }
    } catch (e) {
      showToast("Lỗi kết nối server", "error");
    } finally {
      showLoading(false);
    }
  });
};

// Expose globals
window.editAccount = window.editAccount;
window.setDefault = window.setDefault;
window.deleteAccount = window.deleteAccount;
