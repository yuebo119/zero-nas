/**
 * parseContentDispositionFileName 单元测试
 *
 * 锁定场景：后端用 ASP.NET Results.File(..., fileName) 输出
 *   attachment; filename=<ASCII 回退>; filename*=UTF-8''<RFC 5987 编码>
 * 中文名的 ASCII 回退是下划线，必须优先取 filename*，否则下载得到 "____.xlsx"。
 */
import { parseContentDispositionFileName } from '@/lib/content-disposition';

describe('parseContentDispositionFileName', () => {
  it('应优先解析 RFC 5987 的 filename*（中文名）', () => {
    const header =
      "attachment; filename=\"____ 2026Q3.xlsx\"; filename*=UTF-8''%E5%AD%A3%E5%BA%A6%E8%B4%A2%E6%8A%A5%202026Q3.xlsx";
    expect(parseContentDispositionFileName(header)).toBe('季度财报 2026Q3.xlsx');
  });

  it('多项目 ZIP 名应还原「等N项」中文', () => {
    const header =
      "attachment; filename=\"____ 2026Q3.xlsx _2_.zip\"; filename*=UTF-8''%E5%AD%A3%E5%BA%A6%E8%B4%A2%E6%8A%A5%202026Q3.xlsx%20%E7%AD%892%E9%A1%B9.zip";
    expect(parseContentDispositionFileName(header)).toBe('季度财报 2026Q3.xlsx 等2项.zip');
  });

  it('纯 ASCII 文件名应走 filename 分支', () => {
    expect(
      parseContentDispositionFileName('attachment; filename=archive.tar.gz')
    ).toBe('archive.tar.gz');
  });

  it('带引号的 ASCII 文件名应去掉引号', () => {
    expect(
      parseContentDispositionFileName('attachment; filename="file with spaces.docx"')
    ).toBe('file with spaces.docx');
  });

  it('缺失或空 header 应返回 null（调用方自行兜底）', () => {
    expect(parseContentDispositionFileName(undefined)).toBeNull();
    expect(parseContentDispositionFileName(null)).toBeNull();
    expect(parseContentDispositionFileName('')).toBeNull();
  });

  it('filename* 编码非法时应回退到 filename 分支', () => {
    const header = 'attachment; filename=fallback.pdf; filename*=UTF-8\'\'%E0%A4%A';
    expect(parseContentDispositionFileName(header)).toBe('fallback.pdf');
  });
});
