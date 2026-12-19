import axios from 'axios';

const AI_BASE_URL = import.meta.env.VITE_AI_API_URL || 'http://localhost:8000';

import type { ChatOrderItem, ChatProductItem } from '../types';
import { useAuthStore } from '@/features/auth/stores/authStore';

const buildAuthHeaders = (): Record<string, string> => {
  const token = useAuthStore.getState().accessToken;
  return token
    ? { 'Content-Type': 'application/json', Authorization: `Bearer ${token}` }
    : { 'Content-Type': 'application/json' };
};

export interface ChatPageContext {
  current_product_id?: string;
  current_category?: string;
}

export interface SendMessageResponse {
  reply: string;
  session_id?: string;
  model?: string;
  products?: ChatProductItem[];
  orders?: ChatOrderItem[];
}

export const sendChatMessage = async (
  message: string,
  context?: ChatPageContext,
  sessionId?: string,
): Promise<SendMessageResponse> => {
  try {
    const response = await axios.post<SendMessageResponse>(
      `${AI_BASE_URL}/api/chat`,
      { message, context, session_id: sessionId },
      {
        headers: buildAuthHeaders(),
        timeout: 45000, // 45 seconds for LLM reasoning + catalog tool call
      }
    );

    return response.data;
  } catch (error: any) {
    if (axios.isAxiosError(error)) {
      if (error.code === 'ECONNABORTED') {
        throw new Error('Yêu cầu AI tư vấn bị quá thời gian chờ (timeout). Vui lòng thử lại!');
      }
      if (error.response?.data?.detail) {
        throw new Error(String(error.response.data.detail));
      }
      if (error.message?.includes('Network Error')) {
        throw new Error('Không thể kết nối đến AI Service (cổng 8000). Hãy đảm bảo AI Service đang chạy!');
      }
    }
    throw new Error(error?.message || 'Có lỗi xảy ra khi trò chuyện với trợ lý AI.');
  }
};

export interface StreamDonePayload {
  session_id?: string;
  model?: string;
  products?: ChatProductItem[];
  orders?: ChatOrderItem[];
}

export const streamChatMessage = async (
  message: string,
  context: ChatPageContext | undefined,
  sessionId: string | undefined,
  handlers: {
    onDelta: (text: string) => void;
    onDone?: (payload: StreamDonePayload) => void;
  },
): Promise<void> => {
  const controller = new AbortController();
  const timeoutId = window.setTimeout(() => controller.abort(), 45000);

  try {
    const response = await fetch(`${AI_BASE_URL}/api/chat/stream`, {
      method: 'POST',
      headers: buildAuthHeaders(),
      body: JSON.stringify({ message, context, session_id: sessionId }),
      signal: controller.signal,
    });

    if (!response.ok || !response.body) {
      throw new Error(`Không thể kết nối tới AI Service (${response.status}).`);
    }

    const reader = response.body.getReader();
    const decoder = new TextDecoder('utf-8');
    let buffer = '';

    while (true) {
      const { value, done } = await reader.read();
      if (done) break;
      buffer += decoder.decode(value, { stream: true });

      let sepIndex = buffer.indexOf('\n\n');
      while (sepIndex !== -1) {
        const rawBlock = buffer.slice(0, sepIndex);
        buffer = buffer.slice(sepIndex + 2);

        let eventName = 'message';
        const dataLines: string[] = [];
        for (const line of rawBlock.split(/\r?\n/)) {
          if (line.startsWith('event:')) {
            eventName = line.slice(6).trim();
          } else if (line.startsWith('data:')) {
            dataLines.push(line.slice(5).trim());
          }
        }

        if (dataLines.length > 0) {
          const parsed = JSON.parse(dataLines.join('\n'));
          if (eventName === 'delta' && typeof parsed.text === 'string') {
            handlers.onDelta(parsed.text);
          } else if (eventName === 'done') {
            handlers.onDone?.(parsed as StreamDonePayload);
          } else if (eventName === 'error') {
            throw new Error(parsed.message || 'Có lỗi xảy ra khi trò chuyện với trợ lý AI.');
          }
        }

        sepIndex = buffer.indexOf('\n\n');
      }
    }
  } catch (error: any) {
    if (error?.name === 'AbortError') {
      throw new Error('Yêu cầu AI tư vấn bị quá thời gian chờ (timeout). Vui lòng thử lại!');
    }
    if (error instanceof TypeError && error.message?.toLowerCase().includes('fetch')) {
      throw new Error('Không thể kết nối đến AI Service (cổng 8000). Hãy đảm bảo AI Service đang chạy!');
    }
    throw new Error(error?.message || 'Có lỗi xảy ra khi trò chuyện với trợ lý AI.');
  } finally {
    window.clearTimeout(timeoutId);
  }
};
