// Nexus.Tests.Unit/Validators/FileValidatorsTests.cs
// File DTO 验证器单元测试

using FluentValidation.TestHelper;
using Nexus.Core.DTOs;
using Nexus.Core.Validators;

namespace Nexus.Tests.Unit.Validators;

/// <summary>
/// CreateFolderRequestValidator 单元测试
/// </summary>
public class CreateFolderRequestValidatorTests
{
    private readonly CreateFolderRequestValidator _validator = new();

    [Fact]
    public void Name_WhenEmpty_ShouldHaveError()
    {
        // Arrange
        var request = new CreateFolderRequest("");

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.Name)
            .WithErrorMessage("文件夹名称不能为空");
    }

    [Fact]
    public void Name_WhenTooLong_ShouldHaveError()
    {
        // Arrange
        var name = new string('a', 256);
        var request = new CreateFolderRequest(name);

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.Name)
            .WithErrorMessage("文件夹名称不能超过 255 个字符");
    }

    [Theory]
    [InlineData("folder<name")]
    [InlineData("folder>name")]
    [InlineData("folder:name")]
    [InlineData("folder\"name")]
    [InlineData("folder|name")]
    [InlineData("folder?name")]
    [InlineData("folder*name")]
    public void Name_WhenContainsInvalidChars_ShouldHaveError(string name)
    {
        // Arrange
        var request = new CreateFolderRequest(name);

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.Name)
            .WithErrorMessage("文件夹名称包含非法字符");
    }

    [Theory]
    [InlineData("ValidFolder")]
    [InlineData("my-folder")]
    [InlineData("folder_123")]
    [InlineData("文件夹")]
    public void Name_WhenValid_ShouldNotHaveError(string name)
    {
        // Arrange
        var request = new CreateFolderRequest(name);

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldNotHaveValidationErrorFor(x => x.Name);
    }

    [Fact]
    public void ValidRequest_ShouldPassValidation()
    {
        // Arrange
        var request = new CreateFolderRequest("MyFolder", "parent-id-123");

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }
}

/// <summary>
/// RenameRequestValidator 单元测试
/// </summary>
public class RenameRequestValidatorTests
{
    private readonly RenameRequestValidator _validator = new();

    [Fact]
    public void NewName_WhenEmpty_ShouldHaveError()
    {
        // Arrange
        var request = new RenameRequest("");

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.NewName)
            .WithErrorMessage("新名称不能为空");
    }

    [Fact]
    public void NewName_WhenTooLong_ShouldHaveError()
    {
        // Arrange
        var name = new string('a', 256);
        var request = new RenameRequest(name);

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.NewName)
            .WithErrorMessage("名称不能超过 255 个字符");
    }

    [Theory]
    [InlineData("file<name.txt")]
    [InlineData("file>name.txt")]
    [InlineData("file:name.txt")]
    public void NewName_WhenContainsInvalidChars_ShouldHaveError(string name)
    {
        // Arrange
        var request = new RenameRequest(name);

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.NewName)
            .WithErrorMessage("名称包含非法字符");
    }

    [Theory]
    [InlineData("valid-file.txt")]
    [InlineData("document.pdf")]
    [InlineData("图片.jpg")]
    public void NewName_WhenValid_ShouldNotHaveError(string name)
    {
        // Arrange
        var request = new RenameRequest(name);

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }
}

/// <summary>
/// MoveFilesRequestValidator 单元测试
/// </summary>
public class MoveFilesRequestValidatorTests
{
    private readonly MoveFilesRequestValidator _validator = new();

    [Fact]
    public void ItemIds_WhenEmpty_ShouldHaveError()
    {
        // Arrange
        var request = new MoveFilesRequest(Array.Empty<string>());

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.ItemIds)
            .WithErrorMessage("请选择要移动的文件");
    }

    [Fact]
    public void ItemIds_WhenTooMany_ShouldHaveError()
    {
        // Arrange
        var ids = Enumerable.Range(1, 101).Select(i => $"id-{i}").ToArray();
        var request = new MoveFilesRequest(ids);

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.ItemIds)
            .WithErrorMessage("单次最多移动 100 个文件");
    }

    [Fact]
    public void ValidRequest_ShouldPassValidation()
    {
        // Arrange
        var request = new MoveFilesRequest(new[] { "id-1", "id-2" }, "target-folder");

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }
}

/// <summary>
/// CopyFilesRequestValidator 单元测试
/// </summary>
public class CopyFilesRequestValidatorTests
{
    private readonly CopyFilesRequestValidator _validator = new();

    [Fact]
    public void ItemIds_WhenEmpty_ShouldHaveError()
    {
        // Arrange
        var request = new CopyFilesRequest(Array.Empty<string>());

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.ItemIds)
            .WithErrorMessage("请选择要复制的文件");
    }

    [Fact]
    public void ItemIds_WhenTooMany_ShouldHaveError()
    {
        // Arrange
        var ids = Enumerable.Range(1, 101).Select(i => $"id-{i}").ToArray();
        var request = new CopyFilesRequest(ids);

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.ItemIds)
            .WithErrorMessage("单次最多复制 100 个文件");
    }

    [Fact]
    public void ValidRequest_ShouldPassValidation()
    {
        // Arrange
        var request = new CopyFilesRequest(new[] { "id-1", "id-2" }, "target-folder");

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }
}

/// <summary>
/// BatchDeleteRequestValidator 单元测试
/// </summary>
public class BatchDeleteRequestValidatorTests
{
    private readonly BatchDeleteRequestValidator _validator = new();

    [Fact]
    public void FileIds_WhenEmpty_ShouldHaveError()
    {
        // Arrange
        var request = new BatchDeleteRequest(new List<string>());

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.FileIds)
            .WithErrorMessage("请选择要删除的文件");
    }

    [Fact]
    public void FileIds_WhenTooMany_ShouldHaveError()
    {
        // Arrange
        var ids = Enumerable.Range(1, 101).Select(i => $"id-{i}").ToList();
        var request = new BatchDeleteRequest(ids);

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.FileIds)
            .WithErrorMessage("单次最多删除 100 个文件");
    }

    [Fact]
    public void ValidRequest_ShouldPassValidation()
    {
        // Arrange
        var request = new BatchDeleteRequest(new List<string> { "id-1", "id-2" });

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }
}

/// <summary>
/// BatchDownloadRequestValidator 单元测试
/// </summary>
public class BatchDownloadRequestValidatorTests
{
    private readonly BatchDownloadRequestValidator _validator = new();

    [Fact]
    public void FileIds_WhenEmpty_ShouldHaveError()
    {
        // Arrange
        var request = new BatchDownloadRequest(new List<string>());

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.FileIds)
            .WithErrorMessage("请选择要下载的文件");
    }

    [Fact]
    public void FileIds_WhenTooMany_ShouldHaveError()
    {
        // Arrange
        var ids = Enumerable.Range(1, 51).Select(i => $"id-{i}").ToList();
        var request = new BatchDownloadRequest(ids);

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.FileIds)
            .WithErrorMessage("单次最多下载 50 个文件");
    }

    [Fact]
    public void ValidRequest_ShouldPassValidation()
    {
        // Arrange
        var request = new BatchDownloadRequest(new List<string> { "id-1", "id-2" });

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }
}
