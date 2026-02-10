/**
 * ansi-to-html 库的 TypeScript 类型声明
 * 该库将 ANSI 转义序列转换为 HTML
 */
declare module 'ansi-to-html' {
  interface AnsiToHtmlOptions {
    /** 默认前景色（默认 '#FFF'） */
    fg?: string;
    /** 默认背景色（默认 '#000'） */
    bg?: string;
    /** 是否将换行符转换为 <br/>（默认 false） */
    newline?: boolean;
    /** 是否转义 XML/HTML 实体（默认 false） */
    escapeXML?: boolean;
    /** 是否启用流模式，跨调用保持样式状态（默认 false） */
    stream?: boolean;
    /** 自定义颜色映射，可覆盖特定颜色或整个 ANSI 调色板 */
    colors?: Record<number, string> | string[];
  }

  class AnsiToHtml {
    constructor(options?: AnsiToHtmlOptions);
    /**
     * 将包含 ANSI 转义序列的文本转换为 HTML
     * @param input - 输入文本或文本数组
     * @returns 转换后的 HTML 字符串
     */
    toHtml(input: string | string[]): string;
  }

  export = AnsiToHtml;
}
