/**
 * Settings Management JS
 * Handles frontend-only settings using localStorage
 */

import { showToast, showLoading } from '../utils.js';

const STORAGE_KEY = 'supermarket_settings';

const DEFAULT_SETTINGS = {
    storeName: 'SuperMarket Mini',
    storePhone: '024.1234.5678',
    storeEmail: 'contact@supermarket.com',
    storeAddress: '123 Đường ABC, Quận XYZ, Hà Nội',
    storeTaxCode: '0101234567',
    storeWebsite: 'www.supermarket.com',
    receiptHeader: 'SIÊU THỊ SUPERMARKET MINI\nKính chào quý khách!',
    receiptFooter: 'Cảm ơn quý khách đã mua sắm.\nHẹn gặp lại!',
    receiptPaperSize: '80mm',
    autoPrint: true,
    primaryColor: '#3b82f6',
    sidebarMode: 'expanded',
    language: 'vi',
    autoLogout: '0'
};

// DOM Elements
const tabs = document.querySelectorAll('.nav-tab');
const sections = document.querySelectorAll('.settings-section');
const settingsForm = document.getElementById('settingsForm');
const btnReset = document.getElementById('btnReset');
const colorItems = document.querySelectorAll('.color-item');

document.addEventListener('DOMContentLoaded', () => {
    // Check auth
    const token = localStorage.getItem(window.CONFIG?.TOKEN_KEY || 'supermarket_token');
    if (!token) {
        window.top.location.href = '../../index.html';
        return;
    }

    loadSettings();
    initEventListeners();
});

function initEventListeners() {
    // Tab switching
    tabs.forEach(tab => {
        tab.addEventListener('click', () => {
            tabs.forEach(t => t.classList.remove('active'));
            tab.classList.add('active');
            
            const targetTab = tab.dataset.tab;
            sections.forEach(sec => {
                sec.classList.remove('active');
                if (sec.id === `tab-${targetTab}`) sec.classList.add('active');
            });
        });
    });

    // Color picker
    colorItems.forEach(item => {
        item.addEventListener('click', () => {
            colorItems.forEach(c => t => c.classList.remove('active')); // Note: typo fixed below
            colorItems.forEach(c => c.classList.remove('active'));
            item.classList.add('active');
            
            // Apply color immediately to preview
            const color = item.dataset.color;
            document.documentElement.style.setProperty('--primary-color', color);
        });
    });

    // Form submit
    if (settingsForm) {
        settingsForm.addEventListener('submit', (e) => {
            e.preventDefault();
            saveSettings();
        });
    }

    // Reset button
    if (btnReset) {
        btnReset.addEventListener('click', () => {
            if (confirm('Bạn có chắc chắn muốn khôi phục tất cả cài đặt về mặc định?')) {
                applySettingsToForm(DEFAULT_SETTINGS);
                saveSettings();
            }
        });
    }
}

function loadSettings() {
    const saved = localStorage.getItem(STORAGE_KEY);
    const settings = saved ? JSON.parse(saved) : DEFAULT_SETTINGS;
    
    applySettingsToForm(settings);
    
    // Apply theme color to system
    if (settings.primaryColor) {
        document.documentElement.style.setProperty('--primary-color', settings.primaryColor);
    }
}

function applySettingsToForm(settings) {
    // General
    document.getElementById('storeName').value = settings.storeName || '';
    document.getElementById('storePhone').value = settings.storePhone || '';
    document.getElementById('storeEmail').value = settings.storeEmail || '';
    document.getElementById('storeAddress').value = settings.storeAddress || '';
    document.getElementById('storeTaxCode').value = settings.storeTaxCode || '';
    document.getElementById('storeWebsite').value = settings.storeWebsite || '';
    
    // POS
    document.getElementById('receiptHeader').value = settings.receiptHeader || '';
    document.getElementById('receiptFooter').value = settings.receiptFooter || '';
    document.getElementById('receiptPaperSize').value = settings.receiptPaperSize || '80mm';
    document.getElementById('autoPrint').checked = settings.autoPrint !== false;
    
    // UI
    document.getElementById('sidebarMode').value = settings.sidebarMode || 'expanded';
    document.getElementById('language').value = settings.language || 'vi';
    
    // Security
    document.getElementById('autoLogout').value = settings.autoLogout || '0';
    
    // Primary Color
    colorItems.forEach(item => {
        item.classList.remove('active');
        if (item.dataset.color === settings.primaryColor) {
            item.classList.add('active');
        }
    });
}

function saveSettings() {
    showLoading(true, 'Đang lưu cài đặt...');
    
    const activeColorItem = document.querySelector('.color-item.active');
    
    const settings = {
        storeName: document.getElementById('storeName').value,
        storePhone: document.getElementById('storePhone').value,
        storeEmail: document.getElementById('storeEmail').value,
        storeAddress: document.getElementById('storeAddress').value,
        storeTaxCode: document.getElementById('storeTaxCode').value,
        storeWebsite: document.getElementById('storeWebsite').value,
        receiptHeader: document.getElementById('receiptHeader').value,
        receiptFooter: document.getElementById('receiptFooter').value,
        receiptPaperSize: document.getElementById('receiptPaperSize').value,
        autoPrint: document.getElementById('autoPrint').checked,
        sidebarMode: document.getElementById('sidebarMode').value,
        language: document.getElementById('language').value,
        autoLogout: document.getElementById('autoLogout').value,
        primaryColor: activeColorItem ? activeColorItem.dataset.color : DEFAULT_SETTINGS.primaryColor
    };

    localStorage.setItem(STORAGE_KEY, JSON.stringify(settings));
    
    // Apply changes
    document.documentElement.style.setProperty('--primary-color', settings.primaryColor);
    
    setTimeout(() => {
        showLoading(false);
        showToast('Đã lưu tất cả cài đặt', 'success');
    }, 500);
}
