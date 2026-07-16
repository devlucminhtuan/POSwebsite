/**
 * Suppliers Management JS
 * Phase 1: Foundation
 */

import { showToast, showLoading, confirmDialog, debounce, hasPermission } from '../utils.js';

// State
let suppliers = [];
let pagination = {
    page: 1,
    pageSize: 10,
    totalCount: 0,
    totalPages: 0
};
let filters = {
    keyword: '',
    isActive: 'true'
};

// DOM Elements
const getElements = () => ({
    tableBody: document.getElementById('supplierTableBody'),
    modal: document.getElementById('supplierModal'),
    form: document.getElementById('supplierForm'),
    modalTitle: document.getElementById('modalTitle'),
    btnAdd: document.getElementById('btnAddSupplier'),
    statusGroup: document.getElementById('statusGroup'),
    currentCount: document.getElementById('currentCount'),
    totalCount: document.getElementById('totalCount'),
    pagination: document.getElementById('pagination')
});

// Initialize
document.addEventListener('DOMContentLoaded', async () => {
    const token = localStorage.getItem(window.CONFIG?.TOKEN_KEY || 'supermarket_token');
    if (!token) {
        window.top.location.href = '../../index.html';
        return;
    }

    // Permission check for Add button
    const elements = getElements();
    if (elements.btnAdd && hasPermission('suppliers.create')) {
        elements.btnAdd.style.display = 'block';
    }

    await loadSuppliers();
    initEventListeners();
});

// Load Suppliers
async function loadSuppliers() {
    showLoading(true);
    try {
        const queryParams = new URLSearchParams({
            page: pagination.page,
            pageSize: pagination.pageSize,
            keyword: filters.keyword
        });

        const res = await fetch(`${window.CONFIG.API_BASE_URL}/suppliers?${queryParams.toString()}`, {
            headers: {
                'Authorization': `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`
            }
        });

        if (res.status === 401) {
            window.top.location.href = '../../index.html';
            return;
        }

        const response = await res.json();
        
        if (response.success) {
            suppliers = response.data || [];
            pagination.totalCount = response.totalCount || 0;
            pagination.totalPages = response.totalPages || 0;
            
            // Client-side filtering for IsActive
            if (filters.isActive !== 'all') {
                const activeFlag = filters.isActive === 'true';
                suppliers = suppliers.filter(s => s.isActive === activeFlag);
            }

            renderSuppliers();
            renderPagination();
        }
    } catch (e) {
        console.error('Error loading suppliers:', e);
        showToast('Không thể tải danh sách nhà cung cấp', 'error');
    } finally {
        showLoading(false);
    }
}

// Render Suppliers
function renderSuppliers() {
    const { tableBody, currentCount, totalCount } = getElements();
    if (!tableBody) return;

    if (suppliers.length === 0) {
        tableBody.innerHTML = `
            <tr>
                <td colspan="7" class="text-center py-20 text-gray-500">
                    <div class="flex flex-col items-center">
                        <i class="fas fa-box-open text-4xl mb-4 opacity-20"></i>
                        <p>Không tìm thấy nhà cung cấp nào phù hợp</p>
                    </div>
                </td>
            </tr>
        `;
        if (currentCount) currentCount.textContent = '0';
        if (totalCount) totalCount.textContent = pagination.totalCount.toString();
        return;
    }

    const canEdit = hasPermission('suppliers.update');
    const canDelete = hasPermission('suppliers.delete');

    tableBody.innerHTML = suppliers.map(s => `
        <tr>
            <td class="font-bold text-gray-500">#${s.id}</td>
            <td><div class="font-bold text-gray-900">${s.name}</div></td>
            <td>
                ${s.phone ? `<a href="tel:${s.phone}" class="phone-link"><i class="fas fa-phone-alt"></i><span>${s.phone}</span></a>` : '<span class="text-gray-400">---</span>'}
            </td>
            <td>
                ${s.email ? `<div class="email-text"><i class="far fa-envelope"></i><span>${s.email}</span></div>` : '<span class="text-gray-400">---</span>'}
            </td>
            <td><div class="text-sm text-gray-600 max-w-xs truncate" title="${s.address || ''}">${s.address || '<span class="text-gray-400">Chưa cập nhật</span>'}</div></td>
            <td class="text-center">
                <span class="${s.isActive ? 'badge-active' : 'badge-inactive'}">
                    <i class="fas ${s.isActive ? 'fa-check-circle' : 'fa-times-circle'} mr-1"></i>${s.isActive ? 'Hoạt động' : 'Ngừng'}
                </span>
            </td>
            <td class="text-center">
                <div class="flex justify-center gap-2">
                    ${canEdit ? `<button type="button" class="btn-icon btn-edit" data-id="${s.id}"><i class="fas fa-pen-nib"></i></button>` : ''}
                    ${canDelete ? `<button type="button" class="btn-icon btn-delete" data-id="${s.id}"><i class="fas fa-trash-alt"></i></button>` : ''}
                </div>
            </td>
        </tr>
    `).join('');

    if (currentCount) currentCount.textContent = suppliers.length.toString();
    if (totalCount) totalCount.textContent = pagination.totalCount.toString();
}

// Render Pagination
function renderPagination() {
    const { pagination: container } = getElements();
    if (!container) return;
    
    let html = '';
    const { page, totalPages } = pagination;

    if (totalPages <= 1) {
        container.innerHTML = '';
        return;
    }

    html += `<button type="button" class="btn-page" data-page="${page - 1}" ${page === 1 ? 'disabled' : ''}><i class="fas fa-chevron-left"></i></button>`;
    for (let i = 1; i <= totalPages; i++) {
        if (i === 1 || i === totalPages || (i >= page - 1 && i <= page + 1)) {
            html += `<button type="button" class="btn-page ${i === page ? 'btn-primary' : ''}" data-page="${i}">${i}</button>`;
        } else if (i === page - 2 || i === page + 2) {
            html += `<span class="px-2">...</span>`;
        }
    }
    html += `<button type="button" class="btn-page" data-page="${page + 1}" ${page === totalPages ? 'disabled' : ''}><i class="fas fa-chevron-right"></i></button>`;

    container.innerHTML = html;
    container.querySelectorAll('button[data-page]').forEach(btn => {
        btn.onclick = () => {
            const p = parseInt(btn.dataset.page);
            if (p >= 1 && p <= totalPages && p !== page) {
                pagination.page = p;
                loadSuppliers();
            }
        };
    });
}

// Event Listeners
function initEventListeners() {
    const { btnAdd, form, tableBody } = getElements();
    const searchInput = document.getElementById('searchKeyword');
    const statusFilter = document.getElementById('filterStatus');

    if (btnAdd) btnAdd.onclick = () => openModal();

    document.getElementById('btnSearch')?.addEventListener('click', () => {
        filters.keyword = searchInput.value;
        filters.isActive = statusFilter.value;
        pagination.page = 1;
        loadSuppliers();
    });

    document.getElementById('btnReset')?.addEventListener('click', () => {
        searchInput.value = '';
        statusFilter.value = 'true';
        filters.keyword = '';
        filters.isActive = 'true';
        pagination.page = 1;
        loadSuppliers();
    });

    searchInput?.addEventListener('keyup', debounce(() => {
        filters.keyword = searchInput.value;
        pagination.page = 1;
        loadSuppliers();
    }, 500));

    form?.addEventListener('submit', async (e) => {
        e.preventDefault();
        await saveSupplier();
    });

    document.querySelectorAll('.modal-close').forEach(btn => {
        btn.onclick = () => closeModal();
    });

    window.onclick = (e) => {
        const { modal } = getElements();
        if (e.target === modal) closeModal();
    };

    if (tableBody) {
        tableBody.onclick = (e) => {
            const btnEdit = e.target.closest('.btn-edit');
            const btnDelete = e.target.closest('.btn-delete');
            if (btnEdit) editSupplier(btnEdit.dataset.id);
            if (btnDelete) deleteSupplier(btnDelete.dataset.id);
        };
    }
}

// Save Supplier
async function saveSupplier() {
    const id = document.getElementById('supplierId').value;
    const data = {
        name: document.getElementById('name').value,
        phone: document.getElementById('phone').value,
        email: document.getElementById('email').value,
        address: document.getElementById('address').value,
        isActive: document.getElementById('isActive').checked
    };

    showLoading(true);
    try {
        const url = id ? `${window.CONFIG.API_BASE_URL}/suppliers/${id}` : `${window.CONFIG.API_BASE_URL}/suppliers`;
        const res = await fetch(url, {
            method: id ? 'PUT' : 'POST',
            headers: {
                'Content-Type': 'application/json',
                'Authorization': `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`
            },
            body: JSON.stringify(data)
        });

        const response = await res.json();
        if (response.success) {
            showToast(id ? 'Cập nhật thành công' : 'Thêm nhà cung cấp thành công', 'success');
            closeModal();
            loadSuppliers();
        } else {
            showToast(response.message || 'Lỗi khi lưu thông tin', 'error');
        }
    } catch (e) {
        console.error('Error saving supplier:', e);
        showToast('Lỗi kết nối máy chủ', 'error');
    } finally {
        showLoading(false);
    }
}

// Edit Supplier
async function editSupplier(id) {
    showLoading(true);
    try {
        const res = await fetch(`${window.CONFIG.API_BASE_URL}/suppliers/${id}`, {
            headers: { 'Authorization': `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}` }
        });
        const response = await res.json();
        
        if (response.success) {
            const s = response.data;
            const { modalTitle, statusGroup } = getElements();
            
            document.getElementById('supplierId').value = s.id;
            document.getElementById('name').value = s.name;
            document.getElementById('phone').value = s.phone || '';
            document.getElementById('email').value = s.email || '';
            document.getElementById('address').value = s.address || '';
            document.getElementById('isActive').checked = s.isActive;
            
            if (modalTitle) modalTitle.textContent = 'Chỉnh sửa nhà cung cấp';
            if (statusGroup) statusGroup.style.display = 'block';
            
            openModal(true);
        }
    } catch (e) {
        console.error('Error fetching supplier detail:', e);
        showToast('Không thể lấy thông tin chi tiết', 'error');
    } finally {
        showLoading(false);
    }
}

// Delete Supplier
async function deleteSupplier(id) {
    confirmDialog(
        'Bạn có chắc chắn muốn xóa nhà cung cấp này? Thao tác này không thể hoàn tác.',
        async () => {
            showLoading(true);
            try {
                const res = await fetch(`${window.CONFIG.API_BASE_URL}/suppliers/${id}`, {
                    method: 'DELETE',
                    headers: { 'Authorization': `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}` }
                });
                const response = await res.json();
                if (response.success) {
                    showToast('Xóa nhà cung cấp thành công', 'success');
                    loadSuppliers();
                } else {
                    showToast(response.message || 'Lỗi khi xóa nhà cung cấp', 'error');
                }
            } catch (e) {
                console.error('Error deleting supplier:', e);
                showToast('Lỗi kết nối máy chủ', 'error');
            } finally {
                showLoading(false);
            }
        }
    );
}

// Modal Helpers
function openModal(isEdit = false) {
    const { modal, form, modalTitle, statusGroup } = getElements();
    if (!isEdit && form) {
        form.reset();
        document.getElementById('supplierId').value = '';
        if (modalTitle) modalTitle.textContent = 'Thêm nhà cung cấp mới';
        if (statusGroup) statusGroup.style.display = 'none';
        document.getElementById('isActive').checked = true;
    }
    if (modal) modal.classList.add('show');
}

function closeModal() {
    const { modal } = getElements();
    if (modal) modal.classList.remove('show');
}
