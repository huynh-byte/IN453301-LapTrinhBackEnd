using EduHub.MiniApi.Rules;

namespace EduHub.MiniApi.Tests.Unit;

/// <summary>3.1: unit tests for the pure rules in RegistrationRules (no database, no HTTP).</summary>
public class RegistrationRulesTests
{
    // Example (given): one [Fact] written with the AAA pattern.
    [Fact]
    public void HasSeat_KhoaConCho_TraTrue()
    {
        // Arrange
        const int capacity = 30;
        const int active = 10;

        // Act
        var result = RegistrationRules.HasSeat(capacity, active);

        // Assert
        Assert.True(result);
    }

    // ---- HasSeat: giá trị biên quanh capacity ----------------------------------------------------

    [Fact]
    public void HasSeat_ConDungMotCho_TraTrue()
    {
        // Arrange
        const int capacity = 30;
        const int active = capacity - 1;

        // Act
        var result = RegistrationRules.HasSeat(capacity, active);

        // Assert
        Assert.True(result);
    }

    [Fact]
    public void HasSeat_KhoaDaDay_TraFalse()
    {
        // Arrange
        const int capacity = 30;
        const int active = capacity;

        // Act
        var result = RegistrationRules.HasSeat(capacity, active);

        // Assert
        Assert.False(result);
    }

    [Theory]
    [InlineData(2, 0, true)]      // khoá trống
    [InlineData(2, 1, true)]      // còn 1 chỗ
    [InlineData(2, 2, false)]     // vừa đủ -> hết chỗ
    [InlineData(2, 3, false)]     // vượt sĩ số (dữ liệu cũ) -> vẫn hết chỗ
    public void HasSeat_CacGiaTriBien_DungKetQua(int capacity, int active, bool expected)
    {
        Assert.Equal(expected, RegistrationRules.HasSeat(capacity, active));
    }

    // ---- CanChangeStatus -------------------------------------------------------------------------

    [Theory]
    [InlineData("pending", "confirmed")]
    [InlineData("pending", "cancelled")]
    [InlineData("confirmed", "cancelled")]
    public void CanChangeStatus_ChuyenHopLe_TraTrue(string from, string to)
    {
        Assert.True(RegistrationRules.CanChangeStatus(from, to));
    }

    [Theory]
    [InlineData("cancelled", "confirmed")]    // phiếu đã huỷ là trạng thái cuối
    [InlineData("cancelled", "pending")]
    [InlineData("cancelled", "cancelled")]
    [InlineData("confirmed", "pending")]      // không quay lại pending
    [InlineData("confirmed", "confirmed")]    // giữ nguyên không phải là thay đổi
    [InlineData("pending", "pending")]
    public void CanChangeStatus_ChuyenKhongHopLe_TraFalse(string from, string to)
    {
        Assert.False(RegistrationRules.CanChangeStatus(from, to));
    }

    // ---- IsValidTargetStatus ---------------------------------------------------------------------

    [Theory]
    [InlineData("confirmed")]
    [InlineData("cancelled")]
    public void IsValidTargetStatus_GiaTriHopLe_TraTrue(string status)
    {
        Assert.True(RegistrationRules.IsValidTargetStatus(status));
    }

    [Theory]
    [InlineData("pending")]       // không cho PATCH về pending
    [InlineData("Confirmed")]     // sai chữ hoa/thường
    [InlineData("CANCELLED")]
    [InlineData(" confirmed")]    // có khoảng trắng
    [InlineData("")]
    [InlineData(null)]
    public void IsValidTargetStatus_GiaTriKhongHopLe_TraFalse(string? status)
    {
        Assert.False(RegistrationRules.IsValidTargetStatus(status));
    }
}
