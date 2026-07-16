USE [SupermarketDB]
GO

-- =============================================
-- SCRIPT: Thêm/Cập nhật tài khoản thanh toán mặc định
-- =============================================

-- Kiểm tra xem đã có tài khoản mặc định chưa
DECLARE @DefaultAccountId INT

SELECT @DefaultAccountId = Id FROM PaymentAccounts WHERE IsDefault = 1

IF @DefaultAccountId IS NULL
BEGIN
    -- Chưa có tài khoản mặc định -> Tạo mới
    PRINT N'Đang tạo tài khoản thanh toán mặc định mới...'
    
    -- Lấy UserId của admin (người tạo tài khoản)
    DECLARE @AdminUserId INT
    SELECT @AdminUserId = Id FROM Users WHERE Username = 'admin' OR Role = 'Admin'
    
    IF @AdminUserId IS NULL
        SELECT TOP 1 @AdminUserId = Id FROM Users ORDER BY Id
    
    INSERT INTO PaymentAccounts (
        AccountName,
        AccountHolderName,
        AccountNumber,
        BankName,
        BankBin,
        BankCode,
        IsDefault,
        IsActive,
        Description,
        CreatedAt,
        CreatedBy
    )
    VALUES (
        N'Tài khoản MB',              -- Tên hiển thị
        N'LUC MINH TUAN',              -- Tên chủ TK (IN HOA KHONG DAU)
        '5020694030',                    -- Số tài khoản
        'MB',                          -- Tên ngân hàng
        '970418',                        -- Mã BIN (6 số) - Quan trọng cho VietQR
        'MB',                          -- Mã ngân hàng
        1,                               -- IsDefault = true
        1,                               -- IsActive = true
        N'Tài khoản MB nhận thanh toán QR', -- Mô tả
        GETDATE(),                       -- Ngày tạo
        @AdminUserId                     -- Người tạo
    )
    
    PRINT N'✅ Đã tạo tài khoản mặc định thành công!'
END
ELSE
BEGIN
    -- Đã có tài khoản -> Cập nhật
    PRINT N'Đang cập nhật tài khoản mặc định...'
    
    UPDATE PaymentAccounts
    SET 
        AccountHolderName = N'LUC MINH TUAN',  -- Sửa tên chủ TK
        AccountNumber = '5020694030',               -- Sửa số TK
        BankName = 'MB',                          -- Sửa tên NH
        BankBin = '970418',                         -- Sửa mã BIN (QUAN TRỌNG!)
        BankCode = 'MB',
        IsActive = 1,                               -- Đảm bảo còn hoạt động
        UpdatedAt = GETDATE()
    WHERE Id = @DefaultAccountId
    
    PRINT N'✅ Đã cập nhật tài khoản mặc định thành công!'
END

-- =============================================
-- HIỂN THỊ THÔNG TIN TÀI KHOẢN HIỆN TẠI
-- =============================================
SELECT 
    Id,
    AccountName N'Tên TK',
    AccountHolderName N'Chủ TK',
    AccountNumber N'Số TK',
    BankName N'Ngân hàng',
    BankBin N'Mã BIN',
    BankCode N'Mã NH',
    IsDefault N'Mặc định',
    IsActive N'Hoạt động',
    Description N'Ghi chú'
FROM PaymentAccounts
WHERE IsDefault = 1

-- =============================================
-- TRUY VẤN TẤT CẢ CÁC TÀI KHOẢN
-- =============================================
SELECT 
    Id,
    AccountName,
    AccountHolderName,
    AccountNumber,
    BankName,
    BankBin,
    IsDefault,
    IsActive
FROM PaymentAccounts
ORDER BY IsDefault DESC, Id
GO
