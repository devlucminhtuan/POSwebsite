/**
 * Products Management JS
 * Phase 1: Foundation
 */

import {
  showToast,
  showLoading,
  formatVND,
  confirmDialog,
  debounce,
  hasPermission,
} from "../utils.js";

// State
let products = [];
let categories = [];
let filters = {
  keyword: "",
  categoryId: "",
  isActive: "true",
};

// Permissions
const canCreate = hasPermission("products.create");
const canEdit = hasPermission("products.edit");
const canDelete = hasPermission("products.delete");

// DOM Elements
const productTableBody = document.getElementById("productTableBody");
const productModal = document.getElementById("productModal");
const productForm = document.getElementById("productForm");
const modalTitle = document.getElementById("modalTitle");
const filterCategory = document.getElementById("filterCategory");
const filterStatus = document.getElementById("filterStatus");
const searchKeyword = document.getElementById("searchKeyword");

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

  // Load categories and products first
  await loadCategories();
  await loadProducts();
  initEventListeners();
});

// Load Categories
async function loadCategories() {
  try {
    const res = await fetch(`${window.CONFIG.API_BASE_URL}/categories`, {
      headers: {
        Authorization: `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`,
      },
    });
    const data = await res.json();
    categories = data.data || [];

    // Render category options in filter and modal
    const options = categories
      .map((c) => `<option value="${c.id}">${c.name}</option>`)
      .join("");
    if (filterCategory) filterCategory.innerHTML += options;

    const categorySelect = document.getElementById("categoryId");
    if (categorySelect) {
      categorySelect.innerHTML =
        `<option value="">-- Chọn danh mục --</option>` + options;
    }
  } catch (e) {
    console.error("Error loading categories:", e);
    showToast("Không thể tải danh sách danh mục", "error");
  }
}

// Load Products
async function loadProducts() {
  showLoading(true);
  try {
    const res = await fetch(`${window.CONFIG.API_BASE_URL}/products`, {
      headers: {
        Authorization: `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`,
      },
    });
    const data = await res.json();
    products = data.data || [];
    renderProducts();
  } catch (e) {
    console.error("Error loading products:", e);
    showToast("Không thể tải danh sách sản phẩm", "error");
  } finally {
    showLoading(false);
  }
}

async function parseApiResponse(res, fallbackMessage) {
  const contentType = res.headers.get("content-type") || "";
  let data = null;

  if (contentType.includes("application/json")) {
    try {
      data = await res.json();
    } catch {
      data = null;
    }
  } else {
    try {
      const text = await res.text();
      data = text ? { message: text } : null;
    } catch {
      data = null;
    }
  }

  if (!res.ok) {
    if (res.status === 401) {
      throw new Error(data?.message || "Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.");
    }

    if (res.status === 403) {
      throw new Error(data?.message || "Bạn không có quyền thực hiện thao tác này.");
    }

    throw new Error(data?.message || fallbackMessage);
  }

  return data;
}

// Render Products
function renderProducts() {
  let filtered = products;

  // Re-check permissions to be safe
  const canEditLocal = hasPermission("products.edit");
  const canDeleteLocal = hasPermission("products.delete");

  // Apply filters
  if (filters.keyword) {
    const kw = filters.keyword.toLowerCase();
    filtered = filtered.filter(
      (p) =>
        (p.name && p.name.toLowerCase().includes(kw)) ||
        (p.barcode && p.barcode.toLowerCase().includes(kw)),
    );
  }

  if (filters.categoryId) {
    filtered = filtered.filter(
      (p) =>
        p.category?.id == filters.categoryId ||
        p.categoryId == filters.categoryId,
    );
  }

  if (filters.isActive !== "all") {
    const active = filters.isActive === "true";
    filtered = filtered.filter((p) => p.isActive === active);
  }

  if (filtered.length === 0) {
    productTableBody.innerHTML = `
            <tr>
                <td colspan="9" class="text-center" style="padding: 40px;">
                    <i class="fas fa-box-open" style="font-size: 48px; color: #d1d5db; margin-bottom: 16px; display: block;"></i>
                    Không tìm thấy sản phẩm nào
                </td>
            </tr>
        `;
    return;
  }

  productTableBody.innerHTML = filtered
    .map(
      (p) => `
        <tr>
            <td><code>${p.barcode || "-"}</code></td>
            <td class="font-medium">${p.name}</td>
            <td><span class="badge badge-secondary">${p.category?.name || "Chưa phân loại"}</span></td>
            <td>${p.unit}</td>
            <td class="text-right">${formatVND(p.costPrice)}</td>
            <td class="text-right font-bold text-primary">${formatVND(p.sellPrice)}</td>
            <td class="text-center">
                <span class="badge ${p.stockQuantity <= 10 ? "badge-danger" : "badge-success"}">
                    ${p.stockQuantity}
                </span>
            </td>
            <td class="text-center">
                <span class="badge ${p.isActive ? "badge-success" : "badge-secondary"}">
                    ${p.isActive ? "Kinh doanh" : "Ngừng bán"}
                </span>
            </td>
            <td class="text-center">
                <div class="actions">
                    ${
                      canEditLocal
                        ? `
                        <button class="btn-edit" onclick="editProduct(${p.id})" title="Chỉnh sửa">
                            <i class="fas fa-edit"></i>
                        </button>
                    `
                        : ""
                    }
                    ${
                      canDeleteLocal
                        ? `
                        <button class="btn-delete" onclick="deleteProduct(${p.id})" title="Xóa">
                            <i class="fas fa-trash"></i>
                        </button>
                    `
                        : ""
                    }
                    ${!canEditLocal && !canDeleteLocal ? '<span class="text-muted"><i class="fas fa-lock"></i></span>' : ""}
                </div>
            </td>
        </tr>
    `,
    )
    .join("");
}

// Event Listeners
function initEventListeners() {
  // User menu toggle
  const userInfo = document.getElementById("userInfo");
  if (userInfo) {
    userInfo.addEventListener("click", (e) => {
      e.stopPropagation();
      const dropdown = document.getElementById("userDropdown");
      if (dropdown) dropdown.classList.toggle("show");
    });
  }

  document.addEventListener("click", () => {
    const dropdown = document.getElementById("userDropdown");
    if (dropdown) dropdown.classList.remove("show");
  });

  // Logout
  const logoutBtn = document.getElementById("logoutBtn");
  if (logoutBtn) {
    logoutBtn.addEventListener("click", (e) => {
      e.preventDefault();
      localStorage.clear();
      window.location.href = "../../index.html";
    });
  }

  // Sidebar toggle (for mobile)
  const sidebarToggle = document.getElementById("sidebarToggle");
  if (sidebarToggle) {
    sidebarToggle.addEventListener("click", () => {
      document.body.classList.toggle("sidebar-open");
    });
  }

  // Add button
  const btnAddProduct = document.getElementById("btnAddProduct");
  if (btnAddProduct) {
    btnAddProduct.addEventListener("click", () => {
      openModal("add");
    });
  }

  // Close modal
  const btnCloseModal = document.getElementById("btnCloseModal");
  if (btnCloseModal) btnCloseModal.addEventListener("click", closeModal);

  const btnCancelModal = document.getElementById("btnCancelModal");
  if (btnCancelModal) btnCancelModal.addEventListener("click", closeModal);

  // Form submit
  if (productForm) productForm.addEventListener("submit", handleFormSubmit);

  // Filter events
  if (searchKeyword) {
    searchKeyword.addEventListener(
      "input",
      debounce((e) => {
        filters.keyword = e.target.value;
        renderProducts();
      }, 300),
    );
  }

  if (filterCategory) {
    filterCategory.addEventListener("change", (e) => {
      filters.categoryId = e.target.value;
      renderProducts();
    });
  }

  if (filterStatus) {
    filterStatus.addEventListener("change", (e) => {
      filters.isActive = e.target.value;
      renderProducts();
    });
  }

  const btnResetFilter = document.getElementById("btnResetFilter");
  if (btnResetFilter) {
    btnResetFilter.addEventListener("click", () => {
      if (searchKeyword) searchKeyword.value = "";
      if (filterCategory) filterCategory.value = "";
      if (filterStatus) filterStatus.value = "true";
      filters = { keyword: "", categoryId: "", isActive: "true" };
      renderProducts();
    });
  }

  // Generate Barcode
  const btnGenBarcode = document.getElementById("btnGenBarcode");
  if (btnGenBarcode) {
    btnGenBarcode.addEventListener("click", () => {
      const barcode =
        "893" +
        Math.floor(Math.random() * 1000000000)
          .toString()
          .padStart(10, "0");
      const barcodeInput = document.getElementById("barcode");
      if (barcodeInput) barcodeInput.value = barcode;
    });
  }
}

// Modal Functions
function openModal(mode, data = null) {
  if (productForm) productForm.reset();
  const productIdInput = document.getElementById("productId");
  if (productIdInput) productIdInput.value = "";

  const isActiveInput = document.getElementById("isActive");
  const stockQuantityInput = document.getElementById("stockQuantity");

  if (mode === "add") {
    if (modalTitle) modalTitle.textContent = "Thêm sản phẩm mới";
    if (isActiveInput) isActiveInput.checked = true;
    if (stockQuantityInput) stockQuantityInput.disabled = false;
  } else {
    if (modalTitle) modalTitle.textContent = "Chỉnh sửa sản phẩm";
    if (productIdInput) productIdInput.value = data.id;

    const nameInput = document.getElementById("name");
    if (nameInput) nameInput.value = data.name;

    const barcodeInput = document.getElementById("barcode");
    if (barcodeInput) barcodeInput.value = data.barcode || "";

    const categoryIdInput = document.getElementById("categoryId");
    if (categoryIdInput) categoryIdInput.value = data.category?.id || "";

    const unitInput = document.getElementById("unit");
    if (unitInput) unitInput.value = data.unit;

    const costPriceInput = document.getElementById("costPrice");
    if (costPriceInput) costPriceInput.value = data.costPrice;

    const sellPriceInput = document.getElementById("sellPrice");
    if (sellPriceInput) sellPriceInput.value = data.sellPrice;

    const descriptionInput = document.getElementById("description");
    if (descriptionInput) descriptionInput.value = data.description || "";

    if (isActiveInput) isActiveInput.checked = data.isActive;

    // Stock quantity should not be edited directly for existing products
    if (stockQuantityInput) {
      stockQuantityInput.value = data.stockQuantity;
      stockQuantityInput.disabled = true;
    }
  }

  if (productModal) productModal.classList.add("show");
}

function closeModal() {
  if (productModal) productModal.classList.remove("show");
}

// API Functions
async function handleFormSubmit(e) {
  e.preventDefault();

  const id = document.getElementById("productId").value;
  const isEdit = !!id;

  const productData = {
    name: document.getElementById("name").value,
    barcode: document.getElementById("barcode").value,
    categoryId: parseInt(document.getElementById("categoryId").value),
    unit: document.getElementById("unit").value,
    costPrice: parseFloat(document.getElementById("costPrice").value),
    sellPrice: parseFloat(document.getElementById("sellPrice").value),
    description: document.getElementById("description").value,
    isActive: document.getElementById("isActive").checked,
  };

  // Only for create
  if (!isEdit) {
    productData.minQuantity = 5;
    productData.maxQuantity = 200;
  }

  try {
    showLoading(true, "Đang lưu sản phẩm...");
    const url = isEdit
      ? `${window.CONFIG.API_BASE_URL}/products/${id}`
      : `${window.CONFIG.API_BASE_URL}/products`;

    const method = isEdit ? "PUT" : "POST";

    const res = await fetch(url, {
      method: method,
      headers: {
        "Content-Type": "application/json",
        Authorization: `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`,
      },
      body: JSON.stringify(productData),
    });

    const data = await parseApiResponse(res, "Lỗi khi lưu sản phẩm");
    if (data?.success) {
      showToast(
        isEdit ? "Đã cập nhật sản phẩm" : "Đã thêm sản phẩm mới",
        "success",
      );
      closeModal();
      await loadProducts();
    } else {
      // Handle validation errors
      if (data?.errors) {
        const errorMsg = Object.values(data.errors).flat().join("\n");
        showToast(errorMsg, "error");
      } else {
        showToast(data?.message || "Lỗi khi lưu sản phẩm", "error");
      }
    }
  } catch (e) {
    console.error("Error saving product:", e);
    showToast(e.message || "Lỗi kết nối server", "error");
  } finally {
    showLoading(false);
  }
}

// Expose functions for inline onclick handlers
window.editProduct = async (id) => {
  try {
    showLoading(true);
    const res = await fetch(`${window.CONFIG.API_BASE_URL}/products/${id}`, {
      headers: {
        Authorization: `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`,
      },
    });
    const data = await res.json();
    if (data.success) {
      openModal("edit", data.data);
    }
  } catch (e) {
    showToast("Không thể tải thông tin sản phẩm", "error");
  } finally {
    showLoading(false);
  }
};

window.deleteProduct = (id) => {
  confirmDialog("Bạn có chắc chắn muốn xóa sản phẩm này?", async () => {
    try {
      showLoading(true, "Đang xóa...");
      const token = localStorage.getItem(
        window.CONFIG?.TOKEN_KEY || "supermarket_token",
      );
      const res = await fetch(`${window.CONFIG.API_BASE_URL}/products/${id}`, {
        method: "DELETE",
        headers: {
          Authorization: `Bearer ${token}`,
        },
      });
      const data = await parseApiResponse(res, "Không thể xóa sản phẩm");
      if (data?.success) {
        showToast("Đã xóa sản phẩm", "success");
        await loadProducts();
      } else {
        showToast(data?.message || "Không thể xóa sản phẩm", "error");
      }
    } catch (e) {
      showToast(e.message || "Lỗi kết nối server", "error");
    } finally {
      showLoading(false);
    }
  });
};
