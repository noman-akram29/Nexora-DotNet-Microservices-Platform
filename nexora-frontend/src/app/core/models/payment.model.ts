export interface Payment {
  id: string;
  orderId: string;
  customerId: string | null;
  method: string;
  status: string;
  amount: number;
  gatewayTransactionId?: string | null;
  paymentUrl?: string | null;
  failureReason?: string | null;
  refundedAmount: number;
  refundedAt?: string | null;
  paidAt?: string | null;
  createdAt: string;
  updatedAt: string;
}

export interface PaymentFilter {
  pageNumber?: number;
  pageSize?: number;
  orderId?: string;
  customerId?: string;
  method?: string;
  status?: string;
  sortBy?: string;
  isDescending?: boolean;
}
