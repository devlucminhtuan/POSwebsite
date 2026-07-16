namespace SuperMarketMini.Services
{
    /// <summary>
    /// Interface cho QR Code Service
    /// </summary>
    public interface IQRCodeService
    {
        /// <summary>
        /// Tạo QR code cho chuyển khoản ngân hàng theo chuẩn VietQR
        /// </summary>
        /// <param name="bankBin">Mã BIN ngân hàng (6 số)</param>
        /// <param name="accountNumber">Số tài khoản</param>
        /// <param name="accountName">Tên chủ tài khoản</param>
        /// <param name="amount">Số tiền</param>
        /// <param name="description">Nội dung chuyển khoản</param>
        /// <returns>Base64 string của QR code image (PNG)</returns>
        string GeneratePaymentQR(
            string bankBin,
            string accountNumber,
            string accountName,
            decimal amount,
            string description);

        /// <summary>
        /// Tạo QR code đơn giản từ text
        /// </summary>
        /// <param name="content">Nội dung cần mã hóa</param>
        /// <returns>Base64 string của QR code image (PNG)</returns>
        string GenerateSimpleQR(string content);

        /// <summary>
        /// Tạo QR code cho nội dung chuyển khoản đơn giản (không theo chuẩn VietQR)
        /// </summary>
        /// <param name="accountNumber">Số tài khoản</param>
        /// <param name="bankName">Tên ngân hàng</param>
        /// <param name="accountName">Tên chủ TK</param>
        /// <param name="amount">Số tiền</param>
        /// <param name="description">Nội dung</param>
        /// <returns>Base64 string của QR code image (PNG)</returns>
        string GenerateSimpleTransferQR(
            string accountNumber,
            string bankName,
            string accountName,
            decimal amount,
            string description);
    }
}