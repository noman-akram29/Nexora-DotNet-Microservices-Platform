export interface OrderItem {
  productId: string;
  productName: string;
  quantity: number;
  unitPrice: number;
  totalPrice: number;
}

export interface Order {
  id: string;
  customerName: string;
  customerPhone: string;
  shippingAddress: string;
  totalAmount: number;
  createdAt: string;
  status: string;
  paymentMethod: string;
  items: OrderItem[];
}

export interface OrderFilter {
  pageNumber?: number;
  pageSize?: number;
  searchTerm?: string;
  status?: number;
  fromDate?: string;
  toDate?: string;
  sortBy?: string;
  isDescending?: boolean;
}

export interface CreateOrderItemRequest {
  productId: string;
  productName: string;
  quantity: number;
  unitPrice: number;
}

export interface CreateOrderRequest {
  customerName: string;
  customerPhone: string;
  shippingAddress: string;
  paymentMethod: number;
  shippingFee: number;
  note: string;
  items: CreateOrderItemRequest[];
}
