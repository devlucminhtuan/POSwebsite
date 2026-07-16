/**
 * Reports Management JS
 */

import { showToast, showLoading, formatVND, hasPermission } from '../utils.js';

// State
let currentTab = 'sales';
let salesType = 'daily';
let currentData = null; // Store current report data for export
let summaryData = null; // Store summary for export
const today = new Date();
const sevenDaysAgo = new Date();
sevenDaysAgo.setDate(today.getDate() - 7);

let filters = {
    fromDate: sevenDaysAgo.toISOString().split('T')[0],
    toDate: today.toISOString().split('T')[0],
    year: today.getFullYear()
};

// DOM Elements
const tabs = document.querySelectorAll('.tab-item');
const reportContents = document.querySelectorAll('.report-content');
const fromDateInput = document.getElementById('fromDate');
const toDateInput = document.getElementById('toDate');
const reportYearSelect = document.getElementById('reportYear');
const monthYearFilter = document.getElementById('monthYearFilter');
const btnFilter = document.getElementById('btnFilter');
const btnExport = document.getElementById('btnExport');
const salesTypeSelect = document.getElementById('salesType');

// Initialize
document.addEventListener('DOMContentLoaded', async () => {
    // Check auth
    const token = localStorage.getItem(window.CONFIG?.TOKEN_KEY || 'supermarket_token');
    if (!token) {
        window.top.location.href = '../../index.html';
        return;
    }

    if (!hasPermission('reports.view')) {
        showToast('Bạn không có quyền xem báo cáo', 'error');
        return;
    }

    // Check for tab in URL
    const urlParams = new URLSearchParams(window.location.search);
    const tabParam = urlParams.get('tab');
    if (tabParam && ['sales', 'products', 'categories', 'inventory', 'customers'].includes(tabParam)) {
        currentTab = tabParam;
        
        // Update UI tabs
        tabs.forEach(t => {
            t.classList.toggle('active', t.dataset.report === currentTab);
        });
        
        // Update content visibility
        reportContents.forEach(content => {
            content.classList.toggle('active', content.id === `${currentTab}Report`);
        });
    }

    initInputs();
    initEventListeners();
    updateFilterVisibility(); 
    await loadCurrentReport();
});

function initInputs() {
    if (fromDateInput) fromDateInput.value = filters.fromDate;
    if (toDateInput) toDateInput.value = filters.toDate;

    if (reportYearSelect) {
        const startYear = 2023;
        const currentYear = new Date().getFullYear();
        for (let y = currentYear; y >= startYear; y--) {
            const option = document.createElement('option');
            option.value = y;
            option.textContent = y;
            reportYearSelect.appendChild(option);
        }
        reportYearSelect.value = filters.year;
    }
}

function initEventListeners() {
    tabs.forEach(tab => {
        tab.addEventListener('click', () => {
            tabs.forEach(t => t.classList.remove('active'));
            tab.classList.add('active');
            currentTab = tab.dataset.report;
            reportContents.forEach(content => {
                content.classList.remove('active');
                if (content.id === `${currentTab}Report`) content.classList.add('active');
            });
            updateFilterVisibility();
            loadCurrentReport();
        });
    });

    if (btnFilter) {
        btnFilter.addEventListener('click', () => {
            filters.fromDate = fromDateInput.value;
            filters.toDate = toDateInput.value;
            filters.year = reportYearSelect.value;
            loadCurrentReport();
        });
    }

    if (btnExport) {
        btnExport.addEventListener('click', exportToExcel);
    }

    if (salesTypeSelect) {
        salesTypeSelect.addEventListener('change', (e) => {
            salesType = e.target.value;
            updateFilterVisibility();
            loadCurrentReport();
        });
    }
}

function updateFilterVisibility() {
    const isSalesMonthly = currentTab === 'sales' && salesType === 'monthly';
    const isInventory = currentTab === 'inventory';
    if (monthYearFilter) monthYearFilter.style.display = isSalesMonthly ? 'block' : 'none';
    if (fromDateInput && toDateInput) {
        const showDates = !isSalesMonthly && !isInventory;
        fromDateInput.parentElement.style.display = showDates ? 'block' : 'none';
        toDateInput.parentElement.style.display = showDates ? 'block' : 'none';
    }
}

async function loadCurrentReport() {
    showLoading(true);
    currentData = null;
    try {
        switch (currentTab) {
            case 'sales':
                if (salesType === 'daily') await loadDailySalesReport();
                else await loadMonthlySalesReport();
                break;
            case 'products': await loadTopSellingProducts(); break;
            case 'categories': await loadSalesByCategory(); break;
            case 'inventory': await loadInventorySummary(); break;
            case 'customers': await loadTopCustomers(); break;
        }
    } catch (error) {
        console.error('Error loading report:', error);
        showToast('Không thể tải dữ liệu báo cáo', 'error');
    } finally {
        showLoading(false);
    }
}

async function fetchReport(endpoint, params = {}) {
    const token = localStorage.getItem(window.CONFIG.TOKEN_KEY);
    const queryString = new URLSearchParams(params).toString();
    const url = `${window.CONFIG.API_BASE_URL}/Reports/${endpoint}${queryString ? '?' + queryString : ''}`;
    const res = await fetch(url, { headers: { 'Authorization': `Bearer ${token}` } });
    if (!res.ok) throw new Error('API error');
    return await res.json();
}

/**
 * EXPORT EXCEL LOGIC
 */
function exportToExcel() {
    if (!currentData || (Array.isArray(currentData) && currentData.length === 0)) {
        showToast('Không có dữ liệu để xuất', 'warning');
        return;
    }

    try {
        const user = JSON.parse(localStorage.getItem(window.CONFIG?.USER_KEY || 'supermarket_user') || '{}');
        let reportTitle = "";
        let period = `Thời gian: ${filters.fromDate} đến ${filters.toDate}`;
        
        // 1. Prepare Header Info
        switch(currentTab) {
            case 'sales': 
                reportTitle = salesType === 'daily' ? "BÁO CÁO DOANH THU THEO NGÀY" : "BÁO CÁO DOANH THU THEO THÁNG";
                if (salesType === 'monthly') period = `Năm báo cáo: ${filters.year}`;
                break;
            case 'products': reportTitle = "BÁO CÁO TOP SẢN PHẨM BÁN CHẠY"; break;
            case 'categories': reportTitle = "BÁO CÁO DOANH THU THEO DANH MỤC"; break;
            case 'inventory': reportTitle = "BÁO CÁO CẢNH BÁO TỒN KHO"; period = "Tình trạng tồn kho hiện tại"; break;
            case 'customers': reportTitle = "BÁO CÁO TOP KHÁCH HÀNG CHI TIÊU"; break;
        }

        const excelHeader = [
            ["SIÊU THỊ SUPERMARKET MINI"],
            [reportTitle],
            [period],
            [`Ngày xuất file: ${new Date().toLocaleString('vi-VN')}`],
            [`Người xuất: ${user.fullName || 'Quản trị viên'}`],
            [] // Empty row
        ];

        // 2. Prepare Table Data
        let tableHeaders = [];
        let tableRows = [];
        let columnWidths = [];

        if (currentTab === 'sales') {
            tableHeaders = ["Thời gian", "Số hóa đơn", "Doanh thu", "Chiết khấu", "Giá trị TB/HĐ"];
            tableRows = currentData.map(d => [
                salesType === 'daily' ? new Date(d.date).toLocaleDateString('vi-VN') : `Tháng ${d.month}/${d.year}`,
                d.totalInvoices,
                d.totalSales,
                d.totalDiscount,
                d.averageOrderValue
            ]);
            columnWidths = [{wch: 15}, {wch: 15}, {wch: 20}, {wch: 15}, {wch: 20}];
        } 
        else if (currentTab === 'products') {
            tableHeaders = ["Tên sản phẩm", "Số lượng bán", "Doanh thu", "Giá bán TB"];
            tableRows = currentData.map(p => [p.productName, p.totalQuantity, p.totalRevenue, p.averagePrice]);
            columnWidths = [{wch: 35}, {wch: 15}, {wch: 20}, {wch: 20}];
        }
        else if (currentTab === 'categories') {
            tableHeaders = ["Tên danh mục", "Số mặt hàng", "Số lượng bán", "Tổng doanh thu"];
            tableRows = currentData.map(c => [c.categoryName, c.productCount, c.totalQuantity, c.totalRevenue]);
            columnWidths = [{wch: 25}, {wch: 15}, {wch: 15}, {wch: 20}];
        }
        else if (currentTab === 'inventory') {
            tableHeaders = ["Tên sản phẩm", "Tồn hiện tại", "Định mức tối thiểu", "Trạng thái"];
            tableRows = currentData.map(p => [
                p.productName, 
                p.currentQuantity, 
                p.minQuantity, 
                p.currentQuantity === 0 ? "HẾT HÀNG" : "SẮP HẾT HÀNG"
            ]);
            columnWidths = [{wch: 35}, {wch: 15}, {wch: 20}, {wch: 20}];
        }
        else if (currentTab === 'customers') {
            tableHeaders = ["Tên khách hàng", "Số điện thoại", "Số đơn hàng", "Tổng chi tiêu", "Giá trị TB/HĐ"];
            tableRows = currentData.map(c => [c.customerName, c.phone || '-', c.totalOrders, c.totalSpent, c.averageOrderValue]);
            columnWidths = [{wch: 25}, {wch: 15}, {wch: 15}, {wch: 20}, {wch: 20}];
        }

        // 3. Create Worksheet
        const ws = XLSX.utils.aoa_to_sheet(excelHeader);
        
        // Add table headers starting at row 7 (index 6)
        XLSX.utils.sheet_add_aoa(ws, [tableHeaders], { origin: "A7" });
        
        // Add table data starting at row 8
        XLSX.utils.sheet_add_aoa(ws, tableRows, { origin: "A8" });

        // 4. Add Footer (Totals)
        const lastRowIndex = 8 + tableRows.length;
        if (currentTab === 'sales') {
            const totalSales = tableRows.reduce((sum, row) => sum + row[2], 0);
            const totalInvoices = tableRows.reduce((sum, row) => sum + row[1], 0);
            XLSX.utils.sheet_add_aoa(ws, [["TỔNG CỘNG", totalInvoices, totalSales]], { origin: `A${lastRowIndex}` });
        } else if (currentTab === 'products' || currentTab === 'categories') {
            const totalRevenue = tableRows.reduce((sum, row) => sum + (currentTab === 'products' ? row[2] : row[3]), 0);
            XLSX.utils.sheet_add_aoa(ws, [["TỔNG DOANH THU", "", "", totalRevenue]], { origin: `A${lastRowIndex}` });
        }

        // 5. Formatting
        ws['!cols'] = columnWidths;
        
        // Merge cells for Header
        ws['!merges'] = [
            { s: {r:0, c:0}, e: {r:0, c:4} }, // Company name
            { s: {r:1, c:0}, e: {r:1, c:4} }, // Report title
            { s: {r:2, c:0}, e: {r:2, c:4} }  // Period
        ];

        // 6. Save File
        const wb = XLSX.utils.book_new();
        XLSX.utils.book_append_sheet(wb, ws, "Báo cáo");
        
        const fileName = `${reportTitle.replace(/\s+/g, '_')}_${new Date().toISOString().split('T')[0]}.xlsx`;
        XLSX.writeFile(wb, fileName);
        
        showToast('Xuất báo cáo Excel thành công!', 'success');
    } catch (error) {
        console.error('Export Excel Error:', error);
        showToast('Lỗi khi xuất file Excel', 'error');
    }
}

// --- Report Loaders ---

async function loadDailySalesReport() {
    const data = await fetchReport('sales/daily', { fromDate: filters.fromDate, toDate: filters.toDate });
    if (!data.success) return;
    currentData = data.data;
    summaryData = data.summary;

    document.getElementById('totalSales').textContent = formatVND(data.summary.totalSales);
    document.getElementById('totalInvoices').textContent = data.summary.totalInvoices;
    document.getElementById('totalDiscount').textContent = formatVND(data.summary.totalDiscount);
    document.getElementById('avgOrderValue').textContent = formatVND(data.summary.averageDailySales);

    const tableHead = document.getElementById('salesTableHead');
    const tableBody = document.getElementById('salesTableBody');
    tableHead.innerHTML = `<tr><th>Ngày</th><th class="text-center">Số hóa đơn</th><th class="text-right">Doanh thu</th><th class="text-right">Chiết khấu</th><th class="text-right">Giá trị TB</th></tr>`;
    tableBody.innerHTML = data.data.map(d => `
        <tr>
            <td>${new Date(d.date).toLocaleDateString('vi-VN')}</td>
            <td class="text-center">${d.totalInvoices}</td>
            <td class="text-right font-medium">${formatVND(d.totalSales)}</td>
            <td class="text-right text-muted">${formatVND(d.totalDiscount)}</td>
            <td class="text-right">${formatVND(d.averageOrderValue)}</td>
        </tr>
    `).reverse().join('');
}

async function loadMonthlySalesReport() {
    const data = await fetchReport('sales/monthly', { year: filters.year });
    if (!data.success) return;
    currentData = data.data;
    summaryData = data.summary;

    document.getElementById('totalSales').textContent = formatVND(data.summary.totalSales);
    document.getElementById('totalInvoices').textContent = data.summary.totalInvoices;
    document.getElementById('totalDiscount').textContent = formatVND(data.summary.totalDiscount);
    document.getElementById('avgOrderValue').textContent = data.summary.bestMonth || '-';
    document.querySelector('#avgOrderValue').previousElementSibling.textContent = 'Tháng cao nhất';

    const tableHead = document.getElementById('salesTableHead');
    const tableBody = document.getElementById('salesTableBody');
    tableHead.innerHTML = `<tr><th>Tháng</th><th class="text-center">Số hóa đơn</th><th class="text-right">Doanh thu</th><th class="text-right">Chiết khấu</th><th class="text-right">Giá trị TB/HĐ</th></tr>`;
    tableBody.innerHTML = data.data.map(m => `
        <tr>
            <td>Tháng ${m.month}/${m.year}</td>
            <td class="text-center">${m.totalInvoices}</td>
            <td class="text-right font-medium">${formatVND(m.totalSales)}</td>
            <td class="text-right text-muted">${formatVND(m.totalDiscount)}</td>
            <td class="text-right">${formatVND(m.averageOrderValue)}</td>
        </tr>
    `).join('');
}

async function loadTopSellingProducts() {
    const data = await fetchReport('products/top-selling', { fromDate: filters.fromDate, toDate: filters.toDate });
    if (!data.success) return;
    currentData = data.data;
    const tableBody = document.getElementById('productsTableBody');
    tableBody.innerHTML = data.data.map(p => `
        <tr>
            <td class="font-medium">${p.productName}</td>
            <td class="text-center"><span class="badge badge-success">${p.totalQuantity}</span></td>
            <td class="text-right font-bold text-primary">${formatVND(p.totalRevenue)}</td>
            <td class="text-right">${formatVND(p.averagePrice)}</td>
        </tr>
    `).join('');
}

async function loadSalesByCategory() {
    const data = await fetchReport('sales/by-category', { fromDate: filters.fromDate, toDate: filters.toDate });
    if (!data.success) return;
    currentData = data.data;
    const tableBody = document.getElementById('categoriesTableBody');
    tableBody.innerHTML = data.data.map(c => `
        <tr>
            <td class="font-medium">${c.categoryName}</td>
            <td class="text-center">${c.productCount}</td>
            <td class="text-center">${c.totalQuantity}</td>
            <td class="text-right font-bold text-primary">${formatVND(c.totalRevenue)}</td>
        </tr>
    `).join('');
}

async function loadInventorySummary() {
    const data = await fetchReport('inventory/summary');
    if (!data.success) return;
    currentData = data.lowStockProducts;
    document.getElementById('invTotalProducts').textContent = data.summary.totalProducts;
    document.getElementById('invTotalValue').textContent = formatVND(data.summary.totalInventoryValue);
    document.getElementById('invLowStockCount').textContent = data.summary.lowStockCount;
    document.getElementById('invOutOfStockCount').textContent = data.summary.outOfStockCount;

    const tableBody = document.getElementById('lowStockTableBody');
    if (data.lowStockProducts.length === 0) {
        tableBody.innerHTML = '<tr><td colspan="4" class="text-center">Không có sản phẩm nào sắp hết hàng</td></tr>';
        return;
    }
    tableBody.innerHTML = data.lowStockProducts.map(p => `
        <tr>
            <td class="font-medium">${p.productName}</td>
            <td class="text-center font-bold text-danger">${p.currentQuantity}</td>
            <td class="text-center text-muted">${p.minQuantity}</td>
            <td class="text-center"><span class="badge-low-stock">${p.currentQuantity === 0 ? 'Hết hàng' : 'Sắp hết'}</span></td>
        </tr>
    `).join('');
}

async function loadTopCustomers() {
    const data = await fetchReport('customers/top', { fromDate: filters.fromDate, toDate: filters.toDate });
    if (!data.success) return;
    currentData = data.data;
    const tableBody = document.getElementById('customersTableBody');
    tableBody.innerHTML = data.data.map(c => `
        <tr>
            <td class="font-medium">${c.customerName}</td>
            <td><code>${c.phone || '-'}</code></td>
            <td class="text-center">${c.totalOrders}</td>
            <td class="text-right font-bold text-primary">${formatVND(c.totalSpent)}</td>
            <td class="text-right">${formatVND(c.averageOrderValue)}</td>
        </tr>
    `).join('');
}
