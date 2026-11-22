using FluentValidation;
using Nexus.Core.DTOs;

namespace Nexus.Core.Validators;

/// <summary>
/// 创建文件夹请求验证器
/// </summary>
public class CreateFolderRequestValidator : AbstractValidator<CreateFolderRequest>
{
    public CreateFolderRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("文件夹名称不能为空")
            .MaximumLength(255).WithMessage("文件夹名称不能超过 255 个字符")
            .Must(BeValidFileName).WithMessage("文件夹名称包含非法字符");
    }

    private static bool BeValidFileName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        var invalidChars = Path.GetInvalidFileNameChars();
        return !name.Any(c => invalidChars.Contains(c));
    }
}

/// <summary>
/// 重命名请求验证器
/// </summary>
public class RenameRequestValidator : AbstractValidator<RenameRequest>
{
    public RenameRequestValidator()
    {
        RuleFor(x => x.NewName)
            .NotEmpty().WithMessage("新名称不能为空")
            .MaximumLength(255).WithMessage("名称不能超过 255 个字符")
            .Must(BeValidFileName).WithMessage("名称包含非法字符");
    }

    private static bool BeValidFileName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        var invalidChars = Path.GetInvalidFileNameChars();
        return !name.Any(c => invalidChars.Contains(c));
    }
}

/// <summary>
/// 移动文件请求验证器
/// </summary>
public class MoveFilesRequestValidator : AbstractValidator<MoveFilesRequest>
{
    public MoveFilesRequestValidator()
    {
        RuleFor(x => x.ItemIds)
            .NotEmpty().WithMessage("请选择要移动的文件")
            .Must(ids => ids is null || ids.Length <= 100).WithMessage("单次最多移动 100 个文件");
    }
}

/// <summary>
/// 复制文件请求验证器
/// </summary>
public class CopyFilesRequestValidator : AbstractValidator<CopyFilesRequest>
{
    public CopyFilesRequestValidator()
    {
        RuleFor(x => x.ItemIds)
            .NotEmpty().WithMessage("请选择要复制的文件")
            .Must(ids => ids is null || ids.Length <= 100).WithMessage("单次最多复制 100 个文件");
    }
}

/// <summary>
/// 批量删除请求验证器
/// </summary>
public class BatchDeleteRequestValidator : AbstractValidator<BatchDeleteRequest>
{
    public BatchDeleteRequestValidator()
    {
        RuleFor(x => x.FileIds)
            .NotEmpty().WithMessage("请选择要删除的文件")
            .Must(ids => ids is null || ids.Count <= 100).WithMessage("单次最多删除 100 个文件");
    }
}

/// <summary>
/// 批量下载请求验证器
/// </summary>
public class BatchDownloadRequestValidator : AbstractValidator<BatchDownloadRequest>
{
    public BatchDownloadRequestValidator()
    {
        RuleFor(x => x.FileIds)
            .NotEmpty().WithMessage("请选择要下载的文件")
            .Must(ids => ids is null || ids.Count <= 50).WithMessage("单次最多下载 50 个文件");
    }
}
