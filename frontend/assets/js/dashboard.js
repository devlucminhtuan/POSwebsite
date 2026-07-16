/**
 * Dashboard JavaScript
 * SuperMarket Mini - Modern Admin Dashboard
 * Phase 2: Enhanced UI
 * FIXED: Gọi API thật thay vì dữ liệu demo
 */

// Global variables
let revenueChart = null;

/**
 * Initialize Dashboard
 */
document.addEventListener('DOMContentLoaded', async function() {
    console.log('[Dashboard] Initializing...');
    
    // Check authentication
    if (!checkAuth()) {
        window.location.href = './index.html';
        return;
    }
    
    // Initialize sidebar
    initSidebar();
    
    // Initialize user menu
    initUserMenu();
    
    // Initialize notifications
    initNotifications();
    
    // Load dashboard data từ API thật
    await loadDashboardDataReal();
    
    // Setup logout button
    document.getElementById('logoutBtn')?.addEventListener('click', handleLogout);
    
    console.log('[Dashboard] Initialization complete');
});

/**
 * Check Authentication
 */
function checkAuth() {
    const token = localStorage.getItem(window.CONFIG?.TOKEN_KEY || 'supermarket_token');
    return !!token;
}

/**
 * Initialize Sidebar
 */
function initSidebar() {
    const sidebarToggle = document.getElementById('sidebarToggle');
    const appLayout = document.querySelector('.app-layout');
    
    // Toggle sidebar on mobile
    if (sidebarToggle) {
        sidebarToggle.addEventListener('click', () => {
            appLayout?.classList.toggle('sidebar-open');
        });
    }
    
    // Initialize submenu toggles
    const navItems = document.querySelectorAll('.nav-item');
    navItems.forEach(item => {
        const link = item.querySelector('.nav-link');
        const submenu = item.querySelector('.submenu');
        
        if (submenu && link) {
            link.addEventListener('click', (e) => {
                // Chỉ toggle khi click vào arrow hoặc không có href
                const isArrow = e.target.classList.contains('submenu-arrow');
                const href = link.getAttribute('href');
                if (isArrow || !href || href === '#' || href === 'javascript:void(0)') {
                    if (isArrow) e.preventDefault();
                    item.classList.toggle('expanded');
                }
            });
        }
    });
}

/**
 * Initialize User Menu
 */
function initUserMenu() {
    const userInfo = document.getElementById('userInfo');
    const userDropdown = document.getElementById('userDropdown');
    
    if (userInfo && userDropdown) {
        userInfo.addEventListener('click', (e) => {
            e.stopPropagation();
            userDropdown.classList.toggle('show');
        });
        
        document.addEventListener('click', () => {
            userDropdown.classList.remove('show');
        });
        
        loadUserInfo();
    }
}

/**
 * Load User Info từ localStorage
 */
function loadUserInfo() {
    const userKey = window.CONFIG?.USER_KEY || 'supermarket_user';
    const userStr = localStorage.getItem(userKey);
    
    if (userStr) {
        try {
            const user = JSON.parse(userStr);
            const userNameEl = document.getElementById('userName');
            const userRoleEl = document.getElementById('userRole');
            
            if (userNameEl) userNameEl.textContent = user.fullName || user.username || 'User';
            if (userRoleEl) userRoleEl.textContent = user.role || 'Admin';
        } catch (e) {
            console.error('[Dashboard] Error parsing user:', e);
        }
    }
}

/**
 * Initialize Notifications
 */
function initNotifications() {
    const notificationBtn = document.getElementById('notificationBtn');
    if (notificationBtn) {
        notificationBtn.addEventListener('click', () => {
            showToast('Chức năng thông báo đang phát triển', 'info');
        });
    }
}

/**
 * Load Dashboard Data từ API THẬT
 * Sử dụng endpoint /api/reports/dashboard
 */
async function loadDashboardDataReal() {
    try {
        console.log('[Dashboard] Loading REAL data from API...');
        
        const API_BASE_URL = window.CONFIG?.API_BASE_URL || 'http://localhost:5071/api';
        
        // 1. Load Dashboard Summary từ API /reports/dashboard
        const dashboardResponse = await fetch(`${API_BASE_URL}/reports/dashboard`, {
            headers: getAuthHeaders()
        });
        
        console.log('[Dashboard] /reports/dashboard response:', dashboardResponse.status);
        
        if (dashboardResponse.ok) {
            const data = await dashboardResponse.json();
            console.log('[Dashboard] Dashboard data:', data);
            
            if (data.success) {
                // Cập nhật KPI cards với dữ liệu THẬT
                updateKpiValue('kpiRevenue', formatVND(data.today?.sales || 0));
                updateKpiValue('kpiInvoices', (data.today?.invoiceCount || 0).toString());
                updateKpiValue('kpiProducts', (data.products?.total || 0).toLocaleString());
                updateKpiValue('kpiInventory', (data.products?.lowStock || 0).toLocaleString());
            }
        } else {
            console.warn('[Dashboard] Cannot load /reports/dashboard, trying individual endpoints...');
            // Fallback: load từng endpoint riêng
            await loadKpiFromIndividualEndpoints();
        }
        
        // 2. Load Top Products từ API
        const topProductsResponse = await fetch(`${API_BASE_URL}/reports/products/top-selling?top=5`, {
            headers: getAuthHeaders()
        });
        
        console.log('[Dashboard] Top products response:', topProductsResponse.status);
        
        if (topProductsResponse.ok) {
            const topData = await topProductsResponse.json();
            console.log('[Dashboard] Top products data:', topData);
            
            if (topData.success && topData.data && topData.data.length > 0) {
                // Map từ API format sang format hiển thị
                const products = topData.data.map(p => ({
                    name: p.productName,
                    quantitySold: p.totalQuantity,
                    revenue: p.totalRevenue
                }));
                renderTopProducts(products);
            } else {
                showEmptyTopProducts('Chưa có sản phẩm nào được bán');
            }
        } else {
            showEmptyTopProducts('Không thể tải danh sách sản phẩm');
        }
        
        // 3. Load Chart Data (7 ngày gần nhất)
        await loadChartData();
        
    } catch (error) {
        console.error('[Dashboard] Error loading data:', error);
        showErrorOnDashboard('Không thể tải dữ liệu từ server');
    }
}

/**
 * Load KPI từ các endpoint riêng lẻ (fallback)
 */
async function loadKpiFromIndividualEndpoints() {
    const API_BASE_URL = window.CONFIG?.API_BASE_URL || 'http://localhost:5071/api';
    
    // Load products count
    try {
        const productsRes = await fetch(`${API_BASE_URL}/products`, {
            headers: getAuthHeaders()
        });
        if (productsRes.ok) {
            const productsData = await productsRes.json();
            const count = Array.isArray(productsData) ? productsData.length : (productsData.count || 0);
            updateKpiValue('kpiProducts', count.toLocaleString());
        }
    } catch (e) {
        updateKpiValue('kpiProducts', '0');
    }
    
    // Load today's revenue from invoices
    try {
        const today = new Date().toISOString().split('T')[0];
        const invoicesRes = await fetch(`${API_BASE_URL}/invoices?fromDate=${today}&toDate=${today}`, {
            headers: getAuthHeaders()
        });
        if (invoicesRes.ok) {
            const invoicesData = await invoicesRes.json();
            const invoices = Array.isArray(invoicesData) ? invoicesData : (invoicesData.data || []);
            const totalRevenue = invoices.reduce((sum, inv) => sum + (inv.totalAmount || 0), 0);
            const count = invoices.length;
            updateKpiValue('kpiRevenue', formatVND(totalRevenue));
            updateKpiValue('kpiInvoices', count.toString());
        }
    } catch (e) {
        updateKpiValue('kpiRevenue', formatVND(0));
        updateKpiValue('kpiInvoices', '0');
    }
    
    // Load low stock count
    try {
        const lowStockRes = await fetch(`${API_BASE_URL}/inventory/low-stock`, {
            headers: getAuthHeaders()
        });
        if (lowStockRes.ok) {
            const lowStockData = await lowStockRes.json();
            const count = Array.isArray(lowStockData) ? lowStockData.length : 0;
            updateKpiValue('kpiInventory', count.toLocaleString());
        }
    } catch (e) {
        updateKpiValue('kpiInventory', '0');
    }
}

/**
 * Load Chart Data - 7 ngày doanh thu
 */
async function loadChartData() {
    try {
        const API_BASE_URL = window.CONFIG?.API_BASE_URL || 'http://localhost:5071/api';
        
        // Lấy 7 ngày gần nhất
        const endDate = new Date().toISOString().split('T')[0];
        const startDate = new Date(Date.now() - 7 * 24 * 60 * 60 * 1000).toISOString().split('T')[0];
        
        const response = await fetch(
            `${API_BASE_URL}/reports/sales/daily?fromDate=${startDate}&toDate=${endDate}`,
            { headers: getAuthHeaders() }
        );
        
        if (response.ok) {
            const data = await response.json();
            if (data.success && data.data) {
                initRevenueChartWithData(data.data);
                return;
            }
        }
        
        // Nếu API không work, hiển thị chart rỗng
        initEmptyChart();
        
    } catch (error) {
        console.error('[Dashboard] Error loading chart:', error);
        initEmptyChart();
    }
}

/**
 * Update KPI Value
 */
function updateKpiValue(elementId, value) {
    const element = document.getElementById(elementId);
    if (element) {
        // Remove skeleton if exists
        const skeleton = element.querySelector('.skeleton');
        if (skeleton) {
            skeleton.remove();
        }
        
        // Fade in effect
        element.style.opacity = '0';
        element.textContent = value;
        element.style.opacity = '1';
        element.style.transition = 'opacity 0.5s ease';
    }
}

/**
 * Render Top Products
 */
function renderTopProducts(products) {
    const container = document.getElementById('topProductsList');
    if (!container) return;
    
    if (products.length === 0) {
        container.innerHTML = '<p style="text-align: center; color: #6b7280; padding: 20px;">Chưa có dữ liệu</p>';
        return;
    }
    
    const html = products.map((product, index) => `
        <div class="top-product-item fade-in" style="animation-delay: ${(index + 1) * 0.1}s;">
            <div class="product-rank">${index + 1}</div>
            <div class="product-info">
                <div class="product-name">${escapeHtml(product.name)}</div>
                <div class="product-sales">${product.quantitySold} đã bán</div>
            </div>
            <div class="product-amount">${formatVND(product.revenue)}</div>
        </div>
    `).join('');
    
    container.innerHTML = html;
}

/**
 * Show empty state for top products
 */
function showEmptyTopProducts(message) {
    const container = document.getElementById('topProductsList');
    if (container) {
        container.innerHTML = `<p style="text-align: center; color: #6b7280; padding: 20px;">${message}</p>`;
    }
}

/**
 * Show error on dashboard
 */
function showErrorOnDashboard(message) {
    // Update all KPIs to show error
    ['kpiRevenue', 'kpiInvoices', 'kpiProducts', 'kpiInventory'].forEach(id => {
        const el = document.getElementById(id);
        if (el) {
            el.innerHTML = `<span style="color: #ef4444; font-size: 14px;">${message}</span>`;
        }
    });
}

/**
 * Initialize Revenue Chart with REAL data
 */
function initRevenueChartWithData(dailyData) {
    const ctx = document.getElementById('revenueChart');
    if (!ctx) return;
    
    // Destroy existing chart
    if (revenueChart) {
        revenueChart.destroy();
    }
    
    // Map data từ API
    const labels = dailyData.map(d => {
        const date = new Date(d.date);
        const dayName = ['CN', 'T2', 'T3', 'T4', 'T5', 'T6', 'T7'][date.getDay()];
        return `${dayName} ${date.getDate()}/${date.getMonth() + 1}`;
    });
    
    const data = dailyData.map(d => d.totalSales || d.sales || 0);
    
    revenueChart = new Chart(ctx, {
        type: 'bar',
        data: {
            labels: labels,
            datasets: [{
                label: 'Doanh thu',
                data: data,
                backgroundColor: 'rgba(59, 130, 246, 0.8)',
                borderColor: '#3b82f6',
                borderWidth: 0,
                borderRadius: 8,
                borderSkipped: false
            }]
        },
        options: {
            responsive: true,
            maintainAspectRatio: false,
            animation: {
                duration: 1000,
                easing: 'easeInOutQuart'
            },
            plugins: {
                legend: { display: false },
                tooltip: {
                    backgroundColor: 'rgba(17, 24, 39, 0.9)',
                    padding: 12,
                    cornerRadius: 8,
                    callbacks: {
                        label: function(context) {
                            return 'Doanh thu: ' + formatVND(context.raw);
                        }
                    }
                }
            },
            scales: {
                y: {
                    beginAtZero: true,
                    grid: {
                        color: 'rgba(0, 0, 0, 0.05)',
                        drawBorder: false
                    },
                    ticks: {
                        callback: function(value) {
                            return (value / 1000000).toFixed(0) + 'M';
                        }
                    }
                },
                x: { grid: { display: false } }
            }
        }
    });
}

/**
 * Initialize empty chart (when no data)
 */
function initEmptyChart() {
    const ctx = document.getElementById('revenueChart');
    if (!ctx) return;
    
    if (revenueChart) {
        revenueChart.destroy();
    }
    
    // Hiển thị message "Chưa có dữ liệu"
    const parent = ctx.parentElement;
    parent.innerHTML = `
        <div style="text-align: center; padding: 80px 20px; color: #6b7280;">
            <i class="fas fa-chart-bar" style="font-size: 48px; margin-bottom: 16px;"></i>
            <p>Chưa có dữ liệu doanh thu</p>
        </div>
    `;
}

/**
 * Handle Logout
 */
async function handleLogout(e) {
    e.preventDefault();
    
    try {
        const API_BASE_URL = window.CONFIG?.API_BASE_URL || 'http://localhost:5071/api';
        const token = localStorage.getItem(window.CONFIG?.TOKEN_KEY || 'supermarket_token');
        
        if (token) {
            await fetch(`${API_BASE_URL}/auth/logout`, {
                method: 'POST',
                headers: {
                    'Authorization': `Bearer ${token}`,
                    'Content-Type': 'application/json'
                }
            });
        }
    } catch (error) {
        console.log('Logout API error:', error);
    } finally {
        localStorage.removeItem(window.CONFIG?.TOKEN_KEY || 'supermarket_token');
        localStorage.removeItem(window.CONFIG?.REFRESH_TOKEN_KEY || 'supermarket_refresh_token');
        localStorage.removeItem(window.CONFIG?.USER_KEY || 'supermarket_user');
        
        showToast('Đã đăng xuất', 'info');
        window.location.href = './index.html';
    }
}

/**
 * Get Auth Headers
 */
function getAuthHeaders() {
    const token = localStorage.getItem(window.CONFIG?.TOKEN_KEY || 'supermarket_token');
    return {
        'Authorization': `Bearer ${token}`,
        'Content-Type': 'application/json'
    };
}

/**
 * Format VND Currency
 */
function formatVND(value) {
    if (typeof value !== 'number') {
        value = parseFloat(value) || 0;
    }
    return new Intl.NumberFormat('vi-VN', {
        style: 'currency',
        currency: 'VND',
        minimumFractionDigits: 0,
        maximumFractionDigits: 0
    }).format(value);
}

/**
 * Show Toast Notification
 */
function showToast(message, type = 'info') {
    let container = document.getElementById('toast-container');
    if (!container) {
        container = document.createElement('div');
        container.id = 'toast-container';
        container.style.cssText = `
            position: fixed;
            top: 20px;
            right: 20px;
            z-index: 9999;
            display: flex;
            flex-direction: column;
            gap: 10px;
        `;
        document.body.appendChild(container);
    }
    
    const colors = {
        success: '#10b981',
        error: '#ef4444',
        warning: '#f59e0b',
        info: '#3b82f6'
    };
    
    const icons = {
        success: 'fa-check-circle',
        error: 'fa-exclamation-circle',
        warning: 'fa-exclamation-triangle',
        info: 'fa-info-circle'
    };
    
    const toast = document.createElement('div');
    toast.style.cssText = `
        background: white;
        border-left: 4px solid ${colors[type]};
        padding: 16px 20px;
        border-radius: 8px;
        box-shadow: 0 10px 15px -3px rgba(0,0,0,0.1);
        display: flex;
        align-items: center;
        gap: 12px;
        animation: slideInRight 0.3s ease;
        min-width: 300px;
    `;
    
    toast.innerHTML = `
        <i class="fas ${icons[type]}" style="color: ${colors[type]}; font-size: 20px;"></i>
        <span style="color: #374151; font-weight: 500;">${message}</span>
    `;
    
    container.appendChild(toast);
    
    setTimeout(() => {
        toast.style.animation = 'fadeOut 0.3s ease';
        setTimeout(() => toast.remove(), 300);
    }, 3000);
}

/**
 * Escape HTML
 */
function escapeHtml(text) {
    const div = document.createElement('div');
    div.textContent = text;
    return div.innerHTML;
}

// Add CSS animations
const style = document.createElement('style');
style.textContent = `
    @keyframes slideInRight {
        from { transform: translateX(100%); opacity: 0; }
        to { transform: translateX(0); opacity: 1; }
    }
    @keyframes fadeOut {
        from { opacity: 1; transform: translateX(0); }
        to { opacity: 0; transform: translateX(100%); }
    }
`;
document.head.appendChild(style);
