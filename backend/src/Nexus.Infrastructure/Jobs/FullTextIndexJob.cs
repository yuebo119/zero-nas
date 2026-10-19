using Microsoft.Extensions.Logging;
using Nexus.Core.Interfaces;

namespace Nexus.Infrastructure.Jobs;

/// <summary>
/// 全文索引重建任务 - 每天凌晨 2:30 执行
/// 清空索引后按分页遍历全部未删除文件逐条重建（上传时的增量更新之外的兜底）
/// </summary>
public class FullTextIndexJob(
    IFullTextSearchService fullTextSearchService,
    IFileRepository fileRepository,
    ILogger<FullTextIndexJob> logger)
{
    private const int PageSize = 500;

    private readonly IFullTextSearchService _fullTextSearchService = fullTextSearchService;
    private readonly IFileRepository _fileRepository = fileRepository;
    private readonly ILogger<FullTextIndexJob> _logger = logger;

    /// <summary>
    /// 执行全文索引重建
    /// </summary>
    public async Task<int> ExecuteAsync()
    {
        _logger.LogInformation("开始执行全文索引重建任务");

        _fullTextSearchService.ClearIndex();

        var indexed = 0;
        var page = 1;

        while (true)
        {
            var (items, total) = await _fileRepository.GetAllForIndexingAsync(page, PageSize);
            var fileList = items.ToList();
            if (fileList.Count == 0) break;

            // 图片没有可读文本内容，OCR 文字是其进入全文检索的唯一途径，故按页批量取回
            var ocrTexts = await _fileRepository.GetOcrTextsAsync(
                fileList.Where(f => !f.IsDirectory).Select(f => f.Id));

            foreach (var file in fileList)
            {
                if (file.IsDirectory) continue;
                ocrTexts.TryGetValue(file.Id, out var ocrText);
                _fullTextSearchService.IndexFile(file, ocrText);
                indexed++;
            }

            if (page * PageSize >= total) break;
            page++;
        }

        _logger.LogInformation("全文索引重建完成，共索引 {Count} 个文件", indexed);
        return indexed;
    }
}
