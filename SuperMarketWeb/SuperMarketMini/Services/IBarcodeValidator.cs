namespace SuperMarketMini.Services
{
    /// <summary>
    /// Service for validating product barcodes
    /// </summary>
    public interface IBarcodeValidator
    {
        /// <summary>
        /// Validates and normalizes a barcode string
        /// </summary>
        /// <param name="barcode">Raw barcode input</param>
        /// <returns>Normalized barcode or null if empty</returns>
        string? NormalizeBarcode(string? barcode);

        /// <summary>
        /// Checks if a barcode already exists in the database
        /// Excludes soft-deleted records (DeletedAt == null only)
        /// </summary>
        /// <param name="barcode">Normalized barcode to check</param>
        /// <param name="excludeProductId">Optional product ID to exclude (for updates)</param>
        /// <returns>True if barcode exists, false otherwise</returns>
        Task<bool> IsBarcodeExistsAsync(string barcode, int? excludeProductId = null);

        /// <summary>
        /// Validates barcode for create operation
        /// </summary>
        /// <param name="barcode">Raw barcode input</param>
        /// <returns>Validation result with normalized barcode and error message if any</returns>
        Task<BarcodeValidationResult> ValidateForCreateAsync(string? barcode);

        /// <summary>
        /// Validates barcode for update operation
        /// </summary>
        /// <param name="barcode">Raw barcode input</param>
        /// <param name="currentProductId">Current product being updated</param>
        /// <param name="currentBarcode">Current barcode of the product</param>
        /// <returns>Validation result with normalized barcode and error message if any</returns>
        Task<BarcodeValidationResult> ValidateForUpdateAsync(string? barcode, int currentProductId, string? currentBarcode);
    }

    /// <summary>
    /// Result of barcode validation
    /// </summary>
    public class BarcodeValidationResult
    {
        /// <summary>
        /// Whether the validation passed
        /// </summary>
        public bool IsValid { get; set; }

        /// <summary>
        /// Normalized barcode value (trimmed, or null if empty)
        /// </summary>
        public string? NormalizedBarcode { get; set; }

        /// <summary>
        /// Error message if validation failed
        /// </summary>
        public string? ErrorMessage { get; set; }

        /// <summary>
        /// Creates a successful validation result
        /// </summary>
        public static BarcodeValidationResult Success(string? normalizedBarcode)
        {
            return new BarcodeValidationResult
            {
                IsValid = true,
                NormalizedBarcode = normalizedBarcode
            };
        }

        /// <summary>
        /// Creates a failed validation result
        /// </summary>
        public static BarcodeValidationResult Failure(string errorMessage)
        {
            return new BarcodeValidationResult
            {
                IsValid = false,
                ErrorMessage = errorMessage
            };
        }
    }
}
