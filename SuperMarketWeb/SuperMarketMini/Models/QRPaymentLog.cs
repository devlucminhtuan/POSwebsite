using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SuperMarketMini.Models
{
    /// <summary>
    /// Lịch sử tạo mã QR thanh toán
    /// </summary>
    public class QRPaymentLog
    {
        [Key]
        public int Id { get; set; }

        /// <summary>
        /// Mã hóa đơn liên quan (nếu có)
        /// </summary>
        public int? InvoiceId { get; set; }

        /// <summary>
        /// ID ngườii tạo QR (nhân viên)
        /// </summary>
        [Required]
        public int CreatedByUserId { get; set; }

        /// <summary>
        /// ID tài khoản thanh toán được sử dụng
        /// </summary>
        public int? PaymentAccountId { get; set; }

        /// <summary>
        /// Số tài khoản ngân hàng (backup)
        /// </summary>
        [Required]
        [StringLength(50)]
        public string AccountNumber { get; set; } = string.Empty;

        /// <summary>
        /// Tên chủ tài khoản
        /// </summary>
        [Required]
        [StringLength(200)]
        public string AccountHolderName { get; set; } = string.Empty;

        /// <summary>
        /// Tên ngân hàng
        /// </summary>
        [Required]
        [StringLength(100)]
        public string BankName { get; set; } = string.Empty;

        /// <summary>
        /// Mã BIN ngân hàng
        /// </summary>
        [StringLength(6)]
        public string? BankBin { get; set; }

        /// <summary>
        /// Số tiền thanh toán
        /// </summary>
        [Column(TypeName = "decimal(15, 2)")]
        public decimal Amount { get; set; }

        /// <summary>
        /// Nội dung chuyển khoản
        /// </summary>
        [StringLength(100)]
        public string Description { get; set; } = string.Empty;

        /// <summary>
        /// Loại QR (VietQR hoặc Simple)
        /// </summary>
        [StringLength(20)]
        public string QrType { get; set; } = "Simple"; // VietQR, Simple

        /// <summary>
        /// Thờii gian tạo QR
        /// </summary>
        public DateTime CreatedAt { get; set; } = DateTime.Now;

        /// <summary>
        /// QR đã hết hạn chưa (mặc định 10 phút)
        /// </summary>
        public DateTime ExpiresAt { get; set; } = DateTime.Now.AddMinutes(10);

        /// <summary>
        /// Đã xác nhận nhận được tiền
        /// </summary>
        public bool IsConfirmed { get; set; } = false;

        /// <summary>
        /// Thờii gian xác nhận
        /// </summary>
        public DateTime? ConfirmedAt { get; set; }

        /// <summary>
        /// ID ngườii xác nhận
        /// </summary>
        public int? ConfirmedByUserId { get; set; }

        /// <summary>
        /// Mã tham chiếu giao dịch từ ngân hàng
        /// </summary>
        [StringLength(100)]
        public string? ReferenceCode { get; set; }

        /// <summary>
        /// Ghi chú thêm
        /// </summary>
        [StringLength(500)]
        public string? Note { get; set; }

        // Navigation properties
        [ForeignKey("CreatedByUserId")]
        public virtual User? CreatedByUser { get; set; }

        [ForeignKey("ConfirmedByUserId")]
        public virtual User? ConfirmedByUser { get; set; }

        [ForeignKey("PaymentAccountId")]
        public virtual PaymentAccount? PaymentAccount { get; set; }

        [ForeignKey("InvoiceId")]
        public virtual Invoice? Invoice { get; set; }
    }
}
