'use client';

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api } from '@/lib/api';

/** Passkey 凭据（对应后端 PasskeyCredentialDto） */
export interface PasskeyCredential {
  id: string;
  credentialId: string;
  nickname: string | null;
  signCount: number;
  createdAt: string;
  lastUsedAt: string | null;
}

const PASSKEY_KEYS = {
  all: ['passkeys'] as const,
};

// ============ base64url 与 ArrayBuffer 互转（WebAuthn 规范要求） ============

function base64UrlToBuffer(value: string): ArrayBuffer {
  const padded = value.replace(/-/g, '+').replace(/_/g, '/');
  const pad = padded.length % 4 === 0 ? '' : '='.repeat(4 - (padded.length % 4));
  const binary = atob(padded + pad);
  const bytes = new Uint8Array(binary.length);
  for (let i = 0; i < binary.length; i++) {
    bytes[i] = binary.charCodeAt(i);
  }
  return bytes.buffer;
}

function bufferToBase64Url(buffer: ArrayBuffer): string {
  const bytes = new Uint8Array(buffer);
  let binary = '';
  for (const byte of bytes) {
    binary += String.fromCharCode(byte);
  }
  return btoa(binary).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');
}

/** 后端下发的 CredentialCreateOptions（camelCase 由 ASP.NET 序列化） */
interface CredentialCreateOptionsJson {
  challenge: string;
  rp: { id?: string; name: string };
  user: { id: string; name: string; displayName: string };
  pubKeyCredParams: Array<{ type: 'public-key'; alg: number }>;
  timeout?: number;
  excludeCredentials?: Array<{ type: 'public-key'; id: string; transports?: string[] }>;
  authenticatorSelection?: AuthenticatorSelectionCriteria;
  attestation?: AttestationConveyancePreference;
}

/** 后端下发的 AssertionOptions */
interface AssertionOptionsJson {
  challenge: string;
  nexusChallengeId: string;
  timeout?: number;
  rpId?: string;
  allowCredentials?: Array<{ type: 'public-key'; id: string; transports?: string[] }>;
  userVerification?: UserVerificationRequirement;
}

// ============ 查询与变更 ============

/** 我的 Passkey 列表 */
export function usePasskeys() {
  return useQuery({
    queryKey: PASSKEY_KEYS.all,
    queryFn: async (): Promise<PasskeyCredential[]> => {
      const response = await api.get<{ data: PasskeyCredential[] }>('/auth/passkeys');
      return response.data.data ?? [];
    },
  });
}

/** 删除 Passkey */
export function useDeletePasskey() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async (id: string) => {
      await api.delete(`/auth/passkeys/${id}`);
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: PASSKEY_KEYS.all });
    },
  });
}

/**
 * 注册 Passkey（两步 + 调用浏览器 WebAuthn API）
 *
 * 1. POST /register/begin 拿 options
 * 2. navigator.credentials.create() 由认证器生成凭据
 * 3. POST /register/complete 回传 authenticator 响应
 */
export function useRegisterPasskey() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: async (nickname?: string): Promise<PasskeyCredential> => {
      if (!window.PublicKeyCredential) {
        throw new Error('当前浏览器不支持 WebAuthn（Passkey）');
      }

      // 1. begin
      const beginResponse = await api.post<CredentialCreateOptionsJson>('/auth/passkeys/register/begin');
      const options = beginResponse.data;

      // 2. 浏览器创建凭据
      const publicKey: PublicKeyCredentialCreationOptions = {
        challenge: base64UrlToBuffer(options.challenge),
        rp: options.rp,
        user: {
          id: base64UrlToBuffer(options.user.id),
          name: options.user.name,
          displayName: options.user.displayName,
        },
        pubKeyCredParams: options.pubKeyCredParams,
        timeout: options.timeout,
        excludeCredentials: options.excludeCredentials?.map((credential) => ({
          ...credential,
          id: base64UrlToBuffer(credential.id),
          transports: credential.transports as AuthenticatorTransport[] | undefined,
        })),
        authenticatorSelection: options.authenticatorSelection,
        attestation: options.attestation,
      };

      const credential = (await navigator.credentials.create({ publicKey })) as PublicKeyCredential | null;
      if (!credential) {
        throw new Error('认证器未返回凭据');
      }

      const attestation = credential.response as AuthenticatorAttestationResponse;

      // 3. complete（回传的 JSON 形状与后端 AuthenticatorAttestationRawResponse 对齐）
      const clientResponse = {
        id: credential.id,
        rawId: bufferToBase64Url(credential.rawId),
        type: credential.type,
        response: {
          attestationObject: bufferToBase64Url(attestation.attestationObject),
          clientDataJSON: bufferToBase64Url(attestation.clientDataJSON),
        },
        clientExtensionResults: credential.getClientExtensionResults(),
      };

      const completeResponse = await api.post<{ data: PasskeyCredential }>(
        `/auth/passkeys/register/complete${nickname ? `?nickname=${encodeURIComponent(nickname)}` : ''}`,
        clientResponse
      );
      return completeResponse.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: PASSKEY_KEYS.all });
    },
  });
}

/**
 * Passkey 免密登录（登录页使用，本 hook 供需要程序化登录的场景复用）
 */
export async function loginWithPasskey(username: string): Promise<{
  accessToken: string;
  refreshToken: string;
}> {
  if (!window.PublicKeyCredential) {
    throw new Error('当前浏览器不支持 WebAuthn（Passkey）');
  }

  // 1. begin
  const beginResponse = await api.post<AssertionOptionsJson>('/auth/passkeys/login/begin', { username });
  const options = beginResponse.data;

  // 2. 浏览器取断言
  const publicKey: PublicKeyCredentialRequestOptions = {
    challenge: base64UrlToBuffer(options.challenge),
    timeout: options.timeout,
    rpId: options.rpId,
    allowCredentials: options.allowCredentials?.map((credential) => ({
      ...credential,
      id: base64UrlToBuffer(credential.id),
      transports: credential.transports as AuthenticatorTransport[] | undefined,
    })),
    userVerification: options.userVerification,
  };

  const assertion = (await navigator.credentials.get({ publicKey })) as PublicKeyCredential | null;
  if (!assertion) {
    throw new Error('认证器未返回断言');
  }

  const assertionResponse = assertion.response as AuthenticatorAssertionResponse;

  // 3. complete
  const clientResponse = {
    id: assertion.id,
    rawId: bufferToBase64Url(assertion.rawId),
    type: assertion.type,
    response: {
      authenticatorData: bufferToBase64Url(assertionResponse.authenticatorData),
      signature: bufferToBase64Url(assertionResponse.signature),
      clientDataJSON: bufferToBase64Url(assertionResponse.clientDataJSON),
      userHandle: assertionResponse.userHandle
        ? bufferToBase64Url(assertionResponse.userHandle)
        : null,
    },
    clientExtensionResults: assertion.getClientExtensionResults(),
  };

  const completeResponse = await api.post<{
    data: { accessToken: string; refreshToken: string };
  }>('/auth/passkeys/login/complete', {
    username,
    clientResponseJson: JSON.stringify(clientResponse),
    challengeId: options.nexusChallengeId,
  });

  return completeResponse.data.data;
}
