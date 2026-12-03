export interface Customer {
  id: string;
  fullName: string;
  phone: string;
  email: string;
  address: string;
  status: number; // 0 Active, 1 Blocked
  avatarUrl?: string;
  totalSpent: number;
  debtAmount: number;
  createdAt: string;
  updatedAt?: string;
  isDeleted?: boolean;
}

export interface CustomerFilter {
  searchTerm?: string;
  status?: number;
  pageNumber?: number;
  pageSize?: number;
  sortBy?: string;
  isDescending?: boolean;
  includeDeleted?: boolean;
}

export interface CustomerWriteRequest {
  fullName: string;
  phone: string;
  email: string;
  address: string;
  avatarUrl?: string;
}
