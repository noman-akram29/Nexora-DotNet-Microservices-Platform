export interface Product {
  id: string;
  name: string;
  sku?: string;
  description?: string;
  price: number;
  costPrice?: number;
  stockQuantity: number;
  lowStockThreshold?: number;
  unit?: string;
  categoryId?: string;
  categoryName?: string;
  imageUrl?: string;
  status: number; // 0 Active, 1 Discontinued, 2 OutOfStock
  isDeleted?: boolean;
  createdAt?: string;
  updatedAt?: string;
}

export interface ProductFilter {
  searchTerm?: string;
  categoryId?: string;
  status?: number;
  pageNumber?: number;
  pageSize?: number;
  sortBy?: string;
  sortDescending?: boolean;
}

export interface Category {
  id: string;
  name: string;
  description?: string;
  parentId?: string;
  isActive?: boolean;
}

export interface ProductsState {
  items: Product[];
  selectedProduct: Product | null;
  totalCount: number;
  pageNumber: number;
  pageSize: number;
  loading: boolean;
  error: string | null;
}
