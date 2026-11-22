/**
 * 从 HTTP `Content-Disposition` 响应头解析文件名。
 *
 * 后端用 ASP.NET 的 `Results.File(..., fileName)` 输出：
 *   attachment; filename=<ASCII 回退>; filename*=UTF-8''<RFC 5987 百分号编码>
 * 中文名在 ASCII 回退里会变成下划线，所以必须优先取 `filename*`。
 *
 * @param header - 响应头原文；缺失或空时返回 null
 * @returns 解析出的文件名；无法解析时返回 null（调用方自行兜底）
 *
 * @example
 * parseContentDispositionFileName("attachment; filename=a.zip; filename*=UTF-8''%E6%8A%A5%E5%91%8A.xlsx")
 * // => "报告.xlsx"
 */
export function parseContentDispositionFileName(
  header: string | undefined | null
): string | null {
  if (!header) return null;

  // 优先 RFC 5987：filename*=UTF-8''<encoded>
  const extended = header.match(/filename\*\s*=\s*([^;]+)/i);
  if (extended) {
    let value = extended[1].trim();

    // 形如 UTF-8''%E6%8A%A5... 时去掉 charset 与语言段
    const sepIndex = value.indexOf("''");
    if (sepIndex >= 0) value = value.slice(sepIndex + 2);

    try {
      const decoded = decodeURIComponent(value.replace(/^["']|["']$/g, ""));
      if (decoded) return decoded;
    } catch {
      // 编码非法时继续尝试普通 filename 分支
    }
  }

  // 回退：filename="..." 或 filename=...
  const plain = header.match(/filename\s*=\s*("([^"]*)"|([^;]+))/i);
  if (plain) {
    const value = (plain[2] ?? plain[3] ?? "").trim();
    if (value) return value;
  }

  return null;
}
