/**
 * Utility Functions
 * Phase 1: Foundation
 */

/**
 * Show toast notification
 * @param {string} message - Message to display
 * @param {string} type - Type: 'success', 'error', 'warning', 'info'
 * @param {number} duration - Duration in milliseconds
 */
function showToast(message, type = 'info', duration = 3000) {
    // Remove existing toasts
    const existingToast = document.querySelector('.toast-notification');
    if (existingToast) {
        existingToast.remove();
    }

    // Create toast element
    const toast = document.createElement('div');
    toast.className = `toast-notification toast-${type}`;
    
    // Icons for different types
    const icons = {
        success: '<i class="fas fa-check-circle"></i>',
        error: '<i class="fas fa-times-circle"></i>',
        warning: '<i class="fas fa-exclamation-triangle"></i>',
        info: '<i class="fas fa-info-circle"></i>'
    };

    toast.innerHTML = `
        <div class="toast-content">
            ${icons[type] || icons.info}
            <span class="toast-message">${message}</span>
        </div>
        <button class="toast-close" onclick="this.parentElement.remove()">
            <i class="fas fa-times"></i>
        </button>
    `;

    // Add styles
    toast.style.cssText = `
        position: fixed;
        top: 20px;
        right: 20px;
        padding: 16px 20px;
        background: white;
        border-radius: 8px;
        box-shadow: 0 4px 12px rgba(0,0,0,0.15);
        display: flex;
        align-items: center;
        gap: 12px;
        z-index: 9999;
        min-width: 300px;
        animation: slideIn 0.3s ease;
        border-left: 4px solid;
    `;

    // Color based on type
    const colors = {
        success: '#10b981',
        error: '#ef4444',
        warning: '#f59e0b',
        info: '#3b82f6'
    };
    toast.style.borderLeftColor = colors[type] || colors.info;

    // Add animation styles
    if (!document.querySelector('#toast-styles')) {
        const style = document.createElement('style');
        style.id = 'toast-styles';
        style.textContent = `
            @keyframes slideIn {
                from { transform: translateX(100%); opacity: 0; }
                to { transform: translateX(0); opacity: 1; }
            }
            @keyframes slideOut {
                from { transform: translateX(0); opacity: 1; }
                to { transform: translateX(100%); opacity: 0; }
            }
            .toast-content {
                display: flex;
                align-items: center;
                gap: 10px;
                flex: 1;
            }
            .toast-content i {
                font-size: 20px;
                color: ${colors[type] || colors.info};
            }
            .toast-message {
                font-size: 14px;
                color: #374151;
            }
            .toast-close {
                background: none;
                border: none;
                cursor: pointer;
                color: #9ca3af;
                padding: 4px;
            }
            .toast-close:hover {
                color: #6b7280;
            }
        `;
        document.head.appendChild(style);
    }

    document.body.appendChild(toast);

    // Auto remove
    setTimeout(() => {
        toast.style.animation = 'slideOut 0.3s ease forwards';
        setTimeout(() => toast.remove(), 300);
    }, duration);
}

/**
 * Show/hide loading overlay
 * @param {boolean} show - Show or hide
 * @param {string} message - Loading message
 */
function showLoading(show = true, message = 'Đang tải...') {
    let loader = document.querySelector('.loading-overlay');

    if (show) {
        if (!loader) {
            loader = document.createElement('div');
            loader.className = 'loading-overlay';
            loader.innerHTML = `
                <div class="loading-spinner">
                    <div class="spinner"></div>
                    <p class="loading-message">${message}</p>
                </div>
            `;
            loader.style.cssText = `
                position: fixed;
                top: 0;
                left: 0;
                width: 100%;
                height: 100%;
                background: rgba(255,255,255,0.8);
                display: flex;
                align-items: center;
                justify-content: center;
                z-index: 9998;
            `;
            
            // Add spinner styles
            const style = document.createElement('style');
            style.textContent = `
                .spinner {
                    width: 50px;
                    height: 50px;
                    border: 4px solid #e5e7eb;
                    border-top-color: #3b82f6;
                    border-radius: 50%;
                    animation: spin 1s linear infinite;
                }
                @keyframes spin {
                    to { transform: rotate(360deg); }
                }
                .loading-spinner {
                    text-align: center;
                }
                .loading-message {
                    margin-top: 16px;
                    color: #6b7280;
                    font-size: 14px;
                }
            `;
            loader.appendChild(style);
            document.body.appendChild(loader);
        }
    } else {
        if (loader) {
            loader.remove();
        }
    }
}

/**
 * Format number as VND currency
 * @param {number} amount - Amount to format
 * @returns {string} Formatted string
 */
function formatVND(amount) {
    if (amount === null || amount === undefined || isNaN(amount)) {
        return '0 ₫';
    }
    return new Intl.NumberFormat('vi-VN', {
        style: 'currency',
        currency: 'VND',
        minimumFractionDigits: 0,
        maximumFractionDigits: 0
    }).format(amount);
}

/**
 * Format date string
 * @param {string|Date} dateString - Date to format
 * @param {boolean} includeTime - Include time
 * @returns {string} Formatted date
 */
function formatDate(dateString, includeTime = false) {
    if (!dateString) return '-';
    
    const date = new Date(dateString);
    if (isNaN(date.getTime())) return '-';
    
    const options = {
        day: '2-digit',
        month: '2-digit',
        year: 'numeric'
    };
    
    if (includeTime) {
        options.hour = '2-digit';
        options.minute = '2-digit';
    }
    
    return date.toLocaleDateString('vi-VN', options);
}

/**
 * Show confirmation dialog
 * @param {string} message - Message to display
 * @param {Function} onConfirm - Callback when confirmed
 * @param {Function} onCancel - Callback when cancelled
 */
function confirmDialog(message, onConfirm, onCancel = null) {
    // Remove existing modal
    const existingModal = document.querySelector('.confirm-modal');
    if (existingModal) {
        existingModal.remove();
    }

    const modal = document.createElement('div');
    modal.className = 'confirm-modal';
    modal.innerHTML = `
        <div class="confirm-overlay"></div>
        <div class="confirm-content">
            <div class="confirm-icon">
                <i class="fas fa-question-circle"></i>
            </div>
            <p class="confirm-message">${message}</p>
            <div class="confirm-buttons">
                <button class="btn btn-secondary" data-action="cancel">Hủy</button>
                <button class="btn btn-danger" data-action="confirm">Xác nhận</button>
            </div>
        </div>
    `;

    modal.style.cssText = `
        position: fixed;
        top: 0;
        left: 0;
        width: 100%;
        height: 100%;
        z-index: 10000;
        display: flex;
        align-items: center;
        justify-content: center;
    `;

    const styles = document.createElement('style');
    styles.textContent = `
        .confirm-overlay {
            position: absolute;
            top: 0;
            left: 0;
            width: 100%;
            height: 100%;
            background: rgba(0,0,0,0.5);
        }
        .confirm-content {
            position: relative;
            background: white;
            padding: 32px;
            border-radius: 12px;
            text-align: center;
            max-width: 400px;
            animation: modalIn 0.2s ease;
        }
        @keyframes modalIn {
            from { transform: scale(0.9); opacity: 0; }
            to { transform: scale(1); opacity: 1; }
        }
        .confirm-icon {
            font-size: 48px;
            color: #f59e0b;
            margin-bottom: 16px;
        }
        .confirm-message {
            font-size: 16px;
            color: #374151;
            margin-bottom: 24px;
        }
        .confirm-buttons {
            display: flex;
            gap: 12px;
            justify-content: center;
        }
        .btn {
            padding: 10px 24px;
            border-radius: 6px;
            border: none;
            cursor: pointer;
            font-size: 14px;
            transition: all 0.2s;
        }
        .btn-secondary {
            background: #e5e7eb;
            color: #374151;
        }
        .btn-secondary:hover {
            background: #d1d5db;
        }
        .btn-danger {
            background: #ef4444;
            color: white;
        }
        .btn-danger:hover {
            background: #dc2626;
        }
    `;
    modal.appendChild(styles);

    // Event listeners
    modal.querySelector('[data-action="confirm"]').addEventListener('click', () => {
        modal.remove();
        if (onConfirm) onConfirm();
    });

    modal.querySelector('[data-action="cancel"]').addEventListener('click', () => {
        modal.remove();
        if (onCancel) onCancel();
    });

    modal.querySelector('.confirm-overlay').addEventListener('click', () => {
        modal.remove();
        if (onCancel) onCancel();
    });

    document.body.appendChild(modal);
}

/**
 * Debounce function
 * @param {Function} func - Function to debounce
 * @param {number} wait - Wait time in milliseconds
 */
function debounce(func, wait = 300) {
    let timeout;
    return function executedFunction(...args) {
        const later = () => {
            clearTimeout(timeout);
            func(...args);
        };
        clearTimeout(timeout);
        timeout = setTimeout(later, wait);
    };
}

/**
 * Check if user has permission
 * @param {string} permission - Permission to check
 * @returns {boolean}
 */
function hasPermission(permission) {
    const user = JSON.parse(localStorage.getItem(window.CONFIG?.USER_KEY || 'supermarket_user') || '{}');
    if (!user || !user.permissions) return false;
    if (user.role === 'Admin') return true;
    return user.permissions.includes(permission);
}

/**
 * Check if user has role
 * @param {string|Array} roles - Role(s) to check
 * @returns {boolean}
 */
function hasRole(roles) {
    const user = JSON.parse(localStorage.getItem(window.CONFIG?.USER_KEY || 'supermarket_user') || '{}');
    if (!user || !user.role) return false;
    
    if (Array.isArray(roles)) {
        return roles.includes(user.role);
    }
    return user.role === roles;
}

// Export for ES modules
export {
    showToast,
    showLoading,
    formatVND,
    formatDate,
    confirmDialog,
    debounce,
    hasPermission,
    hasRole
};
