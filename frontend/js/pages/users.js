/**
 * Users Management JS
 */

import { showToast, showLoading, formatDate, confirmDialog, debounce, hasPermission, hasRole } from '../utils.js';

// State
let users = [];
let roles = [];
let filters = {
    keyword: '',
    role: '',
    isActive: 'all'
};

// Permissions
const canCreate = hasPermission('users.create');
const canEdit = hasPermission('users.edit');
const canDelete = hasPermission('users.delete');
const isAdmin = hasRole('Admin');

// DOM Elements
const userTableBody = document.getElementById('userTableBody');
const userModal = document.getElementById('userModal');
const userForm = document.getElementById('userForm');
const modalTitle = document.getElementById('modalTitle');
const filterRole = document.getElementById('filterRole');
const filterStatus = document.getElementById('filterStatus');
const searchKeyword = document.getElementById('searchKeyword');
const passwordField = document.getElementById('passwordField');

// Initialize
document.addEventListener('DOMContentLoaded', async () => {
    // Check auth
    const token = localStorage.getItem(window.CONFIG?.TOKEN_KEY || 'supermarket_token');
    if (!token) {
        window.top.location.href = '../../index.html';
        return;
    }

    if (!hasPermission('users.view')) {
        showToast('Bạn không có quyền xem danh sách người dùng', 'error');
        return;
    }

    // Hide add button if no permission
    const btnAddUser = document.getElementById('btnAddUser');
    if (btnAddUser && !canCreate) btnAddUser.style.display = 'none';

    await loadRoles();
    await loadUsers();
    initEventListeners();
});

// Load Roles
async function loadRoles() {
    try {
        const res = await fetch(`${window.CONFIG.API_BASE_URL}/Users/roles`, {
            headers: {
                'Authorization': `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`
            }
        });
        roles = await res.json();
        
        // Render role options
        const options = roles.map(r => `<option value="${r.name}">${r.name}</option>`).join('');
        if (filterRole) filterRole.innerHTML += options;
        
        const roleSelect = document.getElementById('role');
        if (roleSelect) {
            roleSelect.innerHTML = `<option value="">-- Chọn vai trò --</option>` + options;
        }
    } catch (e) {
        console.error('Error loading roles:', e);
    }
}

// Load Users
async function loadUsers() {
    showLoading(true);
    try {
        const res = await fetch(`${window.CONFIG.API_BASE_URL}/Users`, {
            headers: {
                'Authorization': `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`
            }
        });
        
        if (res.ok) {
            users = await res.json();
            renderUsers();
        } else {
            showToast('Không thể tải danh sách người dùng', 'error');
        }
    } catch (e) {
        console.error('Error loading users:', e);
        showToast('Lỗi kết nối server', 'error');
    } finally {
        showLoading(false);
    }
}

// Render Users
function renderUsers() {
    let filtered = users;

    // Apply filters
    if (filters.keyword) {
        const kw = filters.keyword.toLowerCase();
        filtered = filtered.filter(u => 
            (u.fullName && u.fullName.toLowerCase().includes(kw)) || 
            (u.username && u.username.toLowerCase().includes(kw)) ||
            (u.phone && u.phone.includes(kw))
        );
    }

    if (filters.role) {
        filtered = filtered.filter(u => u.role === filters.role);
    }

    if (filters.isActive !== 'all') {
        const isActive = filters.isActive === 'true';
        filtered = filtered.filter(u => u.isActive === isActive);
    }

    if (filtered.length === 0) {
        userTableBody.innerHTML = `
            <tr>
                <td colspan="7" class="text-center" style="padding: 40px;">
                    <i class="fas fa-users-slash" style="font-size: 48px; color: #d1d5db; margin-bottom: 16px; display: block;"></i>
                    Không tìm thấy người dùng nào
                </td>
            </tr>
        `;
        return;
    }

    userTableBody.innerHTML = filtered.map(u => `
        <tr>
            <td class="font-medium">${u.fullName}</td>
            <td><code>${u.username}</code></td>
            <td><span class="badge badge-secondary">${u.role}</span></td>
            <td>${u.phone || '-'}</td>
            <td class="text-center">
                <span class="${u.isActive ? 'status-active' : 'status-inactive'}">
                    ${u.isActive ? 'Đang hoạt động' : 'Đã khóa'}
                </span>
            </td>
            <td class="text-sm text-muted">${formatDate(u.lastLogin, true)}</td>
            <td class="text-center">
                <div class="actions">
                    ${canEdit ? `
                        <button class="btn-edit" onclick="editUser(${u.id})" title="Chỉnh sửa">
                            <i class="fas fa-edit"></i>
                        </button>
                    ` : ''}
                    ${canDelete && isAdmin ? `
                        <button class="btn-delete" onclick="deleteUser(${u.id})" title="Xóa">
                            <i class="fas fa-trash"></i>
                        </button>
                    ` : ''}
                </div>
            </td>
        </tr>
    `).join('');
}

// Event Listeners
function initEventListeners() {
    // Add button
    const btnAddUser = document.getElementById('btnAddUser');
    if (btnAddUser) {
        btnAddUser.addEventListener('click', () => {
            openModal('add');
        });
    }

    // Close modal
    const btnCloseModal = document.getElementById('btnCloseModal');
    if (btnCloseModal) btnCloseModal.addEventListener('click', closeModal);
    
    const btnCancelModal = document.getElementById('btnCancelModal');
    if (btnCancelModal) btnCancelModal.addEventListener('click', closeModal);

    // Form submit
    if (userForm) userForm.addEventListener('submit', handleFormSubmit);

    // Filter events
    if (searchKeyword) {
        searchKeyword.addEventListener('input', debounce((e) => {
            filters.keyword = e.target.value;
            renderUsers();
        }, 300));
    }

    if (filterRole) {
        filterRole.addEventListener('change', (e) => {
            filters.role = e.target.value;
            renderUsers();
        });
    }

    if (filterStatus) {
        filterStatus.addEventListener('change', (e) => {
            filters.isActive = e.target.value;
            renderUsers();
        });
    }

    const btnResetFilter = document.getElementById('btnResetFilter');
    if (btnResetFilter) {
        btnResetFilter.addEventListener('click', () => {
            if (searchKeyword) searchKeyword.value = '';
            if (filterRole) filterRole.value = '';
            if (filterStatus) filterStatus.value = 'all';
            filters = { keyword: '', role: '', isActive: 'all' };
            renderUsers();
        });
    }
}

// Modal Functions
function openModal(mode, data = null) {
    if (userForm) userForm.reset();
    const userIdInput = document.getElementById('userId');
    if (userIdInput) userIdInput.value = '';
    
    const usernameInput = document.getElementById('username');
    const passwordInput = document.getElementById('password');
    const roleSelect = document.getElementById('role');
    const isActiveInput = document.getElementById('isActive');

    if (mode === 'add') {
        if (modalTitle) modalTitle.textContent = 'Thêm người dùng mới';
        if (passwordField) passwordField.style.display = 'block';
        if (passwordInput) passwordInput.required = true;
        if (usernameInput) usernameInput.disabled = false;
        if (isActiveInput) isActiveInput.checked = true;
        if (roleSelect) roleSelect.disabled = false;
    } else {
        if (modalTitle) modalTitle.textContent = 'Chỉnh sửa người dùng';
        if (userIdInput) userIdInput.value = data.id;
        
        const fullNameInput = document.getElementById('fullName');
        if (fullNameInput) fullNameInput.value = data.fullName;
        
        if (usernameInput) {
            usernameInput.value = data.username;
            usernameInput.disabled = true; // Username cannot be changed
        }
        
        if (passwordField) passwordField.style.display = 'none'; // No password change here
        if (passwordInput) passwordInput.required = false;
        
        if (roleSelect) {
            roleSelect.value = data.role;
            // Only admin can change roles
            roleSelect.disabled = !isAdmin;
        }
        
        const phoneInput = document.getElementById('phone');
        if (phoneInput) phoneInput.value = data.phone || '';
        
        if (isActiveInput) isActiveInput.checked = data.isActive;
    }
    
    if (userModal) userModal.classList.add('show');
}

function closeModal() {
    if (userModal) userModal.classList.remove('show');
}

// API Functions
async function handleFormSubmit(e) {
    e.preventDefault();
    
    const id = document.getElementById('userId').value;
    const isEdit = !!id;
    
    const userData = {
        fullName: document.getElementById('fullName').value,
        phone: document.getElementById('phone').value,
        isActive: document.getElementById('isActive').checked
    };

    if (isEdit) {
        if (isAdmin) {
            userData.role = document.getElementById('role').value;
        }
    } else {
        userData.username = document.getElementById('username').value;
        userData.password = document.getElementById('password').value;
        userData.role = document.getElementById('role').value;
    }

    try {
        showLoading(true, 'Đang lưu thông tin...');
        const url = isEdit 
            ? `${window.CONFIG.API_BASE_URL}/Users/${id}` 
            : `${window.CONFIG.API_BASE_URL}/Users`;
            
        const method = isEdit ? 'PUT' : 'POST';
        
        const res = await fetch(url, {
            method: method,
            headers: {
                'Content-Type': 'application/json',
                'Authorization': `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`
            },
            body: JSON.stringify(userData)
        });

        const data = await res.json();
        if (data.success || res.ok) {
            showToast(isEdit ? 'Đã cập nhật người dùng' : 'Đã thêm người dùng mới', 'success');
            closeModal();
            await loadUsers();
        } else {
            showToast(data.message || 'Lỗi khi lưu người dùng', 'error');
        }
    } catch (e) {
        console.error('Error saving user:', e);
        showToast('Lỗi kết nối server', 'error');
    } finally {
        showLoading(false);
    }
}

// Expose functions for inline onclick handlers
window.editUser = async (id) => {
    try {
        showLoading(true);
        const res = await fetch(`${window.CONFIG.API_BASE_URL}/Users/${id}`, {
            headers: {
                'Authorization': `Bearer ${localStorage.getItem(window.CONFIG.TOKEN_KEY)}`
            }
        });
        const data = await res.json();
        if (data) {
            openModal('edit', data);
        }
    } catch (e) {
        showToast('Không thể tải thông tin người dùng', 'error');
    } finally {
        showLoading(false);
    }
};

window.deleteUser = (id) => {
    confirmDialog('Bạn có chắc chắn muốn xóa người dùng này?', async () => {
        try {
            showLoading(true, 'Đang xóa...');
            const token = localStorage.getItem(window.CONFIG.TOKEN_KEY);
            const res = await fetch(`${window.CONFIG.API_BASE_URL}/Users/${id}`, {
                method: 'DELETE',
                headers: {
                    'Authorization': `Bearer ${token}`
                }
            });
            
            let data = {};
            try {
                data = await res.json();
            } catch (e) {
                // Response might be empty but ok
            }

            if (res.ok || data.success) {
                showToast('Đã xóa người dùng', 'success');
                await loadUsers();
            } else {
                showToast(data.message || 'Không thể xóa người dùng', 'error');
            }
        } catch (e) {
            console.error('Error deleting user:', e);
            showToast('Lỗi kết nối server', 'error');
        } finally {
            showLoading(false);
        }
    });
};
