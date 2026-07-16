/**
 * Base API Client
 * Phase 1: Foundation
 * Centralized API handling with JWT, error handling, and interceptors
 */

import { CONFIG } from "../core/config.js";
import { showToast, showLoading } from "../utils.js";

/**
 * Base API Client
 */
class ApiClient {
  constructor() {
    this.baseURL = CONFIG.API_BASE_URL;
    this.defaultHeaders = {
      "Content-Type": "application/json",
    };
  }

  /**
   * Get auth headers
   */
  getAuthHeaders() {
    const token = localStorage.getItem(CONFIG.TOKEN_KEY);
    return token ? { Authorization: `Bearer ${token}` } : {};
  }

  /**
   * Handle API response
   */
  async handleResponse(response) {
    // Handle 401 Unauthorized
    if (response.status === 401) {
      showToast("Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.", "error");
      localStorage.removeItem(CONFIG.TOKEN_KEY);
      localStorage.removeItem(CONFIG.REFRESH_TOKEN_KEY);
      localStorage.removeItem(CONFIG.USER_KEY);
      window.location.href = "/index.html";
      throw new Error("Unauthorized");
    }

    // Handle 403 Forbidden
    if (response.status === 403) {
      showToast("Bạn không có quyền thực hiện thao tác này", "error");
      throw new Error("Forbidden");
    }

    // Handle 500 Server Error
    if (response.status >= 500) {
      showToast("Lỗi hệ thống. Vui lòng thử lại sau.", "error");
      throw new Error("Server Error");
    }

    // Parse JSON response
    const data = await response.json().catch(() => null);

    // Handle error responses
    if (!response.ok) {
      const message = data?.message || data?.title || `Lỗi ${response.status}`;
      throw new Error(message);
    }

    return data;
  }

  /**
   * Make HTTP request
   */
  async request(method, endpoint, options = {}) {
    const url = `${this.baseURL}${endpoint}`;

    const config = {
      method,
      headers: {
        ...this.defaultHeaders,
        ...this.getAuthHeaders(),
        ...options.headers,
      },
    };

    // Add body for non-GET requests
    if (method !== "GET" && options.body) {
      config.body =
        typeof options.body === "string"
          ? options.body
          : JSON.stringify(options.body);
    }

    // Show loading if requested
    if (options.showLoading !== false) {
      showLoading(true, options.loadingMessage || "Đang tải...");
    }

    try {
      const response = await fetch(url, config);
      const data = await this.handleResponse(response);
      return data;
    } catch (error) {
      // Don't show toast for auth errors (already handled)
      if (error.message !== "Unauthorized" && error.message !== "Forbidden") {
        console.error("API Error:", error);
      }
      throw error;
    } finally {
      if (options.showLoading !== false) {
        showLoading(false);
      }
    }
  }

  // HTTP Methods
  async get(endpoint, options = {}) {
    return this.request("GET", endpoint, options);
  }

  async post(endpoint, body, options = {}) {
    return this.request("POST", endpoint, { ...options, body });
  }

  async put(endpoint, body, options = {}) {
    return this.request("PUT", endpoint, { ...options, body });
  }

  async patch(endpoint, body, options = {}) {
    return this.request("PATCH", endpoint, { ...options, body });
  }

  async delete(endpoint, options = {}) {
    return this.request("DELETE", endpoint, options);
  }
}

// Create singleton instance
const api = new ApiClient();

// Export for ES modules
export default api;
export { ApiClient };

// Make available globally
window.api = api;
