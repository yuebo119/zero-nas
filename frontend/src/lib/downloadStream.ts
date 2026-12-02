interface SaveFilePickerWindow extends Window {
  showSaveFilePicker?: (options: { suggestedName: string }) => Promise<{
    createWritable: () => Promise<{
      write: (data: Uint8Array) => Promise<void>;
      close: () => Promise<void>;
      abort: () => Promise<void>;
    }>;
  }>;
}

/** 将下载响应流式写入用户选择的文件，避免把整个 NAS 文件读入浏览器内存。 */
export async function saveResponseToFile(response: Response, suggestedName: string): Promise<'streamed' | 'fallback'> {
  const pickerWindow = typeof window === 'undefined' ? null : window as SaveFilePickerWindow;
  if (!pickerWindow?.showSaveFilePicker || !response.body) {
    return 'fallback';
  }

  const handle = await pickerWindow.showSaveFilePicker({ suggestedName });
  const writable = await handle.createWritable();
  try {
    const reader = response.body.getReader();
    while (true) {
      const { done, value } = await reader.read();
      if (done) break;
      await writable.write(value);
    }
    await writable.close();
    return 'streamed';
  } catch (error) {
    await writable.abort();
    throw error;
  }
}
