/**
 * Customers Management JS
 */

// State
let customers = [];
let customerPagination = {
  page: 1,
  pageSize: 10,
  totalCount: 0,
  totalPages: 0,
};
let customerSearchKeyword = "";

// DOM Elements
const customerTableBody = document.getElementById("customerTableBody");
const customerModal = document.getElementById("customerModal");
const customerForm = document.getElementById("customerForm");
const modalTitle = document.getElementById("modalTitle");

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

  await loadCustomers();
  initEventListeners();
});

// Load Customers
async function loadCustomers() {
  try {
    const { page, pageSize } = customerPagination;
    const url = `${window.CONFIG.API_BASE_URL}/customers?page=${page}&pageSize=${pageSize}&keyword=${customerSearchKeyword}`;

    const res = await fetch(url, {
      headers: {
        Authorization: `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`,
      },
    });
    const data = await res.json();

    if (data.success) {
      customers = data.data || [];
      customerPagination.totalCount = data.totalCount;
      customerPagination.totalPages = data.totalPages;
      renderCustomers();
      renderPagination();
    }
  } catch (e) {
    console.error("Error loading customers:", e);
    if (typeof showToast === "function")
      showToast("Không thể tải danh sách khách hàng", "error");
  }
}

// Render Customers
function renderCustomers() {
  if (!customerTableBody) return;

  if (customers.length === 0) {
    customerTableBody.innerHTML = `
            <tr>
                <td colspan="6" style="text-align: center; padding: 40px;">
                    Không tìm thấy khách hàng nào
                </td>
            </tr>
        `;
    return;
  }

  customerTableBody.innerHTML = customers
    .map(
      (c) => `
        <tr>
            <td>
                <div style="font-weight: 600;">${c.fullName}</div>
                <div style="font-size: 12px; color: var(--gray-500);">ID: #${c.id}</div>
            </td>
            <td>${c.phone || "-"}</td>
            <td>${c.email || "-"}</td>
            <td>
                <span class="loyalty-badge">
                    <i class="fas fa-star"></i> ${c.loyaltyPoints.toLocaleString()} điểm
                </span>
            </td>
            <td>${typeof formatDate === "function" ? formatDate(c.createdAt) : c.createdAt}</td>
            <td style="text-align: right;">
                <div style="display: flex; gap: 8px; justify-content: flex-end;">
                    <button class="btn-action btn-history" title="Lịch sử mua hàng" onclick="viewCustomerHistory(${c.id}, '${c.fullName}')">
                        <i class="fas fa-history"></i>
                    </button>
                    <button class="btn-action btn-edit" title="Chỉnh sửa" onclick="editCustomer(${c.id})">
                        <i class="fas fa-edit"></i>
                    </button>
                    <button class="btn-action btn-delete" title="Xóa" onclick="deleteCustomer(${c.id}, '${c.fullName}')">
                        <i class="fas fa-trash"></i>
                    </button>
                </div>
            </td>
        </tr>
    `,
    )
    .join("");
}

// Render Pagination
function renderPagination() {
  const { page, pageSize, totalCount, totalPages } = customerPagination;
  const start = totalCount === 0 ? 0 : (page - 1) * pageSize + 1;
  const end = Math.min(page * pageSize, totalCount);

  const startRange = document.getElementById("startRange");
  const endRange = document.getElementById("endRange");
  const totalCountEl = document.getElementById("totalCount");

  if (startRange) startRange.textContent = start;
  if (endRange) endRange.textContent = end;
  if (totalCountEl) totalCountEl.textContent = totalCount;

  const container = document.getElementById("paginationButtons");
  if (!container) return;

  let html = "";
  html += `<button class="btn btn-secondary" style="padding: 5px 10px;" ${page === 1 ? "disabled" : ""} onclick="changeCustomerPage(${page - 1})"><i class="fas fa-chevron-left"></i></button>`;

  for (let i = 1; i <= totalPages; i++) {
    if (i === 1 || i === totalPages || (i >= page - 2 && i <= page + 2)) {
      html += `<button class="btn ${i === page ? "btn-primary" : "btn-secondary"}" style="padding: 5px 12px;" onclick="changeCustomerPage(${i})">${i}</button>`;
    } else if (i === page - 3 || i === page + 3) {
      html += `<span style="padding: 5px;">...</span>`;
    }
  }

  html += `<button class="btn btn-secondary" style="padding: 5px 10px;" ${page === totalPages || totalPages === 0 ? "disabled" : ""} onclick="changeCustomerPage(${page + 1})"><i class="fas fa-chevron-right"></i></button>`;
  container.innerHTML = html;
}

window.changeCustomerPage = function (p) {
  customerPagination.page = p;
  loadCustomers();
};

// Event Listeners
function initEventListeners() {
  const txtSearch = document.getElementById("txtSearch");
  if (txtSearch) {
    let timeout = null;
    txtSearch.addEventListener("input", (e) => {
      clearTimeout(timeout);
      timeout = setTimeout(() => {
        customerSearchKeyword = e.target.value;
        customerPagination.page = 1;
        loadCustomers();
      }, 500);
    });
  }

  const btnRefresh = document.getElementById("btnRefresh");
  if (btnRefresh) btnRefresh.addEventListener("click", loadCustomers);

  const btnAddCustomer = document.getElementById("btnAddCustomer");
  if (btnAddCustomer)
    btnAddCustomer.addEventListener("click", () => openCustomerModal("add"));

  const btnCloseModal = document.getElementById("btnCloseModal");
  if (btnCloseModal)
    btnCloseModal.addEventListener("click", closeCustomerModal);

  const btnCancel = document.getElementById("btnCancel");
  if (btnCancel) btnCancel.addEventListener("click", closeCustomerModal);

  if (customerForm) {
    customerForm.addEventListener("submit", async (e) => {
      e.preventDefault();

      const id = document.getElementById("customerId").value;
      const isEdit = !!id;
      const data = {
        fullName: document.getElementById("fullName").value,
        phone: document.getElementById("phone").value,
        email: document.getElementById("email").value,
      };

      try {
        const url = isEdit
          ? `${window.CONFIG.API_BASE_URL}/customers/${id}`
          : `${window.CONFIG.API_BASE_URL}/customers`;
        const method = isEdit ? "PUT" : "POST";

        const res = await fetch(url, {
          method: method,
          headers: {
            "Content-Type": "application/json",
            Authorization: `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`,
          },
          body: JSON.stringify(data),
        });

        const resData = await res.json();
        if (resData.success) {
          if (typeof showToast === "function")
            showToast(
              isEdit ? "Cập nhật thành công" : "Thêm mới thành công",
              "success",
            );
          closeCustomerModal();
          await loadCustomers();
        } else {
          if (typeof showToast === "function")
            showToast(resData.message || "Lỗi lưu dữ liệu", "error");
        }
      } catch (e) {
        if (typeof showToast === "function")
          showToast("Lỗi kết nối server", "error");
      }
    });
  }
}

// Modal Functions
function openCustomerModal(mode, data = null) {
  if (customerForm) customerForm.reset();
  const idInput = document.getElementById("customerId");
  if (idInput) idInput.value = "";

  if (mode === "add") {
    if (modalTitle) modalTitle.textContent = "Thêm khách hàng mới";
  } else {
    if (modalTitle) modalTitle.textContent = "Chỉnh sửa khách hàng";
    if (idInput) idInput.value = data.id;
    document.getElementById("fullName").value = data.fullName;
    document.getElementById("phone").value = data.phone || "";
    document.getElementById("email").value = data.email || "";
  }

  if (customerModal) customerModal.style.display = "flex";
}

function closeCustomerModal() {
  if (customerModal) customerModal.style.display = "none";
}

// Global functions for buttons
window.editCustomer = async (id) => {
  try {
    const res = await fetch(`${window.CONFIG.API_BASE_URL}/customers/${id}`, {
      headers: {
        Authorization: `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`,
      },
    });
    const data = await res.json();
    if (data.success) openCustomerModal("edit", data.data);
  } catch (e) {
    if (typeof showToast === "function")
      showToast("Không thể tải dữ liệu", "error");
  }
};

window.deleteCustomer = (id, name) => {
  if (confirm(`Bạn có chắc muốn xóa khách hàng "${name}"?`)) {
    (async () => {
      try {
        const res = await fetch(
          `${window.CONFIG.API_BASE_URL}/customers/${id}`,
          {
            method: "DELETE",
            headers: {
              Authorization: `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`,
            },
          },
        );
        const data = await res.json();
        if (data.success) {
          if (typeof showToast === "function")
            showToast("Đã xóa khách hàng", "success");
          await loadCustomers();
        } else {
          if (typeof showToast === "function")
            showToast(data.message || "Lỗi xóa khách hàng", "error");
        }
      } catch (e) {
        if (typeof showToast === "function")
          showToast("Lỗi kết nối server", "error");
      }
    })();
  }
};

window.viewCustomerHistory = async (id, name) => {
  const modal = document.getElementById("historyModal");
  const tbody = document.getElementById("historyTableBody");
  const title = document.getElementById("historyCustomerName");
  const spentText = document.getElementById("totalSpent");

  if (title) title.textContent = name;
  if (tbody)
    tbody.innerHTML =
      '<tr><td colspan="5" style="text-align: center; padding: 20px;"><i class="fas fa-spinner fa-spin"></i> Đang tải...</td></tr>';
  if (modal) modal.style.display = "flex";

  try {
    const res = await fetch(
      `${window.CONFIG.API_BASE_URL}/customers/${id}/invoices`,
      {
        headers: {
          Authorization: `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`,
        },
      },
    );
    const data = await res.json();
    if (data.success) {
      if (spentText)
        spentText.textContent =
          typeof formatVND === "function"
            ? formatVND(data.totalSpent)
            : data.totalSpent + "đ";

      if (data.data.length === 0) {
        tbody.innerHTML =
          '<tr><td colspan="5" style="text-align: center; padding: 20px;">Chưa có đơn hàng</td></tr>';
      } else {
        tbody.innerHTML = data.data
          .map(
            (inv) => `
                    <tr>
                        <td style="font-weight: 600;">${inv.invoiceNo}</td>
                        <td>${typeof formatDate === "function" ? formatDate(inv.createdAt) : inv.createdAt}</td>
                        <td style="font-weight: 600;">${typeof formatVND === "function" ? formatVND(inv.totalAmount) : inv.totalAmount + "đ"}</td>
                        <td>${inv.paymentMethod}</td>
                        <td>${inv.status}</td>
                    </tr>
                `,
          )
          .join("");
      }
    }
  } catch (e) {
    if (tbody)
      tbody.innerHTML =
        '<tr><td colspan="5" style="text-align: center;">Lỗi tải dữ liệu</td></tr>';
  }
};
