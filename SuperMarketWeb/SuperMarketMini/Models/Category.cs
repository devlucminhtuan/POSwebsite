using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SuperMarketMini.Models
{
    public class Category
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [StringLength(200)]
        public string Name { get; set; } = string.Empty;

        public bool IsActive { get; set; } = true;

        [StringLength(255)]
        public string? SeoAlias { get; set; }

        public string? SeoTitle { get; set; }

        [StringLength(255)]
        public string? SeoKeyword { get; set; }

        [StringLength(255)]
        public string? SeoDescription { get; set; }

        public int? ParentId { get; set; }

        public int SortOrder { get; set; } = 0;

        // Navigation properties
        [ForeignKey("ParentId")]
        public virtual Category? Parent { get; set; }

        public virtual ICollection<Category> Children { get; set; } = new List<Category>();
        public virtual ICollection<Product> Products { get; set; } = new List<Product>();
    }
}
