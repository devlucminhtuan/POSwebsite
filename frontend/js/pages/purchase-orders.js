/**
 * Purchase Orders Management JS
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
let purchaseOrders = [];
let suppliers = [];
let products = [];
let currentOrderItems = [];
let pagination = { page: 1, pageSize: 10, totalCount: 0, totalPages: 0 };
let filters = { status: "all", supplierId: "", fromDate: "", toDate: "" };

// DOM Elements
const getElements = () => ({
  tableBody: document.getElementById("poTableBody"),
  currentCount: document.getElementById("currentCount"),
  pagination: document.getElementById("pagination"),
  poModal: document.getElementById("poModal"),
  detailModal: document.getElementById("detailModal"),
  supplierSelect: document.getElementById("poSupplierId"),
  filterSupplier: document.getElementById("filterSupplier"),
  itemsBody: document.getElementById("poItemsBody"),
  totalAmount: document.getElementById("poTotalAmount"),
  searchProduct: document.getElementById("searchProduct"),
  productResults: document.getElementById("productResults"),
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

  await Promise.all([loadSuppliers(), loadPurchaseOrders()]);
  initEventListeners();
});

// Load Purchase Orders
async function loadPurchaseOrders() {
  showLoading(true);
  try {
    const queryParams = new URLSearchParams({
      page: pagination.page,
      pageSize: pagination.pageSize,
    });
    if (filters.status !== "all") queryParams.append("status", filters.status);
    if (filters.supplierId)
      queryParams.append("supplierId", filters.supplierId);
    if (filters.fromDate) queryParams.append("fromDate", filters.fromDate);
    if (filters.toDate) queryParams.append("toDate", filters.toDate);

    const res = await fetch(
      `${window.CONFIG.API_BASE_URL}/PurchaseOrders?${queryParams.toString()}`,
      {
        headers: {
          Authorization: `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`,
        },
      },
    );
    const response = await res.json();
    if (response.success) {
      purchaseOrders = response.data || [];
      pagination.totalCount = response.totalCount || 0;
      pagination.totalPages = response.totalPages || 0;
      renderPurchaseOrders();
      renderPagination();
    }
  } catch (e) {
    console.error("Error loading POs:", e);
    showToast("Lỗi kết nối máy chủ", "error");
  } finally {
    showLoading(false);
  }
}

// Render Table
function renderPurchaseOrders() {
  const { tableBody, currentCount } = getElements();
  if (!tableBody) return;

  if (purchaseOrders.length === 0) {
    tableBody.innerHTML = `<tr><td colspan="7" class="text-center py-20 text-gray-500">Không tìm thấy đơn hàng nào</td></tr>`;
    currentCount.textContent = "0";
    return;
  }

  tableBody.innerHTML = purchaseOrders
    .map(
      (po) => `
        <tr onclick="viewPoDetail(${po.id})">
            <td class="font-bold text-primary-600">#${po.id}</td>
            <td><div class="font-medium text-gray-900">${po.supplierName}</div></td>
            <td><div class="text-sm text-gray-600">${formatDate(po.createdAt, true)}</div></td>
            <td>${po.itemCount} mặt hàng</td>
            <td><div class="font-bold text-gray-900">${formatVND(po.totalAmount)}</div></td>
            <td><div class="text-sm text-gray-600">${po.createdByName || "N/A"}</div></td>
            <td class="text-center"><span class="badge ${getStatusBadgeClass(po.status)}">${translateStatus(po.status)}</span></td>
        </tr>
    `,
    )
    .join("");
  currentCount.textContent = purchaseOrders.length.toString();
}

// Load Suppliers for Select
async function loadSuppliers() {
  try {
    const res = await fetch(`${window.CONFIG.API_BASE_URL}/suppliers`, {
      headers: {
        Authorization: `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`,
      },
    });
    const response = await res.json();
    suppliers = response.data || [];

    const html = suppliers
      .map((s) => `<option value="${s.id}">${s.name}</option>`)
      .join("");
    document.getElementById("poSupplierId").innerHTML =
      '<option value="">-- Chọn nhà cung cấp --</option>' + html;
    document.getElementById("filterSupplier").innerHTML =
      '<option value="">Tất cả nhà cung cấp --</option>' + html;
  } catch (e) {
    console.error("Error loading suppliers:", e);
  }
}

// Search Products for adding to PO
async function searchProducts(query) {
  if (!query) {
    document.getElementById("productResults").style.display = "none";
    return;
  }
  try {
    const res = await fetch(
      `${window.CONFIG.API_BASE_URL}/products/search?keyword=${encodeURIComponent(query)}`,
      {
        headers: {
          Authorization: `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`,
        },
      },
    );
    const response = await res.json();
    const results = response.data || [];

    const container = document.getElementById("productResults");
    if (results.length > 0) {
      container.innerHTML = results
        .map(
          (p) => `
                <div class="product-item" onclick="addItemToOrder(${p.id}, '${p.name}', '${p.barcode}', ${p.costPrice})">
                    <div class="font-medium">${p.name}</div>
                    <div class="text-xs text-gray-500">Mã: ${p.barcode || "N/A"} - Giá nhập cũ: ${formatVND(p.costPrice)}</div>
                </div>
            `,
        )
        .join("");
      container.style.display = "block";
    } else {
      container.style.display = "none";
    }
  } catch (e) {
    console.error("Error searching products:", e);
  }
}

// Add Item to currentOrderItems array
window.addItemToOrder = (productId, name, barcode, costPrice) => {
  const existing = currentOrderItems.find(
    (item) => item.productId === productId,
  );
  if (existing) {
    existing.quantity++;
  } else {
    currentOrderItems.push({
      productId,
      productName: name,
      productBarcode: barcode,
      quantity: 1,
      unitCost: costPrice || 0,
    });
  }
  document.getElementById("productResults").style.display = "none";
  document.getElementById("searchProduct").value = "";
  renderOrderItems();
};

// Render Items in Modal
function renderOrderItems() {
  const container = document.getElementById("poItemsBody");
  let total = 0;

  container.innerHTML = currentOrderItems
    .map((item, index) => {
      const lineTotal = item.quantity * item.unitCost;
      total += lineTotal;
      return `
            <tr>
                <td>
                    <div class="font-medium text-gray-900">${item.productName}</div>
                    <div class="text-xs text-gray-500">${item.productBarcode || ""}</div>
                </td>
                <td class="text-center">
                    <input type="number" class="form-control text-center px-1" value="${item.quantity}" min="1" onchange="updateItemQuantity(${index}, this.value)">
                </td>
                <td class="text-right">
                    <input type="number" class="form-control text-right px-1" value="${item.unitCost}" min="0" onchange="updateItemCost(${index}, this.value)">
                </td>
                <td class="text-right font-semibold">${formatVND(lineTotal)}</td>
                <td class="text-center">
                    <button type="button" class="text-red-500" onclick="removeItemFromOrder(${index})"><i class="fas fa-trash"></i></button>
                </td>
            </tr>
        `;
    })
    .join("");

  document.getElementById("poTotalAmount").textContent = formatVND(total);
}

window.updateItemQuantity = (index, val) => {
  currentOrderItems[index].quantity = parseInt(val) || 1;
  renderOrderItems();
};

window.updateItemCost = (index, val) => {
  currentOrderItems[index].unitCost = parseFloat(val) || 0;
  renderOrderItems();
};

window.removeItemFromOrder = (index) => {
  currentOrderItems.splice(index, 1);
  renderOrderItems();
};

// Save PO
async function savePurchaseOrder() {
  const supplierId = document.getElementById("poSupplierId").value;
  const note = document.getElementById("poNote").value;

  if (!supplierId) {
    showToast("Vui lòng chọn nhà cung cấp", "warning");
    return;
  }
  if (currentOrderItems.length === 0) {
    showToast("Đơn hàng phải có ít nhất một sản phẩm", "warning");
    return;
  }

  showLoading(true);
  try {
    const res = await fetch(`${window.CONFIG.API_BASE_URL}/PurchaseOrders`, {
      method: "POST",
      headers: {
        "Content-Type": "application/json",
        Authorization: `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`,
      },
      body: JSON.stringify({
        supplierId: parseInt(supplierId),
        note: note,
        items: currentOrderItems.map((item) => ({
          productId: item.productId,
          quantity: item.quantity,
          unitCost: item.unitCost,
        })),
      }),
    });
    const response = await res.json();
    if (response.success) {
      showToast("Tạo đơn đặt hàng thành công", "success");
      closePoModal();
      loadPurchaseOrders();
    } else {
      showToast(response.message || "Lỗi khi lưu đơn hàng", "error");
    }
  } catch (e) {
    showToast("Lỗi kết nối máy chủ", "error");
  } finally {
    showLoading(false);
  }
}

// View Detail
window.viewPoDetail = async (id) => {
  const modal = document.getElementById("detailModal");
  const content = document.getElementById("detailContent");
  const footer = document.getElementById("detailFooter");

  content.innerHTML =
    '<div class="text-center py-10"><i class="fas fa-spinner fa-spin mr-2"></i>Đang tải...</div>';
  document.getElementById("detailPoId").textContent = `#${id}`;
  modal.classList.add("show");

  try {
    const res = await fetch(
      `${window.CONFIG.API_BASE_URL}/PurchaseOrders/${id}`,
      {
        headers: {
          Authorization: `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`,
        },
      },
    );
    const response = await res.json();
    if (response.success) {
      const po = response.data;
      renderPoDetail(po);
      renderPoFooter(po);
    }
  } catch (e) {
    content.innerHTML =
      '<div class="text-red-500">Lỗi khi tải chi tiết đơn hàng</div>';
  }
};

function renderPoDetail(po) {
  const container = document.getElementById("detailContent");
  let itemsHtml = po.items
    .map(
      (item, index) => `
        <tr>
            <td>${index + 1}</td>
            <td>
                <div class="font-medium text-gray-900">${item.productName}</div>
                <div class="text-xs text-gray-500">${item.productBarcode || ""}</div>
            </td>
            <td class="text-center">${item.quantity}</td>
            <td class="text-right">${formatVND(item.unitCost)}</td>
            <td class="text-right font-semibold">${formatVND(item.lineTotal)}</td>
        </tr>
    `,
    )
    .join("");

  container.innerHTML = `
        <div class="po-info-grid">
            <div class="info-item"><label>Nhà cung cấp</label><span>${po.supplierName}</span></div>
            <div class="info-item"><label>Người tạo</label><span>${po.createdByName}</span></div>
            <div class="info-item"><label>Thời gian tạo</label><span>${formatDate(po.createdAt, true)}</span></div>
            <div class="info-item"><label>Trạng thái</label><span class="badge ${getStatusBadgeClass(po.status)}">${translateStatus(po.status)}</span></div>
            <div class="info-item"><label>Thời gian đặt</label><span>${po.orderedAt ? formatDate(po.orderedAt, true) : "---"}</span></div>
            <div class="info-item"><label>Thời gian nhận</label><span>${po.receivedAt ? formatDate(po.receivedAt, true) : "---"}</span></div>
        </div>
        ${po.note ? `<div class="mb-6 p-3 bg-blue-50 rounded-lg text-sm"><strong>Ghi chú:</strong> ${po.note}</div>` : ""}
        <table class="items-table">
            <thead>
                <tr><th width="40">#</th><th>Sản phẩm</th><th class="text-center">SL</th><th class="text-right">Đơn giá</th><th class="text-right">Thành tiền</th></tr>
            </thead>
            <tbody>${itemsHtml}</tbody>
        </table>
        <div class="total-box">
            <span class="text-gray-600 font-medium">TỔNG CỘNG:</span>
            <span class="total-amount">${formatVND(po.totalAmount)}</span>
        </div>
    `;
}

function renderPoFooter(po) {
  const footer = document.getElementById("detailFooter");
  let html =
    '<button type="button" class="btn btn-outline modal-close">Đóng</button>';

  if (po.status === "DRAFT") {
    html += `<button type="button" class="btn btn-danger" onclick="cancelPO(${po.id})">Hủy đơn</button>`;
    html += `<button type="button" class="btn btn-primary" onclick="sendPO(${po.id})"><i class="fas fa-paper-plane mr-2"></i> Gửi đơn đặt hàng</button>`;
  } else if (po.status === "ORDERED") {
    html += `<button type="button" class="btn btn-danger" onclick="cancelPO(${po.id})">Hủy đơn</button>`;
    html += `<button type="button" class="btn btn-success" onclick="receivePO(${po.id})"><i class="fas fa-check-double mr-2"></i> Nhận hàng & Nhập kho</button>`;
  } else if (po.status === "CANCELLED" || po.status === "DRAFT") {
    html += `<button type="button" class="btn btn-outline text-red-500" onclick="deletePO(${po.id})"><i class="fas fa-trash mr-2"></i> Xóa đơn</button>`;
  }

  footer.innerHTML = html;

  // Re-attach close events to new modal-close buttons
  footer.querySelectorAll(".modal-close").forEach((btn) => {
    btn.addEventListener("click", () =>
      document.getElementById("detailModal").classList.remove("show"),
    );
  });
}

// Actions
window.sendPO = (id) => {
  confirmDialog("Xác nhận gửi đơn đặt hàng này cho nhà cung cấp?", async () => {
    try {
      const res = await fetch(
        `${window.CONFIG.API_BASE_URL}/PurchaseOrders/${id}/send`,
        {
          method: "POST",
          headers: {
            Authorization: `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`,
          },
        },
      );
      const response = await res.json();
      if (response.success) {
        showToast("Đã gửi đơn đặt hàng", "success");
        loadPurchaseOrders();
        viewPoDetail(id);
      }
    } catch (e) {
      showToast("Lỗi máy chủ", "error");
    }
  });
};

window.receivePO = (id) => {
  confirmDialog(
    "Xác nhận nhận hàng? Thao tác này sẽ tự động cập nhật số lượng tồn kho và giá vốn sản phẩm.",
    async () => {
      try {
        const res = await fetch(
          `${window.CONFIG.API_BASE_URL}/PurchaseOrders/${id}/receive`,
          {
            method: "POST",
            headers: {
              "Content-Type": "application/json",
              Authorization: `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`,
            },
            body: JSON.stringify({ note: "Nhận hàng tại quầy" }),
          },
        );
        const response = await res.json();
        if (response.success) {
          showToast("Nhập kho thành công!", "success");
          loadPurchaseOrders();
          viewPoDetail(id);
        }
      } catch (e) {
        showToast("Lỗi máy chủ", "error");
      }
    },
  );
};

window.cancelPO = (id) => {
  const reason = prompt("Nhập lý do hủy đơn:");
  if (reason === null) return;

  confirmDialog("Bạn có chắc chắn muốn hủy đơn hàng này?", async () => {
    try {
      const res = await fetch(
        `${window.CONFIG.API_BASE_URL}/PurchaseOrders/${id}/cancel`,
        {
          method: "POST",
          headers: {
            "Content-Type": "application/json",
            Authorization: `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`,
          },
          body: JSON.stringify({ reason: reason }),
        },
      );
      const response = await res.json();
      if (response.success) {
        showToast("Đã hủy đơn hàng", "success");
        loadPurchaseOrders();
        viewPoDetail(id);
      }
    } catch (e) {
      showToast("Lỗi máy chủ", "error");
    }
  });
};

window.deletePO = (id) => {
  confirmDialog(
    "Bạn có chắc chắn muốn xóa vĩnh viễn đơn hàng này?",
    async () => {
      try {
        const res = await fetch(
          `${window.CONFIG.API_BASE_URL}/PurchaseOrders/${id}`,
          {
            method: "DELETE",
            headers: {
              Authorization: `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`,
            },
          },
        );
        const response = await res.json();
        if (response.success) {
          showToast("Đã xóa đơn hàng", "success");
          document.getElementById("detailModal").classList.remove("show");
          loadPurchaseOrders();
        }
      } catch (e) {
        showToast("Lỗi máy chủ", "error");
      }
    },
  );
};

// Event Listeners Initialization
function initEventListeners() {
  const { btnSearch, btnReset, poModal, detailModal, searchProduct } =
    getElements();

  document.getElementById("btnCreatePO").addEventListener("click", openPoModal);

  document.getElementById("btnSearch").addEventListener("click", () => {
    filters.status = document.getElementById("filterStatus").value;
    filters.supplierId = document.getElementById("filterSupplier").value;
    filters.fromDate = document.getElementById("filterFromDate").value;
    filters.toDate = document.getElementById("filterToDate").value;
    pagination.page = 1;
    loadPurchaseOrders();
  });

  document.getElementById("btnReset").addEventListener("click", () => {
    document.getElementById("filterStatus").value = "all";
    document.getElementById("filterSupplier").value = "";
    document.getElementById("filterFromDate").value = "";
    document.getElementById("filterToDate").value = "";
    filters = { status: "all", supplierId: "", fromDate: "", toDate: "" };
    pagination.page = 1;
    loadPurchaseOrders();
  });

  searchProduct.addEventListener(
    "input",
    debounce((e) => searchProducts(e.target.value), 300),
  );

  document
    .getElementById("btnSavePO")
    .addEventListener("click", savePurchaseOrder);

  document.querySelectorAll(".modal-close").forEach((btn) => {
    btn.addEventListener("click", () => {
      poModal.classList.remove("show");
      detailModal.classList.remove("show");
    });
  });

  window.addEventListener("click", (e) => {
    if (e.target === poModal) closePoModal();
    if (e.target === detailModal) detailModal.classList.remove("show");
  });
}

// Helpers
function openPoModal() {
  currentOrderItems = [];
  document.getElementById("poSupplierId").value = "";
  document.getElementById("poNote").value = "";
  document.getElementById("searchProduct").value = "";
  renderOrderItems();
  document.getElementById("poModal").classList.add("show");
}

function closePoModal() {
  document.getElementById("poModal").classList.remove("show");
}

function translateStatus(status) {
  const map = {
    DRAFT: "Bản nháp",
    ORDERED: "Đã đặt hàng",
    RECEIVED: "Đã nhận hàng",
    CANCELLED: "Đã hủy",
  };
  return map[status] || status;
}

function getStatusBadgeClass(status) {
  const map = {
    DRAFT: "badge-draft",
    ORDERED: "badge-ordered",
    RECEIVED: "badge-received",
    CANCELLED: "badge-cancelled",
  };
  return map[status] || "";
}

function renderPagination() {
  const { pagination: container } = getElements();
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
    loadPurchaseOrders();
  }
};
