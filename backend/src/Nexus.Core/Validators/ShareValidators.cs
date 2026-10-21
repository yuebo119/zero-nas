using FluentValidation;
using Nexus.Core.DTOs;

namespace Nexus.Core.Validators;

/// <summary>
/// 创建分享请求验证器
/// </summary>
public class CreateShareRequestValidator : AbstractValidator<CreateShareRequest>
{
    public CreateShareRequestValidator()
    {
        RuleFor(x => x.FileId)
            .NotEmpty().WithMessage("文件 ID 不能为空");

        RuleFor(x => x.ExpiresAt)
            .GreaterThan(DateTime.UtcNow).WithMessage("过期时间必须大于当前时间")
            .When(x => x.ExpiresAt.HasValue);

        RuleFor(x => x.Password)
            .MinimumLength(4).WithMessage("密码长度至少 4 个字符")
            .MaximumLength(32).WithMessage("密码长度不能超过 32 个字符")
            .When(x => !string.IsNullOrEmpty(x.Password));

        RuleFor(x => x.MaxDownloads)
            .GreaterThan(0).WithMessage("最大下载次数必须大于 0")
            .LessThanOrEqualTo(10000).WithMessage("最大下载次数不能超过 10000")
            .When(x => x.MaxDownloads.HasValue);
    }
}

/// <summary>
/// 创建批量分享请求验证器
/// </summary>
public class CreateBatchShareRequestValidator : AbstractValidator<CreateBatchShareRequest>
{
    public CreateBatchShareRequestValidator()
    {
        RuleFor(x => x.FileIds)
            .NotEmpty().WithMessage("请选择要分享的文件")
            .Must(ids => ids is null || ids.Count <= 100).WithMessage("单次最多分享 100 个文件");

        RuleFor(x => x.ExpiresAt)
            .GreaterThan(DateTime.UtcNow).WithMessage("过期时间必须大于当前时间")
            .When(x => x.ExpiresAt.HasValue);

        RuleFor(x => x.Password)
            .MinimumLength(4).WithMessage("密码长度至少 4 个字符")
            .MaximumLength(32).WithMessage("密码长度不能超过 32 个字符")
            .When(x => !string.IsNullOrEmpty(x.Password));

        RuleFor(x => x.MaxDownloads)
            .GreaterThan(0).WithMessage("最大下载次数必须大于 0")
            .LessThanOrEqualTo(10000).WithMessage("最大下载次数不能超过 10000")
            .When(x => x.MaxDownloads.HasValue);
    }
}

/// <summary>
/// 更新分享请求验证器
/// </summary>
public class UpdateShareRequestValidator : AbstractValidator<UpdateShareRequest>
{
    public UpdateShareRequestValidator()
    {
        RuleFor(x => x.ExpiresAt)
            .GreaterThan(DateTime.UtcNow).WithMessage("过期时间必须大于当前时间")
            .When(x => x.ExpiresAt.HasValue);

        RuleFor(x => x.Password)
            .MinimumLength(4).WithMessage("密码长度至少 4 个字符")
            .MaximumLength(32).WithMessage("密码长度不能超过 32 个字符")
            .When(x => !string.IsNullOrEmpty(x.Password));

        RuleFor(x => x.MaxDownloads)
            .GreaterThan(0).WithMessage("最大下载次数必须大于 0")
            .LessThanOrEqualTo(10000).WithMessage("最大下载次数不能超过 10000")
            .When(x => x.MaxDownloads.HasValue);
    }
}
