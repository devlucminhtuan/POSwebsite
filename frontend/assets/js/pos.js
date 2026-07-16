/**
 * POS JavaScript
 * SuperMarket Mini - Point of Sale
 */
// Cart state
let cart = [];
let selectedCustomer = null;
let selectedCategory = "all";
let products = [];
let categories = [];
let currentPaymentMethod = "cash";
let currentShiftId = 1;
let searchResults = null;

// Init
document.addEventListener("DOMContentLoaded", async () => {
  if (!checkAuth()) return (window.location.href = "../../index.html");

  // loadUserInfo(); // Bỏ qua vì đã có ở trang Dashboard cha
  initEventListeners();

  // Tải dữ liệu từ backend
  await loadCurrentShift();
  await loadProducts();
  await loadCategories();
  await loadDefaultPaymentAccount();
});

function checkAuth() {
  return !!localStorage.getItem(
    window.CONFIG?.TOKEN_KEY || "supermarket_token",
  );
}

function getAuthHeaders() {
  return {
    Authorization: `Bearer ${localStorage.getItem(window.CONFIG?.TOKEN_KEY || "supermarket_token")}`,
    "Content-Type": "application/json",
  };
}

function loadUserInfo() {
  const user = JSON.parse(
    localStorage.getItem(window.CONFIG?.USER_KEY || "supermarket_user") || "{}",
  );
  document.getElementById("userName").textContent =
    user.fullName || user.username || "User";
  document.getElementById("userRole").textContent = user.role || "Cashier";
}

// Load Current Shift
async function loadCurrentShift() {
  try {
    const res = await fetch(`${window.CONFIG?.API_BASE_URL}/shifts/current`, {
      headers: getAuthHeaders(),
    });
    const data = await res.json();
    if (data.success && data.data) {
      currentShiftId = data.data.id;
    }
  } catch (e) {
    console.log("No open shift");
  }
}

// Barcode timer for auto-scan
let barcodeTimer = null;

// Event Listeners
function initEventListeners() {
  // Barcode / search - supports both auto-scan and manual search
  const barcodeInput = document.getElementById("barcodeInput");

  // Track if input is from scanner (fast input) or keyboard (slow typing)
  let lastInputTime = 0;
  let isScanning = false;

  // Live search when typing
  barcodeInput.addEventListener("input", (e) => {
    const now = Date.now();
    const timeDiff = now - lastInputTime;
    lastInputTime = now;

    const value = barcodeInput.value.trim();

    // Nếu gõ cực nhanh (< 50ms) -> Máy quét
    if (timeDiff < 50 && value.length > 1) {
      isScanning = true;
    }

    if (barcodeTimer) clearTimeout(barcodeTimer);

    if (value.length >= 2) {
      // Đợi 300ms để người dùng gõ xong mới tìm
      barcodeTimer = setTimeout(() => {
        if (isScanning || value.length >= 8) {
          // Chế độ máy quét: Tự động gọi API scan
          scanBarcode();
          isScanning = false;
        } else {
          // Chế độ gõ tên: Hiện gợi ý
          handleProductSearch();
        }
      }, 300);
    } else {
      document.getElementById("searchDropdown").style.display = "none";
    }
  });

  // Enter key - Xử lý chọn nhanh sản phẩm đầu tiên
  barcodeInput.addEventListener("keydown", (e) => {
    if (e.key === "Enter") {
      const dropdown = document.getElementById("searchDropdown");
      const firstItem = dropdown.querySelector(".search-item");

      if (dropdown.style.display !== "none" && firstItem) {
        e.preventDefault();
        firstItem.click();
      }
    }
  });

  // Click search button
  document.getElementById("btnScan").addEventListener("click", () => {
    handleProductSearch();
  });

  // Cart actions
  document.getElementById("btnCancel").addEventListener("click", clearCart);
  document
    .getElementById("btnPayment")
    .addEventListener("click", openPaymentModal);
  document
    .getElementById("discountAmount")
    .addEventListener("input", updateCartSummary);

  // Customer
  document
    .getElementById("btnSelectCustomer")
    .addEventListener("click", () => toggleCustomerSearch(true));
  document
    .getElementById("btnCloseCustomerSearch")
    .addEventListener("click", () => toggleCustomerSearch(false));
  document
    .getElementById("btnSearchCustomer")
    .addEventListener("click", searchCustomer);
  document
    .getElementById("btnClearCustomer")
    .addEventListener("click", clearCustomer);
  document.getElementById("customerPhone").addEventListener("keypress", (e) => {
    if (e.key === "Enter") searchCustomer();
  });

  // Payment modal
  document
    .getElementById("btnClosePayment")
    .addEventListener("click", closePaymentModal);
  document
    .getElementById("btnCancelPayment")
    .addEventListener("click", closePaymentModal);
  document
    .getElementById("btnCompletePayment")
    .addEventListener("click", completePayment);
  document
    .getElementById("cashReceived")
    .addEventListener("input", updateChange);

  // Payment methods
  document.querySelectorAll(".payment-method-btn").forEach((btn) => {
    btn.addEventListener("click", () =>
      selectPaymentMethod(btn.dataset.method),
    );
  });

  // Invoice Detail Modal events
  document
    .getElementById("btnCloseInvoiceModal")
    ?.addEventListener("click", closeInvoiceModal);
  document
    .getElementById("btnNewOrderAfterInvoice")
    ?.addEventListener("click", () => {
      closeInvoiceModal();
      clearCart();
    });
  document.getElementById("btnPrintInvoice")?.addEventListener("click", () => {
    const invoiceId =
      document.getElementById("btnPrintInvoice").dataset.invoiceId;
    if (invoiceId) {
      window.open(
        `${window.CONFIG?.API_BASE_URL}/invoices/${invoiceId}/print`,
        "_blank",
      );
    }
  });

  // Quick actions
  const btnNewOrder = document.getElementById("btnNewOrder");
  if (btnNewOrder)
    btnNewOrder.addEventListener("click", () => {
      clearCart();
      showToast("Đã tạo đơn mới", "success");
    });

  const btnHoldOrder = document.getElementById("btnHoldOrder");
  if (btnHoldOrder) btnHoldOrder.addEventListener("click", holdOrder);

  const btnViewHeld = document.getElementById("btnViewHeld");
  if (btnViewHeld) btnViewHeld.addEventListener("click", viewHeldOrders);

  const btnCalculator = document.getElementById("btnCalculator");
  if (btnCalculator) btnCalculator.addEventListener("click", openCalculator);

  // Logout
  const logoutBtn = document.getElementById("logoutBtn");
  if (logoutBtn) logoutBtn.addEventListener("click", handleLogout);

  const userInfo = document.getElementById("userInfo");
  if (userInfo) {
    userInfo.addEventListener("click", (e) => {
      e.stopPropagation();
      document.getElementById("userDropdown").classList.toggle("show");
    });
  }

  document.addEventListener("click", (e) => {
    const dropdown = document.getElementById("userDropdown");
    if (dropdown) dropdown.classList.remove("show");

    // Close invoice modal on overlay click
    if (e.target.classList.contains("modal-overlay")) {
      closeInvoiceModal();
      closePaymentModal();
    }
  });
}

// Load Products
async function loadProducts() {
  try {
    const res = await fetch(`${window.CONFIG?.API_BASE_URL}/products`, {
      headers: getAuthHeaders(),
    });
    const data = await res.json();
    // Chấp nhận cả định dạng { data: [...] } hoặc [...]
    products = data.data || (Array.isArray(data) ? data : []);
    renderProducts();
  } catch (e) {
    console.error("Error loading products:", e);
  }
}

// Load Categories
async function loadCategories() {
  try {
    const res = await fetch(`${window.CONFIG?.API_BASE_URL}/categories`, {
      headers: getAuthHeaders(),
    });
    const data = await res.json();
    // Chấp nhận cả định dạng { data: [...] } hoặc [...]
    categories = data.data || (Array.isArray(data) ? data : []);
    renderCategories();
  } catch (e) {
    console.error("Error loading categories:", e);
  }
}

// Load Default Payment Account
async function loadDefaultPaymentAccount() {
  try {
    const res = await fetch(`${window.CONFIG?.API_BASE_URL}/paymentaccounts`, {
      headers: getAuthHeaders(),
    });
    const data = await res.json();
    const accounts = data.data || [];
    const defaultAccount = accounts.find((a) => a.isDefault) || accounts[0];

    if (defaultAccount) {
      window.defaultPaymentAccount = defaultAccount;
      // Update transfer info
      document.getElementById("transferAccount").textContent =
        defaultAccount.accountNumber;
      document.getElementById("transferOwner").textContent =
        defaultAccount.accountHolderName;
      document.getElementById("transferBank").textContent =
        defaultAccount.bankName;
    }
  } catch (e) {
    console.error("Error loading payment account:", e);
  }
}

// Render Categories
function renderCategories() {
  const container = document.getElementById("categoryList");
  if (!container) return;
  container.innerHTML = categories
    .map(
      (c) => `
        <button class="category-btn" data-category="${c.id}">
            <i class="fas fa-tag"></i>${c.name}
        </button>
    `,
    )
    .join("");

  document.querySelectorAll(".category-btn").forEach((btn) => {
    btn.addEventListener("click", () => {
      selectedCategory = btn.dataset.category;
      searchResults = null;
      document
        .querySelectorAll(".category-btn")
        .forEach((b) => b.classList.remove("active"));
      btn.classList.add("active");
      renderProducts();
    });
  });
}

// Render Products
function renderProducts() {
  const container = document.getElementById("productsGrid");
  if (!container) return;
  const source =
    searchResults !== null
      ? searchResults
      : selectedCategory === "all"
        ? products
        : products.filter(
            (p) =>
              p.category?.id == selectedCategory ||
              p.categoryId == selectedCategory,
          );

  if (!source || source.length === 0) {
    container.innerHTML = `
      <div class="products-loading">
          <i class="fas fa-search"></i>
          <p>Không tìm thấy sản phẩm</p>
      </div>
    `;
    return;
  }

  container.innerHTML = source
    .map(
      (p) => `
        <div class="product-card" onclick="addToCart(${p.id})">
            <div class="product-image"><i class="fas fa-box"></i></div>
            <div class="product-info">
                <div class="product-name">${p.name}</div>
                <div class="product-price">${formatVND(p.sellPrice)}</div>
                <div class="product-stock ${p.stockQuantity < 10 ? "low" : ""}">Tồn: ${p.stockQuantity}</div>
            </div>
        </div>
    `,
    )
    .join("");
}

async function handleProductSearch() {
  const query = document.getElementById("barcodeInput").value.trim();
  const dropdown = document.getElementById("searchDropdown");

  if (!query) {
    dropdown.style.display = "none";
    searchResults = null;
    renderProducts();
    return;
  }

  try {
    const res = await fetch(
      `${window.CONFIG?.API_BASE_URL}/products/search?keyword=${encodeURIComponent(query)}`,
      { headers: getAuthHeaders() },
    );
    const data = await res.json();
    const results = data.data || [];

    if (results.length === 0) {
      dropdown.style.display = "none";
      showToast("Không tìm thấy sản phẩm", "warning");
      return;
    }

    // Populate dropdown
    dropdown.innerHTML = results
      .map(
        (p) => `
        <div class="search-item" onclick="addToCart(${p.id}); document.getElementById('searchDropdown').style.display='none'; document.getElementById('barcodeInput').value=''">
            <div>
                <span class="name">${p.name}</span>
                <span class="stock">(Tồn: ${p.stockQuantity})</span>
            </div>
            <span class="price">${formatVND(p.sellPrice)}</span>
        </div>
    `,
      )
      .join("");
    dropdown.style.display = "block";

    // Also update productsGrid if it exists (for compatibility)
    if (document.getElementById("productsGrid")) {
      searchResults = results;
      renderProducts();
    }
  } catch (e) {
    showToast("Lỗi tìm kiếm sản phẩm", "error");
  }
}

// Add click listener to close dropdown when clicking outside
document.addEventListener("click", (e) => {
  const dropdown = document.getElementById("searchDropdown");
  const barcodeInput = document.getElementById("barcodeInput");
  const btnScan = document.getElementById("btnScan");

  if (
    dropdown &&
    !dropdown.contains(e.target) &&
    e.target !== barcodeInput &&
    btnScan &&
    !btnScan.contains(e.target)
  ) {
    dropdown.style.display = "none";
  }
});

// Scan Barcode - Cập nhật để nhận tham số trực tiếp
async function scanBarcode(manualBarcode = null) {
  const barcode =
    manualBarcode || document.getElementById("barcodeInput").value.trim();
  if (!barcode) return;

  try {
    const res = await fetch(`${window.CONFIG?.API_BASE_URL}/pos/scan-barcode`, {
      method: "POST",
      headers: getAuthHeaders(),
      body: JSON.stringify({ barcode }),
    });
    const data = await res.json();

    if (data.success) {
      addToCart(data.product.id, data.product);
      // Xóa ô nhập liệu sau khi quét thành công
      document.getElementById("barcodeInput").value = "";
      document.getElementById("searchDropdown").style.display = "none";
      showToast(`Đã thêm: ${data.product.name}`, "success");
    } else {
      showToast(data.message, "error");
    }
  } catch (e) {
    showToast("Không tìm thấy sản phẩm", "error");
  }
}

// Add to Cart
function addToCart(productId, productData = null) {
  const product = productData || products.find((p) => p.id == productId);
  if (!product) return;

  if (product.stockQuantity <= 0) {
    showToast("Sản phẩm đã hết hàng", "warning");
    return;
  }

  const existing = cart.find((item) => item.productId == productId);
  if (existing) {
    if (existing.quantity >= product.stockQuantity) {
      showToast("Đã đạt số lượng tồn kho tối đa", "warning");
      return;
    }
    existing.quantity++;
  } else {
    cart.push({
      productId: product.id,
      name: product.name,
      price: product.sellPrice,
      quantity: 1,
      stock: product.stockQuantity,
    });
  }
  renderCart();
}

// Render Cart
function renderCart() {
  const container = document.getElementById("cartItems");

  if (cart.length === 0) {
    container.innerHTML = `
      <div class="cart-empty" id="cartEmpty">
        <i class="fas fa-cart-arrow-down"></i>
        <p>Giỏ hàng trống</p>
        <span>Quét mã vạch hoặc chọn sản phẩm để thêm vào giỏ</span>
      </div>
    `;
  } else {
    container.innerHTML = cart
      .map(
        (item, index) => `
            <div class="cart-item">
                <div class="cart-item-image"><i class="fas fa-box"></i></div>
                <div class="cart-item-details">
                    <div class="cart-item-name">${item.name}</div>
                    <div class="cart-item-price">${formatVND(item.price)}</div>
                </div>
                <div class="cart-item-actions">
                    <div class="quantity-control">
                        <button onclick="updateQuantity(${index}, -1)">-</button>
                        <span>${item.quantity}</span>
                        <button onclick="updateQuantity(${index}, 1)">+</button>
                    </div>
                    <button class="btn-remove-item" onclick="removeFromCart(${index})"><i class="fas fa-trash"></i></button>
                </div>
                <div class="cart-item-total">${formatVND(item.price * item.quantity)}</div>
            </div>
        `,
      )
      .join("");
  }

  updateCartSummary();
}

// Update Quantity
function updateQuantity(index, delta) {
  const item = cart[index];
  const newQty = item.quantity + delta;

  if (newQty > item.stock) {
    showToast("Đã đạt số lượng tồn kho tối đa", "warning");
    return;
  }

  if (newQty <= 0) {
    cart.splice(index, 1);
  } else {
    cart[index].quantity = newQty;
  }
  renderCart();
}

// Remove from Cart
function removeFromCart(index) {
  cart.splice(index, 1);
  renderCart();
}

// Update Cart Summary
function updateCartSummary() {
  const subtotal = cart.reduce(
    (sum, item) => sum + item.price * item.quantity,
    0,
  );
  const discount =
    parseFloat(document.getElementById("discountAmount").value) || 0;
  const total = Math.max(0, subtotal - discount);

  document.getElementById("subtotal").textContent = formatVND(subtotal);
  document.getElementById("totalAmount").textContent = formatVND(total);
  document.getElementById("cartCount").textContent =
    `${cart.reduce((sum, item) => sum + item.quantity, 0)} sản phẩm`;
  document.getElementById("paymentAmount").textContent = formatVND(total);
  document.getElementById("btnPayment").disabled = cart.length === 0;

  // Auto calculate cash received
  document.getElementById("cashReceived").value =
    Math.ceil(total / 1000) * 1000;
  updateChange();
}

// Update Change
function updateChange() {
  const total =
    parseFloat(
      document.getElementById("totalAmount").textContent.replace(/[^\d]/g, ""),
    ) || 0;
  const received =
    parseFloat(document.getElementById("cashReceived").value) || 0;
  const change = Math.max(0, received - total);
  document.getElementById("changeAmount").textContent = formatVND(change);
}

// Clear Cart - Reset everything
function clearCart() {
  cart = [];
  selectedCustomer = null;

  // Reset discount input
  document.getElementById("discountAmount").value = "0";

  // Reset payment fields
  document.getElementById("paymentNote").value = "";
  document.getElementById("cashReceived").value = "0";
  document.getElementById("changeAmount").textContent = formatVND(0);
  selectPaymentMethod("cash");
  closePaymentModal();

  // Reset customer
  document.getElementById("customerInfo").style.display = "none";
  document.getElementById("customerHeader").style.display = "flex";
  document.getElementById("customerSearch").style.display = "none";
  document.getElementById("customerPhone").value = "";

  // Reset search and barcode input
  searchResults = null;
  document.getElementById("barcodeInput").value = "";

  // Reset QR display
  document.getElementById("qrDisplay").innerHTML = "<p>Đang tải mã QR...</p>";

  // Render empty cart
  renderCart();
}

// Hold Order
function holdOrder() {
  if (cart.length === 0) {
    showToast("Giỏ hàng trống", "warning");
    return;
  }

  const heldOrders = JSON.parse(localStorage.getItem("heldOrders") || "[]");
  heldOrders.push({
    id: Date.now(),
    cart: [...cart],
    customer: selectedCustomer,
    total: document.getElementById("totalAmount").textContent,
    time: new Date().toLocaleString("vi-VN"),
  });
  localStorage.setItem("heldOrders", JSON.stringify(heldOrders));
  clearCart();
  showToast("Đã tạm giữ đơn hàng", "success");
}

// View Held Orders
function viewHeldOrders() {
  const heldOrders = JSON.parse(localStorage.getItem("heldOrders") || "[]");
  if (heldOrders.length === 0) {
    showToast("Không có đơn hàng tạm giữ", "info");
    return;
  }

  // Simple alert for now - can be enhanced with modal
  const list = heldOrders
    .map((o, i) => `${i + 1}. ${o.time} - ${o.total}`)
    .join("\n");
  const choice = confirm(
    `Đơn tạm giữ:\n${list}\n\nChọn OK để lấy đơn cuối cùng, Cancel để xóa tất cả`,
  );

  if (choice) {
    const last = heldOrders.pop();
    localStorage.setItem("heldOrders", JSON.stringify(heldOrders));
    cart = last.cart;
    selectedCustomer = last.customer;
    renderCart();
    showToast("Đã lấy đơn hàng", "success");
  } else {
    localStorage.removeItem("heldOrders");
    showToast("Đã xóa tất cả đơn tạm", "info");
  }
}

// Open Calculator
function openCalculator() {
  const expr = prompt("Nhập biểu thức tính toán (ví dụ: 100000 + 50000):");
  if (!expr) return;
  try {
    const result = eval(expr.replace(/[^\d+\-*/.]/g, ""));
    alert(`Kết quả: ${formatVND(result)}`);
  } catch (e) {
    showToast("Biểu thức không hợp lệ", "error");
  }
}

// Customer
function toggleCustomerSearch(show) {
  document.getElementById("customerHeader").style.display = show
    ? "none"
    : "flex";
  document.getElementById("customerSearch").style.display = show
    ? "flex"
    : "none";
  document.getElementById("customerInfo").style.display = "none";
  if (show) document.getElementById("customerPhone").focus();
}

async function searchCustomer() {
  const phone = document.getElementById("customerPhone").value.trim();
  if (!phone) return;

  try {
    // SỬA: Dùng API search/quick dành riêng cho POS, không yêu cầu quyền view
    const res = await fetch(
      `${window.CONFIG?.API_BASE_URL}/customers/search/quick?keyword=${phone}`,
      { headers: getAuthHeaders() },
    );
    const data = await res.json();
    const customers = data.data || [];

    if (customers.length > 0) {
      selectedCustomer = customers[0];
      document.getElementById("customerNameDisplay").textContent =
        selectedCustomer.fullName;
      document.getElementById("customerPhoneDisplay").textContent =
        selectedCustomer.phone;
      document.getElementById("customerSearch").style.display = "none";
      document.getElementById("customerInfo").style.display = "flex";
      showToast(`Đã chọn khách hàng: ${selectedCustomer.fullName}`, "success");
    } else {
      showToast("Không tìm thấy khách hàng với số điện thoại này", "warning");
    }
  } catch (e) {
    console.error("Search Customer Error:", e);
    showToast("Lỗi tìm kiếm khách hàng", "error");
  }
}

function clearCustomer() {
  selectedCustomer = null;
  document.getElementById("customerInfo").style.display = "none";
  document.getElementById("customerHeader").style.display = "flex";
}

// Payment Modal
function openPaymentModal() {
  const total = document.getElementById("totalAmount").textContent;
  document.getElementById("paymentAmount").textContent = total;
  document.getElementById("paymentModal").classList.add("show");
  document.getElementById("paymentModal").style.display = "flex";

  // Tự động tạo QR khi mở modal với phương thức QR
  if (currentPaymentMethod === "qr") {
    generateQR();
  }
}

function closePaymentModal() {
  document.getElementById("paymentModal").classList.remove("show");
  document.getElementById("paymentModal").style.display = "none";
}

function selectPaymentMethod(method) {
  currentPaymentMethod = method;
  document
    .querySelectorAll(".payment-method-btn")
    .forEach((btn) => btn.classList.remove("active"));
  document.querySelector(`[data-method="${method}"]`).classList.add("active");

  document.getElementById("cashForm").style.display =
    method === "cash" ? "block" : "none";
  document.getElementById("qrForm").style.display =
    method === "qr" ? "block" : "none";
  document.getElementById("transferForm").style.display =
    method === "transfer" ? "block" : "none";

  // Auto generate QR when switch to QR method
  if (method === "qr") {
    generateQR();
  }
}

// Generate QR - không cần chọn ngân hàng, dùng tài khoản mặc định
async function generateQR() {
  const total = parseFloat(
    document.getElementById("totalAmount").textContent.replace(/[^\d]/g, ""),
  );

  if (!total || total <= 0) {
    showToast("Không có tiền để thanh toán", "warning");
    return;
  }

  // Hiển thị loading
  document.getElementById("qrDisplay").innerHTML = `
        <div style="padding: 40px;">
            <i class="fas fa-spinner fa-spin" style="font-size: 32px; color: var(--primary);"></i>
            <p style="margin-top: 16px;">Đang tạo mã QR...</p>
        </div>
    `;

  try {
    // API không cần bankBin, sẽ dùng tài khoản mặc định
    const res = await fetch(`${window.CONFIG?.API_BASE_URL}/pos/qr-payment`, {
      method: "POST",
      headers: getAuthHeaders(),
      body: JSON.stringify({
        amount: total,
        description: `Thanh toan don hang`,
      }),
    });
    const data = await res.json();

    if (data.success) {
      const warning =
        data.data.qrType === "Simple"
          ? `<p style="margin-top: 12px; color: var(--warning); font-size: 14px;">
                        Chú ý: QR tạo theo dạng văn bản. Nếu app ngân hàng báo sai ngân hàng, vui lòng kiểm tra BankBin của tài khoản thanh toán.
                   </p>`
          : "";

      document.getElementById("qrDisplay").innerHTML = `
                <img src="${data.data.qrImageBase64}" alt="QR Code" style="max-width: 200px;">
                <p style="margin-top: 16px; font-weight: 600; color: var(--gray-700);">
                    ${data.data.bankName} - ${data.data.accountNumber}
                </p>
                <p style="margin-top: 8px; color: var(--gray-500);">Quét mã QR để thanh toán</p>
                <p style="margin-top: 8px; font-size: 24px; font-weight: 700; color: var(--primary);">${formatVND(total)}</p>
                ${warning}
            `;
    } else {
      document.getElementById("qrDisplay").innerHTML = `
                <p style="color: var(--danger);">${data.message || "Không thể tạo QR"}</p>
            `;
    }
  } catch (e) {
    console.error("QR Error:", e);
    document.getElementById("qrDisplay").innerHTML = `
            <p style="color: var(--danger);">Lỗi tạo mã QR. Vui lòng thử lại.</p>
        `;
  }
}

// Complete Payment
async function completePayment() {
  if (cart.length === 0) return;

  const subtotal = cart.reduce(
    (sum, item) => sum + item.price * item.quantity,
    0,
  );
  const discount =
    parseFloat(document.getElementById("discountAmount").value) || 0;
  const total = Math.max(0, subtotal - discount);
  const note = document.getElementById("paymentNote").value;

  // Nếu là tiền mặt, lấy số tiền khách đưa. Nếu là QR/Chuyển khoản, lấy đúng tổng tiền.
  let paidAmount = total;
  if (currentPaymentMethod === "cash") {
    paidAmount =
      parseFloat(document.getElementById("cashReceived").value) || total;
  }

  const items = cart.map((item) => ({
    productId: item.productId,
    quantity: item.quantity,
    unitPrice: item.price,
    discountAmount: 0,
  }));

  const invoiceData = {
    customerId: selectedCustomer?.id || null,
    invoiceType: "SALE",
    paymentMethod: currentPaymentMethod.toUpperCase(),
    discountAmount: discount,
    paidAmount: paidAmount,
    shiftId: currentShiftId,
    note: note,
    items: items,
  };

  // Disable button trong khi xử lý
  const btn = document.getElementById("btnCompletePayment");
  btn.disabled = true;
  btn.innerHTML = '<i class="fas fa-spinner fa-spin"></i> Đang xử lý...';

  try {
    const res = await fetch(`${window.CONFIG?.API_BASE_URL}/invoices`, {
      method: "POST",
      headers: getAuthHeaders(),
      body: JSON.stringify(invoiceData),
    });
    const data = await res.json();

    if (data.success) {
      showToast("Thanh toán thành công!", "success");
      closePaymentModal();

      const invoice = data.data;

      // Nếu là thanh toán QR, gọi thêm API xác nhận POS
      if (currentPaymentMethod === "qr") {
        try {
          await fetch(`${window.CONFIG?.API_BASE_URL}/pos/confirm-qr-payment`, {
            method: "POST",
            headers: getAuthHeaders(),
            body: JSON.stringify({
              invoiceId: invoice.id,
              referenceCode: "", // Có thể bổ sung ô nhập mã này ở modal payment nếu cần
              note: "Xác nhận tự động từ POS",
            }),
          });
        } catch (confirmError) {
          console.error("Error confirming QR payment:", confirmError);
        }
      }

      // Hiển thị chi tiết hóa đơn
      showInvoiceDetailModal(invoice);
    } else {
      showToast(data.message || "Lỗi thanh toán", "error");
    }
  } catch (e) {
    showToast("Lỗi kết nối server", "error");
  } finally {
    btn.disabled = false;
    btn.innerHTML = '<i class="fas fa-check"></i> Hoàn tất thanh toán';
  }
}

// Invoice Detail Modal Functions
function showInvoiceDetailModal(invoice) {
  const modal = document.getElementById("invoiceModal");
  const details = document.getElementById("invoiceDetails");
  const printBtn = document.getElementById("btnPrintInvoice");

  if (!modal || !details) return;

  // Store invoice ID for printing
  printBtn.dataset.invoiceId = invoice.id;

  let itemsHtml = (invoice.items || [])
    .map(
      (item, index) => `
        <tr>
            <td style="padding: 8px 0; border-bottom: 1px solid #f1f5f9;">${index + 1}</td>
            <td style="padding: 8px 0; border-bottom: 1px solid #f1f5f9;">
                <div class="font-medium text-gray-900">${item.productName}</div>
            </td>
            <td style="padding: 8px 0; border-bottom: 1px solid #f1f5f9; text-right">${formatVND(item.unitPrice)}</td>
            <td style="padding: 8px 0; border-bottom: 1px solid #f1f5f9; text-center">${item.quantity}</td>
            <td style="padding: 8px 0; border-bottom: 1px solid #f1f5f9; text-right font-semibold">${formatVND(item.lineTotal)}</td>
        </tr>
    `,
    )
    .join("");

  details.innerHTML = `
        <div style="display: grid; grid-template-columns: 1fr 1fr; gap: 15px; margin-bottom: 20px; font-size: 14px;">
            <div><label style="color: #64748b; font-size: 12px; display: block;">SỐ HÓA ĐƠN</label><span style="font-weight: 600;">${invoice.invoiceNo}</span></div>
            <div><label style="color: #64748b; font-size: 12px; display: block;">THỜI GIAN</label><span style="font-weight: 600;">${formatDate(invoice.createdAt, true)}</span></div>
            <div><label style="color: #64748b; font-size: 12px; display: block;">KHÁCH HÀNG</label><span style="font-weight: 600;">${invoice.customerName || "Khách vãng lai"}</span></div>
            <div><label style="color: #64748b; font-size: 12px; display: block;">THU NGÂN</label><span style="font-weight: 600;">${invoice.cashierName || "Cashier"}</span></div>
            <div><label style="color: #64748b; font-size: 12px; display: block;">THANH TOÁN</label><span class="badge ${getPaymentMethodBadgeClass(invoice.paymentMethod)}">${translatePaymentMethod(invoice.paymentMethod)}</span></div>
            <div><label style="color: #64748b; font-size: 12px; display: block;">TRẠNG THÁI</label><span class="badge badge-paid">Đã thanh toán</span></div>
        </div>

        <table style="width: 100%; border-collapse: collapse; margin-bottom: 20px; font-size: 14px;">
            <thead>
                <tr style="text-align: left; color: #64748b; border-bottom: 1px solid #e2e8f0;">
                    <th style="padding: 8px 0;">#</th>
                    <th style="padding: 8px 0;">Sản phẩm</th>
                    <th style="padding: 8px 0; text-align: right;">Đơn giá</th>
                    <th style="padding: 8px 0; text-align: center;">SL</th>
                    <th style="padding: 8px 0; text-align: right;">Tổng</th>
                </tr>
            </thead>
            <tbody>${itemsHtml}</tbody>
        </table>

        <div style="background: #f8fafc; padding: 15px; border-radius: 8px; font-size: 14px;">
            <div style="display: flex; justify-content: space-between; margin-bottom: 5px;">
                <span style="color: #64748b;">Tạm tính:</span>
                <span>${formatVND(invoice.subtotal)}</span>
            </div>
            <div style="display: flex; justify-content: space-between; margin-bottom: 5px;">
                <span style="color: #64748b;">Giảm giá:</span>
                <span style="color: #ef4444;">-${formatVND(invoice.discountAmount)}</span>
            </div>
            <div style="display: flex; justify-content: space-between; padding-top: 10px; border-top: 1px solid #e2e8f0; font-weight: 700; font-size: 16px; color: var(--primary);">
                <span>TỔNG CỘNG:</span>
                <span>${formatVND(invoice.totalAmount)}</span>
            </div>
            <div style="display: flex; justify-content: space-between; margin-top: 10px; font-size: 12px; color: #64748b;">
                <span>Khách đưa: ${formatVND(invoice.paidAmount)}</span>
                <span>Tiền thừa: ${formatVND(invoice.changeAmount)}</span>
            </div>
        </div>
    `;

  modal.classList.add("show");
  modal.style.display = "flex";
}

function closeInvoiceModal() {
  const modal = document.getElementById("invoiceModal");
  if (modal) {
    modal.classList.remove("show");
    modal.style.display = "none";
  }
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

function formatDate(dateString, includeTime = false) {
  if (!dateString) return "";
  const date = new Date(dateString);
  const d = date.getDate().toString().padStart(2, "0");
  const m = (date.getMonth() + 1).toString().padStart(2, "0");
  const y = date.getFullYear();

  if (includeTime) {
    const h = date.getHours().toString().padStart(2, "0");
    const min = date.getMinutes().toString().padStart(2, "0");
    return `${d}/${m}/${y} ${h}:${min}`;
  }
  return `${d}/${m}/${y}`;
}

// Logout
async function handleLogout(e) {
  e.preventDefault();
  localStorage.clear();
  window.location.href = "../../index.html";
}

// Utilities
function formatVND(value) {
  return new Intl.NumberFormat("vi-VN", {
    style: "currency",
    currency: "VND",
    maximumFractionDigits: 0,
  }).format(value || 0);
}

function showToast(message, type) {
  const toast = document.createElement("div");
  toast.style.cssText = `
        position: fixed; top: 20px; right: 20px; z-index: 9999;
        background: ${type === "success" ? "#10b981" : type === "error" ? "#ef4444" : type === "warning" ? "#f59e0b" : "#3b82f6"};
        color: white; padding: 16px 24px; border-radius: 8px;
        box-shadow: 0 4px 12px rgba(0,0,0,0.15);
        animation: slideIn 0.3s ease;
        font-weight: 500;
    `;
  toast.textContent = message;
  document.body.appendChild(toast);
  setTimeout(() => toast.remove(), 3000);
}

// Add CSS animation
const style = document.createElement("style");
style.textContent = `
    @keyframes slideIn {
        from { transform: translateX(100%); opacity: 0; }
        to { transform: translateX(0); opacity: 1; }
    }
`;
document.head.appendChild(style);

// Expose functions to window for inline onclick handlers
window.updateQuantity = updateQuantity;
window.removeFromCart = removeFromCart;
window.addToCart = addToCart;
