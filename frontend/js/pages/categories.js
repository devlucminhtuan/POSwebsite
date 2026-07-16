/**
 * Categories Management JS
 * Khôi phục bản gốc tương thích với HTML
 */

// State
let categories = [];

// DOM Elements
const categoryTableBody = document.getElementById("categoryTableBody");
const categoryModal = document.getElementById("categoryModal");
const categoryForm = document.getElementById("categoryForm");
const modalTitle = document.getElementById("modalTitle");

// Initialize
document.addEventListener("DOMContentLoaded", async () => {
  // Check auth
  const token = localStorage.getItem(
    window.CONFIG?.TOKEN_KEY || "supermarket_token",
  );
  if (!token) {
    if (window.top) window.top.location.href = "../../index.html";
    return;
  }

  await loadCategories();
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

    // .NET trả về { success: true, data: [...] }
    categories = data.data || data || [];
    renderCategories();
  } catch (e) {
    console.error("Error loading categories:", e);
    if (typeof showToast === "function")
      showToast("Không thể tải danh sách danh mục", "error");
  }
}

// Helper để phẳng hóa dữ liệu cây danh mục
function flattenCategories(items, result = []) {
  items.forEach((item) => {
    result.push(item);
    if (item.children && item.children.length > 0) {
      flattenCategories(item.children, result);
    }
  });
  return result;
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

// Render Categories
function renderCategories() {
  if (!categoryTableBody) return;

  if (categories.length === 0) {
    categoryTableBody.innerHTML = `
            <tr>
                <td colspan="5" class="text-center" style="padding: 40px;">
                    Không tìm thấy danh mục nào
                </td>
            </tr>
        `;
    return;
  }

  categoryTableBody.innerHTML = categories
    .map(
      (c) => `
        <tr>
            <td>ID: #${c.id || c.Id}</td>
            <td class="font-medium">${c.name || c.Name}</td>
            <td>${c.seoDescription || c.SeoDescription || "-"}</td>
            <td class="text-center">
                <span class="badge badge-info">${c.productCount || c.ProductCount || 0}</span>
            </td>
            <td class="text-center">
                <div class="actions" style="display: flex; gap: 8px; justify-content: center;">
                    <button class="btn-edit" onclick="editCategory(${c.id || c.Id})" title="Chỉnh sửa" style="color: var(--primary); background: none; border: none; cursor: pointer;">
                        <i class="fas fa-edit"></i>
                    </button>
                    <button class="btn-delete" onclick="deleteCategory(${c.id || c.Id})" title="Xóa" style="color: var(--danger); background: none; border: none; cursor: pointer;">
                        <i class="fas fa-trash"></i>
                    </button>
                </div>
            </td>
        </tr>
    `,
    )
    .join("");
}

// Event Listeners
function initEventListeners() {
  const btnAddCategory = document.getElementById("btnAddCategory");
  if (btnAddCategory) {
    btnAddCategory.addEventListener("click", () => {
      openModal("add");
    });
  }

  const btnCloseModal = document.getElementById("btnCloseModal");
  if (btnCloseModal) btnCloseModal.addEventListener("click", closeModal);

  const btnCancelModal = document.getElementById("btnCancelModal");
  if (btnCancelModal) btnCancelModal.addEventListener("click", closeModal);

  if (categoryForm) {
    categoryForm.addEventListener("submit", async (e) => {
      e.preventDefault();

      const id = document.getElementById("categoryId").value;
      const isEdit = !!id;

      // Khớp với DTO của Backend: sử dụng seoDescription
      const categoryData = {
        name: document.getElementById("categoryName").value,
        seoDescription: document.getElementById("categoryDescription").value,
      };

      try {
        const url = isEdit
          ? `${window.CONFIG.API_BASE_URL}/categories/${id}`
          : `${window.CONFIG.API_BASE_URL}/categories`;

        const method = isEdit ? "PUT" : "POST";

        const res = await fetch(url, {
          method: method,
          headers: {
            "Content-Type": "application/json",
            Authorization: `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`,
          },
          body: JSON.stringify(categoryData),
        });

        const data = await parseApiResponse(res, "Lỗi khi lưu danh mục");
        if (data?.success) {
          if (typeof showToast === "function")
            showToast(
              isEdit ? "Đã cập nhật danh mục" : "Đã thêm danh mục mới",
              "success",
            );
          closeModal();
          await loadCategories();
        } else {
          if (typeof showToast === "function")
            showToast(data?.message || "Lỗi khi lưu danh mục", "error");
        }
      } catch (e) {
        console.error("Error saving category:", e);
        if (typeof showToast === "function")
          showToast(e.message || "Lỗi kết nối server", "error");
      }
    });
  }
}

// Modal Functions
function openModal(mode, data = null) {
  if (categoryForm) categoryForm.reset();
  const categoryIdInput = document.getElementById("categoryId");
  if (categoryIdInput) categoryIdInput.value = "";

  if (mode === "add") {
    if (modalTitle) modalTitle.textContent = "Thêm danh mục mới";
  } else {
    if (modalTitle) modalTitle.textContent = "Chỉnh sửa danh mục";
    if (categoryIdInput) categoryIdInput.value = data.id;

    // Kiểm tra nhiều trường hợp tên thuộc tính để đảm bảo hiện đúng dữ liệu
    document.getElementById("categoryName").value =
      data.name || data.Name || "";
    document.getElementById("categoryDescription").value = (
      data.seoDescription ??
      data.SeoDescription ??
      ""
    ).trim();
  }

  if (categoryModal) categoryModal.classList.add("show");
}

function closeModal() {
  if (categoryModal) categoryModal.classList.remove("show");
}

// Global functions for buttons
window.editCategory = async (id) => {
  try {
    const res = await fetch(`${window.CONFIG.API_BASE_URL}/categories/${id}`, {
      headers: {
        Authorization: `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`,
      },
    });
    const data = await res.json();
    if (data.success) {
      openModal("edit", data.data);
    }
  } catch (e) {
    if (typeof showToast === "function")
      showToast("Không thể tải thông tin danh mục", "error");
  }
};

window.deleteCategory = (id) => {
  if (confirm("Bạn có chắc chắn muốn xóa danh mục này?")) {
    (async () => {
      try {
        const res = await fetch(
          `${window.CONFIG.API_BASE_URL}/categories/${id}`,
          {
            method: "DELETE",
            headers: {
              Authorization: `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`,
            },
          },
        );
        const data = await parseApiResponse(res, "Không thể xóa danh mục");
        if (data?.success) {
          if (typeof showToast === "function")
            showToast("Đã xóa danh mục", "success");
          await loadCategories();
        } else {
          if (typeof showToast === "function")
            showToast(data?.message || "Không thể xóa danh mục", "error");
        }
      } catch (e) {
        if (typeof showToast === "function")
          showToast(e.message || "Lỗi kết nối server", "error");
      }
    })();
  }
};
