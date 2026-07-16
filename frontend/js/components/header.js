/**
 * Header Component
 * Phase 1: Foundation
 */

import { CONFIG } from '../core/config.js';
import { logout, getCurrentUser } from '../core/auth.js';
import { formatDate } from '../utils.js';

/**
 * Render header
 */
function renderHeader() {
    const header = document.querySelector('.app-header');
    if (!header) return;

    const user = getCurrentUser();
    
    header.innerHTML = `
        <div class="header-left">
            <button class="sidebar-toggle" id="sidebarToggle">
                <i class="fas fa-bars"></i>
            </button>
            <h1 class="page-title">${document.title || CONFIG.APP_NAME}</h1>
        </div>
        
        <div class="header-right">
            <!-- Notifications -->
            <div class="header-icon" id="notificationBtn">
                <i class="fas fa-bell"></i>
                <span class="badge" id="notificationCount" style="display: none;">0</span>
            </div>
            
            <!-- User Menu -->
            <div class="user-menu" id="userMenu">
                <div class="user-info" onclick="toggleUserMenu(event)">
                    <div class="user-avatar">
                        <i class="fas fa-user-circle"></i>
                    </div>
                    <div class="user-details">
                        <span class="user-name">${user?.fullName || 'User'}</span>
                        <span class="user-role">${user?.role || ''}</span>
                    </div>
                    <i class="fas fa-chevron-down"></i>
                </div>
                
                <div class="dropdown-menu" id="userDropdown">
                    <a href="./pages/users/profile.html" class="dropdown-item">
                        <i class="fas fa-user"></i>
                        <span>Hồ sơ</span>
                    </a>
                    <a href="./pages/users/change-password.html" class="dropdown-item">
                        <i class="fas fa-lock"></i>
                        <span>Đổi mật khẩu</span>
                    </a>
                    <div class="dropdown-divider"></div>
                    <a href="#" class="dropdown-item text-danger" onclick="handleLogout(event)">
                        <i class="fas fa-sign-out-alt"></i>
                        <span>Đăng xuất</span>
                    </a>
                </div>
            </div>
        </div>
    `;

    // Add event listeners
    setupHeaderEvents();
}

/**
 * Setup header events
 */
function setupHeaderEvents() {
    // Sidebar toggle
    const toggleBtn = document.getElementById('sidebarToggle');
    if (toggleBtn) {
        toggleBtn.addEventListener('click', () => {
            document.body.classList.toggle('sidebar-open');
        });
    }

    // Close dropdown when clicking outside
    document.addEventListener('click', (e) => {
        const userMenu = document.getElementById('userMenu');
        const dropdown = document.getElementById('userDropdown');
        
        if (userMenu && dropdown && !userMenu.contains(e.target)) {
            dropdown.classList.remove('show');
        }
    });
}

/**
 * Toggle user dropdown menu
 */
function toggleUserMenu(event) {
    event.stopPropagation();
    const dropdown = document.getElementById('userDropdown');
    if (dropdown) {
        dropdown.classList.toggle('show');
    }
}

/**
 * Handle logout
 */
async function handleLogout(event) {
    event.preventDefault();
    
    if (confirm('Bạn có chắc muốn đăng xuất?')) {
        await logout();
    }
}

/**
 * Update notification count
 */
function updateNotificationCount(count) {
    const badge = document.getElementById('notificationCount');
    if (badge) {
        badge.textContent = count;
        badge.style.display = count > 0 ? 'flex' : 'none';
    }
}

/**
 * Set page title
 */
function setPageTitle(title) {
    const titleEl = document.querySelector('.page-title');
    if (titleEl) {
        titleEl.textContent = title;
    }
    document.title = `${title} - ${CONFIG.APP_NAME}`;
}

/**
 * Initialize header
 */
function initHeader() {
    renderHeader();
}

// Export
export { renderHeader, initHeader, toggleUserMenu, handleLogout, updateNotificationCount, setPageTitle };

// Make available globally
window.Header = {
    render: renderHeader,
    init: initHeader,
    toggleUserMenu,
    handleLogout,
    updateNotificationCount,
    setPageTitle
};
