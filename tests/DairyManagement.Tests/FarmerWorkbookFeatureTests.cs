using ClosedXML.Excel;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Farmers;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DairyManagement.Tests;

public sealed class FarmerWorkbookFeatureTests
{
    [Fact]
    public async Task Import_saves_valid_rows_and_reports_duplicates_and_row_errors()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        var farmerService = new FarmerManagementService(fixture.Db, fixture.TenantContext);
        var workbookService = new FarmerWorkbookService(fixture.Db, fixture.TenantContext, farmerService);

        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Farmers");
        WriteHeaders(sheet);
        WriteRow(sheet, 2, "Valid Farmer", "9876543210", "132001", "2026-11-11");
        WriteRow(sheet, 4, "Duplicate Mobile", "9876543210", "132002", "2026-11-11");
        WriteRow(sheet, 5, "Invalid PIN", "9876543211", "bad", "2026-11-11");
        sheet.Cell(6, 1).FormulaA1 = "\"Formula row\"";
        using var input = new MemoryStream();
        workbook.SaveAs(input);
        input.Position = 0;

        var result = await workbookService.ImportAsync(input, TestContext.Current.CancellationToken);

        Assert.Equal(1, result.ImportedCount);
        Assert.Equal(1, result.DuplicateCount);
        Assert.Equal(2, result.FailedCount);
        Assert.Equal(1, result.SkippedCount);
        Assert.Equal(3, result.Errors.Count);
        Assert.Equal(1, await fixture.Db.Farmers.CountAsync(x => x.TenantId == fixture.Tenant.Id,
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Export_contains_only_current_tenant_farmers_and_keeps_formula_like_names_as_text()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        fixture.Db.Farmers.Add(new Farmer
        {
            TenantId = fixture.Tenant.Id,
            FarmerCode = "EXP-001",
            FullName = "=HYPERLINK(\"x\")",
            MobileNumber = "+919876543210",
            Village = "Rampur",
            District = "Karnal",
            State = "Haryana",
            Pincode = "132001",
            RegistrationDate = new DateOnly(2026, 11, 11),
            CreatedBy = owner.Id
        });
        var otherTenant = new Tenant
        {
            DairyName = "Other Dairy", TenantCode = "TEST-02", OwnerName = "Other Owner", MobileNumber = "9000000002"
        };
        fixture.Db.Tenants.Add(otherTenant);
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);
        fixture.TenantContext.TenantId = otherTenant.Id;
        fixture.Db.Farmers.Add(new Farmer
        {
            TenantId = otherTenant.Id,
            FarmerCode = "EXP-002",
            FullName = "Other Tenant Farmer",
            MobileNumber = "+919876543211",
            Village = "Shahpur",
            District = "Karnal",
            State = "Haryana",
            Pincode = "132002",
            RegistrationDate = new DateOnly(2026, 11, 11),
            CreatedBy = owner.Id
        });
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);
        fixture.TenantContext.TenantId = fixture.Tenant.Id;

        var service = new FarmerWorkbookService(fixture.Db, fixture.TenantContext,
            new FarmerManagementService(fixture.Db, fixture.TenantContext));
        var bytes = await service.ExportAsync(null, null, null, TestContext.Current.CancellationToken);

        using var exported = new XLWorkbook(new MemoryStream(bytes));
        var sheet = exported.Worksheet("Farmers");
        Assert.Equal("EXP-001", sheet.Cell(2, 1).GetString());
        Assert.Equal("=HYPERLINK(\"x\")", sheet.Cell(2, 2).GetString());
        Assert.False(sheet.Cell(2, 2).HasFormula);
        Assert.True(sheet.Cell(3, 1).IsEmpty());
    }

    private static void WriteHeaders(IXLWorksheet sheet)
    {
        string[] headers = ["FullName", "FatherName", "MobileNumber", "AlternateMobileNumber", "Address",
            "Village", "District", "State", "Pincode", "RegistrationDate", "Remarks"];
        for (var index = 0; index < headers.Length; index++) sheet.Cell(1, index + 1).Value = headers[index];
    }

    private static void WriteRow(IXLWorksheet sheet, int row, string name, string mobile, string pincode, string date)
    {
        sheet.Cell(row, 1).Value = name;
        sheet.Cell(row, 3).Value = mobile;
        sheet.Cell(row, 6).Value = "Rampur";
        sheet.Cell(row, 7).Value = "Karnal";
        sheet.Cell(row, 8).Value = "Haryana";
        sheet.Cell(row, 9).Value = pincode;
        sheet.Cell(row, 10).Value = date;
    }
}
