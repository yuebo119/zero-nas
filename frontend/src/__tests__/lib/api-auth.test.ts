import axios, { AxiosError, CanceledError } from 'axios';
import { api, refreshAuthTokens } from '@/lib/api';

describe('API 认证与取消', () => {
  afterEach(() => jest.restoreAllMocks());

  it('并发刷新应复用同一个请求', async () => {
    let resolve!: (value: { data: { success: boolean; data: { accessToken: string; refreshToken: string; expiresIn: number } } }) => void;
    const post = jest.spyOn(axios, 'post').mockReturnValue(new Promise((r) => { resolve = r; }) as never);

    const first = refreshAuthTokens();
    const second = refreshAuthTokens();
    expect(post).toHaveBeenCalledTimes(1);
    resolve({ data: { success: true, data: { accessToken: 'a', refreshToken: 'r', expiresIn: 60 } } });
    await expect(first).resolves.toEqual({ accessToken: 'a', refreshToken: 'r', expiresIn: 60 });
    await expect(second).resolves.toEqual({ accessToken: 'a', refreshToken: 'r', expiresIn: 60 });
  });

  it('外部刷新成功后等待的 401 请求应继续执行', async () => {
    let resolve!: (value: { data: { success: boolean; data: { accessToken: string; refreshToken: string; expiresIn: number } } }) => void;
    jest.spyOn(axios, 'post').mockReturnValue(new Promise((r) => { resolve = r; }) as never);
    const refresh = refreshAuthTokens();
    let calls = 0;
    const adapter = jest.fn(async (config) => {
      calls++;
      if (calls === 1) {
        throw new AxiosError('unauthorized', 'ERR_BAD_REQUEST', config, undefined, {
          status: 401, statusText: 'Unauthorized', headers: {}, config, data: {},
        });
      }
      return { data: { success: true, data: { ok: true } }, status: 200, statusText: 'OK', headers: {}, config };
    });

    const request = api.get('/protected', { adapter });
    await new Promise((r) => setTimeout(r, 0));
    resolve({ data: { success: true, data: { accessToken: 'a', refreshToken: 'r', expiresIn: 60 } } });
    await refresh;

    await expect(request).resolves.toMatchObject({ data: { success: true, data: { ok: true } } });
    expect(adapter).toHaveBeenCalledTimes(2);
  });

  it('取消错误应原样透传', async () => {
    const canceled = new CanceledError('cancelled');
    const adapter = jest.fn().mockRejectedValue(canceled);

    await expect(api.get('/cancel-test', { adapter })).rejects.toBe(canceled);
    expect(adapter).toHaveBeenCalledTimes(1);
  });
});
