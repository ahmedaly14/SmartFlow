export interface Paged<T> { items: T[]; pageNumber: number; pageSize: number; totalCount: number; totalPages: number; }
export interface ListQuery { pageNumber: number; pageSize: number; search?: string; sortBy?: string; sortDir?: 'asc' | 'desc'; }
export interface AuthUser { id: string; fullName: string; email: string; roles: string[]; permissions: string[]; }
export interface AuthResponse { accessToken: string; refreshToken: string; expiresAt: string; user: AuthUser; }
export interface Option { value: string; label: string; }
export interface AppNotification { id: string; title: string; message: string; isRead: boolean; createdAt: string; }

export type ColumnType = 'text' | 'money' | 'number' | 'bool' | 'date' | 'datetime' | 'status';
export interface Column { key: string; label: string; type?: ColumnType; sortable?: boolean; }
export interface Field {
  key: string; label: string;
  type: 'text' | 'number' | 'date' | 'textarea' | 'select' | 'checkbox';
  required?: boolean; min?: number; max?: number; maxLength?: number; step?: number;
  options?: Option[]; lookup?: { path: string; label?: string }; default?: unknown;
}
export interface ResourceConfig {
  title: string; singular: string; path: string;
  /** permission module, e.g. 'products' => products.read / products.write */
  permission: string;
  columns: Column[]; fields: Field[];
  canCreate?: boolean; canEdit?: boolean; canDelete?: boolean;
}
export interface OrderAction { label: string; suffix: string; statuses: string[]; permission: string; icon: string; confirm?: boolean; prompt?: Field[]; danger?: boolean; }
export interface OrdersConfig {
  title: string; singular: string; path: string; permission: string;
  partnerField: 'supplierId' | 'customerId'; partnerPath: string; partnerLabel: string;
  priceField: 'unitCost' | 'unitPrice'; productPriceKey: 'purchasePrice' | 'sellingPrice';
  statuses: string[]; actions: OrderAction[];
}
