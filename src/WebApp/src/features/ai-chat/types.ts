export interface ChatProductItem {
  id: string;
  name: string;
  seoName?: string;
  brand?: string;
  category?: string;
  price: number;
  quantity?: number;
  imageUrl?: string;
  description?: string;
}

export interface ChatOrderItem {
  order_id: number;
  order_number: string;
  date?: string;
  status: string;
  payment_status?: string;
  total: number;
  item_count: number;
  first_item_name?: string;
  first_item_image?: string | null;
}

export interface ChatMessage {
  id: string;
  sender: 'user' | 'assistant';
  text: string;
  timestamp: string;
  isError?: boolean;
  imagePreviewUrl?: string;
  products?: ChatProductItem[];
  orders?: ChatOrderItem[];
}

export interface QuickPrompt {
  label: string;
  prompt: string;
}
