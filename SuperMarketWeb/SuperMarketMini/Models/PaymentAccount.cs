using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SuperMarketMini.Models
{
    /// <summary>
    /// Tài khoản ngân hàng để nhận thanh toán QR
    /// </summary>
    public class PaymentAccount
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [StringLength(100)]
        public string AccountName { get; set; } = string.Empty; // Tên hiển thị (VD: TK Chính, TK Phụ)

        [Required]
        [StringLength(200)]
        public string AccountHolderName { get; set; } = string.Empty; // Tên chủ TK (in hoa không dấu)

        [Required]
        [StringLength(50)]
        public string AccountNumber { get; set; } = string.Empty; // Số tài khoản

        [Required]
        [StringLength(100)]
        public string BankName { get; set; } = string.Empty; // Tên ngân hàng

        [StringLength(6)]
        public string? BankBin { get; set; } // Mã BIN (6 số) - cho VietQR

        [StringLength(20)]
        public string? BankCode { get; set; } // Mã ngân hàng (VD: VCB, TCB)

        public bool IsDefault { get; set; } = false; // Tài khoản mặc định

        public bool IsActive { get; set; } = true; // Đang hoạt động

        [StringLength(500)]
        public string? Description { get; set; } // Ghi chú

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public DateTime? UpdatedAt { get; set; }

        public int? CreatedBy { get; set; } // User tạo

        // Navigation property
        [ForeignKey("CreatedBy")]
        public virtual User? Creator { get; set; }
    }
}
