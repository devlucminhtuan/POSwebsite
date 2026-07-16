/**
 * Inventory Management JS
 * Kết nối trực tiếp với InventoryController.cs
 */

import { showToast, showLoading, formatDate, debounce } from "../utils.js";

// State quản lý dữ liệu
let inventory = [];
let summary = null;
let filters = {
  keyword: "",
  status: "all",
};

// DOM Elements
const inventoryTableBody = document.getElementById("inventoryTableBody");
const filterStatus = document.getElementById("filterStatus");
const searchKeyword = document.getElementById("searchKeyword");
const btnReset = document.getElementById("btnReset");

// Thống kê Elements
const statTotalItems = document.getElementById("statTotalItems");
const statLowStock = document.getElementById("statLowStock");
const statOutOfStock = document.getElementById("statOutOfStock");
const statTotalQty = document.getElementById("statTotalQty");

// Modals
const adjustModal = document.getElementById("adjustModal");
const thresholdModal = document.getElementById("thresholdModal");

// Khởi tạo trang
document.addEventListener("DOMContentLoaded", async () => {
  // Kiểm tra token
  const token = localStorage.getItem(
    window.CONFIG?.TOKEN_KEY || "supermarket_token",
  );
  if (!token) {
    window.top.location.href = "../../index.html";
    return;
  }

  await Promise.all([loadInventory(), loadSummary()]);

  initEventListeners();
});

// 1. Tải dữ liệu thống kê tổng quan
async function loadSummary() {
  try {
    const res = await fetch(`${window.CONFIG.API_BASE_URL}/inventory/summary`, {
      headers: {
        Authorization: `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`,
      },
    });
    const result = await res.json();
    if (result.success) {
      summary = result.data;
      updateSummaryUI();
    }
  } catch (e) {
    console.error("LỗI tải summary:", e);
  }
}

function updateSummaryUI() {
  if (!summary) return;
  if (statTotalItems)
    statTotalItems.textContent = (summary.totalProducts || 0).toLocaleString();
  if (statLowStock)
    statLowStock.textContent = (summary.lowStockCount || 0).toLocaleString();
  if (statOutOfStock)
    statOutOfStock.textContent = (
      summary.outOfStockCount || 0
    ).toLocaleString();
  if (statTotalQty)
    statTotalQty.textContent = (summary.totalQuantity || 0).toLocaleString();
}

// 2. Tải danh sách tồn kho có bộ lọc
async function loadInventory() {
  showLoading(true);
  try {
    const queryParams = new URLSearchParams();
    // Backend InventoryFilterRequest hỗ trợ các field này
    if (filters.status === "low") queryParams.append("lowStockOnly", "true");
    if (filters.status === "out") queryParams.append("outOfStockOnly", "true");

    const res = await fetch(
      `${window.CONFIG.API_BASE_URL}/inventory?${queryParams.toString()}`,
      {
        headers: {
          Authorization: `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`,
        },
      },
    );

    const result = await res.json();
    // Xử lý cả trường hợp API trả về trực tiếp mảng hoặc object có field data
    inventory = result.data || result;
    renderInventory();
  } catch (e) {
    console.error("LỗI tải danh sách tồn kho:", e);
    showToast("Không thể kết nối máy chủ", "error");
  } finally {
    showLoading(false);
  }
}

// 3. Hiển thị dữ liệu lên bảng
function renderInventory() {
  if (!inventoryTableBody) return;

  let displayData = Array.isArray(inventory) ? inventory : [];

  // Lọc local theo từ khóa (Search client-side cho mượt)
  if (filters.keyword) {
    const kw = filters.keyword.toLowerCase();
    displayData = displayData.filter(
      (item) =>
        (item.productName && item.productName.toLowerCase().includes(kw)) ||
        (item.productBarcode && item.productBarcode.toLowerCase().includes(kw)),
    );
  }

  if (displayData.length === 0) {
    inventoryTableBody.innerHTML = `
            <tr>
                <td colspan="7" class="text-center" style="padding: 40px;">
                    Không tìm thấy dữ liệu tồn kho
                </td>
            </tr>
        `;
    return;
  }

  inventoryTableBody.innerHTML = displayData
    .map(
      (item) => `
        <tr>
            <td><code>${item.productBarcode || "-"}</code></td>
            <td>
                <div class="font-medium">${item.productName}</div>
                <div class="text-muted" style="font-size: 11px;">${item.categoryName || "Chưa phân loại"}</div>
            </td>
            <td class="text-center">
                <span class="badge ${item.quantity <= item.minQuantity ? (item.quantity <= 0 ? "badge-danger" : "badge-warning") : "badge-success"}">
                    ${item.quantity.toLocaleString()}
                </span>
            </td>
            <td class="text-center">${item.minQuantity}</td>
            <td class="text-center">${item.maxQuantity}</td>
            <td>${formatDate(item.lastUpdated, true)}</td>
            <td class="text-center">
                <div style="display: flex; gap: 5px; justify-content: center;">
                    <button class="btn-edit" onclick="openAdjustModal(${item.productId}, '${item.productName}', ${item.quantity})" title="Điều chỉnh">
                        <i class="fas fa-sync-alt"></i>
                    </button>
                    <button class="btn-edit" onclick="openThresholdModal(${item.id}, '${item.productName}', ${item.minQuantity}, ${item.maxQuantity})" title="Định mức">
                        <i class="fas fa-cog"></i>
                    </button>
                </div>
            </td>
        </tr>
    `,
    )
    .join("");
}

// 4. Đăng ký sự kiện
function initEventListeners() {
  if (searchKeyword) {
    searchKeyword.addEventListener(
      "input",
      debounce((e) => {
        filters.keyword = e.target.value;
        renderInventory();
      }, 300),
    );
  }

  if (filterStatus) {
    filterStatus.addEventListener("change", (e) => {
      filters.status = e.target.value;
      loadInventory();
    });
  }

  if (btnReset) {
    btnReset.addEventListener("click", () => {
      searchKeyword.value = "";
      filterStatus.value = "all";
      filters.keyword = "";
      filters.status = "all";
      loadInventory();
      loadSummary();
    });
  }

  // Chọn loại điều chỉnh (Nhập/Xuất/Kiểm)
  const adjustTypeButtons = document.querySelectorAll(".adjust-type-btn");
  adjustTypeButtons.forEach((btn) => {
    btn.addEventListener("click", () => {
      adjustTypeButtons.forEach((b) => b.classList.remove("active"));
      btn.classList.add("active");
    });
  });

  // Form điều chỉnh tồn kho
  const adjustForm = document.getElementById("adjustForm");
  if (adjustForm) {
    adjustForm.addEventListener("submit", handleAdjustSubmit);
  }

  // Form cài đặt định mức
  const thresholdForm = document.getElementById("thresholdForm");
  if (thresholdForm) {
    thresholdForm.addEventListener("submit", handleThresholdSubmit);
  }
}

// 5. Xử lý Modal Điều chỉnh
window.openAdjustModal = (productId, productName, currentQty) => {
  document.getElementById("adjustProductId").value = productId;
  document.getElementById("adjustProductName").value = productName;
  document.getElementById("currentStock").textContent = currentQty;
  document.getElementById("adjustQuantity").value = "";
  document.getElementById("adjustNote").value = "";

  // Mặc định là NHẬP THÊM
  const adjustTypeButtons = document.querySelectorAll(".adjust-type-btn");
  adjustTypeButtons.forEach((b) => b.classList.remove("active"));
  document
    .querySelector('.adjust-type-btn[data-type="IN"]')
    .classList.add("active");

  adjustModal.classList.add("show");
};

async function handleAdjustSubmit(e) {
  e.preventDefault();
  const productId = document.getElementById("adjustProductId").value;
  const changeType = document.querySelector(".adjust-type-btn.active").dataset
    .type;
  const quantity = parseInt(document.getElementById("adjustQuantity").value);
  const note = document.getElementById("adjustNote").value;

  try {
    const res = await fetch(`${window.CONFIG.API_BASE_URL}/inventory/adjust`, {
      method: "POST",
      headers: {
        "Content-Type": "application/json",
        Authorization: `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`,
      },
      body: JSON.stringify({
        productId: parseInt(productId),
        changeType,
        quantity,
        note,
      }),
    });

    const result = await res.json();
    if (result.success || res.ok) {
      showToast("Cập nhật tồn kho thành công", "success");
      window.closeModal("adjustModal");
      loadInventory();
      loadSummary();
    } else {
      showToast(result.message || "Cập nhật thất bại", "error");
    }
  } catch (e) {
    showToast("LỗI kết nối máy chủ", "error");
  }
}

// 6. Xử lý Modal Định mức
window.openThresholdModal = (id, productName, min, max) => {
  document.getElementById("thresholdInventoryId").value = id;
  document.getElementById("thresholdProductName").value = productName;
  document.getElementById("minQty").value = min;
  document.getElementById("maxQty").value = max;
  thresholdModal.classList.add("show");
};

async function handleThresholdSubmit(e) {
  e.preventDefault();
  const id = document.getElementById("thresholdInventoryId").value;
  const minQuantity = parseInt(document.getElementById("minQty").value);
  const maxQuantity = parseInt(document.getElementById("maxQty").value);

  try {
    const res = await fetch(
      `${window.CONFIG.API_BASE_URL}/inventory/${id}/thresholds`,
      {
        method: "PUT",
        headers: {
          "Content-Type": "application/json",
          Authorization: `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`,
        },
        body: JSON.stringify({ minQuantity, maxQuantity }),
      },
    );

    const result = await res.json();
    if (result.success || res.ok) {
      showToast("Cài đặt định mức thành công", "success");
      window.closeModal("thresholdModal");
      loadInventory();
    } else {
      showToast(result.message || "Cập nhật thất bại", "error");
    }
  } catch (e) {
    showToast("LỗI kết nối máy chủ", "error");
  }
}

// Helper đóng modal
window.closeModal = (modalId) => {
  document.getElementById(modalId).classList.remove("show");
};
