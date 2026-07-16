/**
 * Authentication Module
 * Phase 1: Foundation
 */

import { showToast, showLoading } from "../utils.js";
import { CONFIG } from "./config.js";

/**
 * Login user
 * @param {string} username - Username
 * @param {string} password - Password
 * @returns {Promise<Object>} User data
 */
async function login(username, password) {
  try {
    showLoading(true, "Đang đăng nhập...");

    const response = await fetch(`${CONFIG.API_BASE_URL}/auth/login`, {
      method: "POST",
      headers: {
        "Content-Type": "application/json",
      },
      body: JSON.stringify({ username, password }),
    });

    const data = await response.json();

    if (!response.ok || !data.success) {
      throw new Error(data.message || "Đăng nhập thất bại");
    }

    // Save to localStorage
    localStorage.setItem(CONFIG.TOKEN_KEY, data.token);
    localStorage.setItem(CONFIG.REFRESH_TOKEN_KEY, data.refreshToken);
    localStorage.setItem(CONFIG.USER_KEY, JSON.stringify(data.user));

    showToast("Đăng nhập thành công!", "success");

    // Redirect to dashboard
    window.location.href = "./dashboard.html";

    return data;
  } catch (error) {
    showToast(error.message, "error");
    throw error;
  } finally {
    showLoading(false);
  }
}

/**
 * Register new user
 * @param {Object} userData - User registration data
 * @returns {Promise<Object>} Registered user data
 */
async function register(userData) {
  try {
    showLoading(true, "Đang đăng ký...");

    const response = await fetch(`${CONFIG.API_BASE_URL}/auth/register`, {
      method: "POST",
      headers: {
        "Content-Type": "application/json",
      },
      body: JSON.stringify(userData),
    });

    const data = await response.json();

    if (!response.ok || !data.success) {
      throw new Error(data.message || "Đăng ký thất bại");
    }

    showToast("Đăng ký thành công! Vui lòng đăng nhập.", "success");

    // Redirect to login
    window.location.href = "./index.html";

    return data;
  } catch (error) {
    showToast(error.message, "error");
    throw error;
  } finally {
    showLoading(false);
  }
}

/**
 * Logout user
 */
async function logout() {
  try {
    const token = localStorage.getItem(CONFIG.TOKEN_KEY);

    if (token) {
      // Call logout API
      await fetch(`${CONFIG.API_BASE_URL}/auth/logout`, {
        method: "POST",
        headers: {
          Authorization: `Bearer ${token}`,
          "Content-Type": "application/json",
        },
      });
    }
  } catch (error) {
    console.error("Logout API error:", error);
  } finally {
    // Clear localStorage regardless of API response
    localStorage.removeItem(CONFIG.TOKEN_KEY);
    localStorage.removeItem(CONFIG.REFRESH_TOKEN_KEY);
    localStorage.removeItem(CONFIG.USER_KEY);

    showToast("Đã đăng xuất", "info");
    window.location.href = "./index.html";
  }
}

/**
 * Refresh access token
 * @returns {Promise<string>} New access token
 */
async function refreshToken() {
  try {
    const refreshToken = localStorage.getItem(CONFIG.REFRESH_TOKEN_KEY);

    if (!refreshToken) {
      throw new Error("No refresh token");
    }

    const response = await fetch(`${CONFIG.API_BASE_URL}/auth/refresh-token`, {
      method: "POST",
      headers: {
        "Content-Type": "application/json",
      },
      body: JSON.stringify({ refreshToken }),
    });

    const data = await response.json();

    if (!response.ok || !data.success) {
      throw new Error("Refresh token failed");
    }

    // Save new tokens
    localStorage.setItem(CONFIG.TOKEN_KEY, data.token);
    localStorage.setItem(CONFIG.REFRESH_TOKEN_KEY, data.refreshToken);

    return data.token;
  } catch (error) {
    // If refresh fails, logout user
    localStorage.removeItem(CONFIG.TOKEN_KEY);
    localStorage.removeItem(CONFIG.REFRESH_TOKEN_KEY);
    localStorage.removeItem(CONFIG.USER_KEY);
    window.location.href = "./index.html";
    throw error;
  }
}

/**
 * Get current user
 * @returns {Object|null} Current user data
 */
function getCurrentUser() {
  const userStr = localStorage.getItem(CONFIG.USER_KEY);
  return userStr ? JSON.parse(userStr) : null;
}

/**
 * Get access token
 * @returns {string|null} Access token
 */
function getToken() {
  return localStorage.getItem(CONFIG.TOKEN_KEY);
}

/**
 * Check if user is logged in
 * @returns {boolean}
 */
function isLoggedIn() {
  return !!getToken();
}

/**
 * Check authentication and redirect if not logged in
 */
function checkAuth() {
  if (!isLoggedIn()) {
    window.location.href = "./index.html";
    return false;
  }
  return true;
}

/**
 * Check role and redirect if not authorized
 * @param {string|Array} allowedRoles - Allowed role(s)
 */
function checkRole(allowedRoles) {
  const user = getCurrentUser();
  if (!user) {
    window.location.href = "./index.html";
    return false;
  }

  if (typeof allowedRoles === "string") {
    allowedRoles = [allowedRoles];
  }

  if (!allowedRoles.includes(user.role)) {
    showToast("Bạn không có quyền truy cập trang này", "error");
    window.location.href = "./dashboard.html";
    return false;
  }

  return true;
}

// Export for ES modules
export {
  login,
  register,
  logout,
  refreshToken,
  getCurrentUser,
  getToken,
  isLoggedIn,
  checkAuth,
  checkRole,
};

// Make available globally for non-module scripts
window.Auth = {
  login,
  register,
  logout,
  refreshToken,
  getCurrentUser,
  getToken,
  isLoggedIn,
  checkAuth,
  checkRole,
};
