namespace SuperMarketMini.Services;

/// <summary>
/// Service che/giấu thông tin nhạy cảm (PII - Personally Identifiable Information)
/// Các methods trong class này đều là static để có thể dùng trong LINQ queries với EF Core
/// </summary>
public static class DataMaskingService
{
    /// <summary>
    /// Che số tài khoản ngân hàng (chỉ hiện 4 số cuối)
    /// Ví dụ: "1234567890" → "****7890"
    /// </summary>
    /// <param name="accountNumber">Số tài khoản gốc</param>
    /// <returns>Số tài khoản đã che</returns>
    public static string MaskAccountNumber(string? accountNumber)
    {
        if (string.IsNullOrWhiteSpace(accountNumber))
            return string.Empty;

        if (accountNumber.Length <= 4)
            return accountNumber;

        return "****" + accountNumber[^4..];
    }

    /// <summary>
    /// Che số thẻ tín dụng/thẻ ngân hàng (format: ****-****-****-1234)
    /// Ví dụ: "4111111111111111" → "****-****-****-1111"
    /// </summary>
    /// <param name="cardNumber">Số thẻ gốc</param>
    /// <returns>Số thẻ đã che</returns>
    public static string MaskCardNumber(string? cardNumber)
    {
        if (string.IsNullOrWhiteSpace(cardNumber))
            return string.Empty;

        // Loại bỏ khoảng trắng và dấu gạch ngang
        var clean = cardNumber.Replace(" ", "").Replace("-", "");

        if (clean.Length <= 4)
            return clean;

        var last4 = clean[^4..];
        return $"****-****-****-{last4}";
    }

    /// <summary>
    /// Che địa chỉ email (chỉ hiện chữ cái đầu tiên)
    /// Ví dụ: "nguyenvan.a@gmail.com" → "n*********@gmail.com"
    /// </summary>
    /// <param name="email">Email gốc</param>
    /// <returns>Email đã che</returns>
    public static string MaskEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
            return email ?? string.Empty;

        var parts = email.Split('@');
        var localPart = parts[0];
        var domain = parts[1];

        if (localPart.Length <= 2)
            return email;

        var firstChar = localPart[0];
        var masked = new string('*', localPart.Length - 1);

        return $"{firstChar}{masked}@{domain}";
    }

    /// <summary>
    /// Che số điện thoại (chỉ hiện 5-6 số cuối)
    /// Ví dụ: "0987654321" → "*****54321"
    /// </summary>
    /// <param name="phone">Số điện thoại gốc</param>
    /// <returns>Số điện thoại đã che</returns>
    public static string MaskPhone(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
            return string.Empty;

        // Loại bỏ khoảng trắng, dấu gạch ngang, dấu chấm
        var clean = phone.Replace(" ", "").Replace("-", "").Replace(".", "");

        if (clean.Length <= 4)
            return clean;

        var visibleLength = Math.Min(5, clean.Length / 2);
        var maskedLength = clean.Length - visibleLength;

        return new string('*', maskedLength) + clean[^visibleLength..];
    }

    /// <summary>
    /// Che họ tên (chỉ hiện chữ cái đầu của mỗi từ)
    /// Ví dụ: "Nguyễn Văn An" → "N*** V** A*"
    /// </summary>
    /// <param name="fullName">Họ tên gốc</param>
    /// <returns>Họ tên đã che</returns>
    public static string MaskFullName(string? fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName))
            return string.Empty;

        var words = fullName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var maskedWords = words.Select(word =>
        {
            if (word.Length <= 1)
                return word;
            return word[0] + new string('*', word.Length - 1);
        });

        return string.Join(" ", maskedWords);
    }

    /// <summary>
    /// Che địa chỉ (chỉ hiện 10 ký tự đầu)
    /// </summary>
    /// <param name="address">Địa chỉ gốc</param>
    /// <returns>Địa chỉ đã che</returns>
    public static string MaskAddress(string? address)
    {
        if (string.IsNullOrWhiteSpace(address))
            return string.Empty;

        if (address.Length <= 10)
            return address;

        return address[..10] + "...";
    }
}
