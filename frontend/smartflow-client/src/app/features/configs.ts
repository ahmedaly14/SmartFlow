import { Column, Field, OrdersConfig, ResourceConfig } from '../core/models';

const req = (f: Field): Field => ({ ...f, required: true });
const text = (key: string, label = key): Field => ({ key, label, type: 'text' });
const money = (key: string): Field => ({ key, label: key, type: 'number', min: 0, required: true });
const contact = [text('email'), text('phone'), text('address')];
const col = (key: string, type?: Column['type'], sortable = true): Column => ({ key, label: key, type, sortable });

export const PRODUCTS: ResourceConfig = {
  title: 'products', singular: 'product', path: 'products', permission: 'products',
  columns: [col('sku'), col('name'), col('categoryName'), col('unitName'), col('purchasePrice', 'money'), col('sellingPrice', 'money'), col('minimumStock', 'number')],
  fields: [
    { ...req(text('name')), maxLength: 120 }, { ...req(text('sku')), maxLength: 50 }, text('barcode'),
    { key: 'categoryId', label: 'categoryId', type: 'select', required: true, lookup: { path: 'categories' } },
    { key: 'unitId', label: 'unitId', type: 'select', lookup: { path: 'units' } },
    money('purchasePrice'), money('sellingPrice'), money('minimumStock'),
    { key: 'description', label: 'description', type: 'textarea' },
  ],
};
export const CATEGORIES: ResourceConfig = {
  title: 'categories', singular: 'category', path: 'categories', permission: 'categories',
  columns: [col('name'), col('description'), col('isActive', 'bool')],
  fields: [{ ...req(text('name')), maxLength: 80 }, { key: 'description', label: 'description', type: 'textarea' }, { key: 'isActive', label: 'isActive', type: 'checkbox', default: true }],
};
export const UNITS: ResourceConfig = {
  title: 'units', singular: 'unit', path: 'units', permission: 'units',
  columns: [col('name'), col('symbol'), col('isActive', 'bool')],
  fields: [{ ...req(text('name')), maxLength: 50 }, { ...req(text('symbol')), maxLength: 10 }, { key: 'isActive', label: 'isActive', type: 'checkbox', default: true }],
};
export const WAREHOUSES: ResourceConfig = {
  title: 'warehouses', singular: 'warehouse', path: 'warehouses', permission: 'warehouses',
  columns: [col('name'), col('location'), col('isActive', 'bool')],
  fields: [req(text('name')), text('location'), { key: 'isActive', label: 'isActive', type: 'checkbox', default: true }],
};
export const SUPPLIERS: ResourceConfig = {
  title: 'suppliers', singular: 'supplier', path: 'suppliers', permission: 'suppliers',
  columns: [col('name'), col('email'), col('phone'), col('address')], fields: [req(text('name')), ...contact],
};
export const CUSTOMERS: ResourceConfig = {
  title: 'customers', singular: 'customer', path: 'customers', permission: 'customers',
  columns: [col('name'), col('email'), col('phone'), col('address')], fields: [req(text('name')), ...contact],
};
export const INVOICES: ResourceConfig = {
  title: 'invoices', singular: 'invoice', path: 'invoices', permission: 'invoices', canCreate: false, canEdit: false, canDelete: false,
  columns: [col('number'), col('customerName'), col('issueDate', 'date'), col('total', 'money'), col('paid', 'money'), col('balance', 'money'), col('status', 'status')], fields: [],
};
export const PAYMENTS: ResourceConfig = {
  title: 'payments', singular: 'payment', path: 'payments', permission: 'payments', canEdit: false, canDelete: false,
  columns: [col('paymentDate', 'datetime'), col('invoiceNumber'), col('amount', 'money'), col('method', 'status')],
  fields: [
    { key: 'invoiceId', label: 'invoiceId', type: 'select', required: true, lookup: { path: 'invoices', label: 'number' } },
    { key: 'amount', label: 'amount', type: 'number', required: true, min: 0.01 },
    { key: 'method', label: 'method', type: 'select', required: true, default: 'Cash', options: ['Cash', 'Card', 'BankTransfer'].map(v => ({ value: v, label: v })) },
  ],
};
export const EXPENSES: ResourceConfig = {
  title: 'expenses', singular: 'expense', path: 'expenses', permission: 'expenses',
  columns: [col('date', 'date'), col('description'), col('category'), col('amount', 'money')],
  fields: [req(text('description')), { key: 'category', label: 'category', type: 'select', required: true, options: ['Rent', 'Utilities', 'Salaries', 'Shipping', 'Maintenance'].map(v => ({ value: v, label: v })) }, { key: 'amount', label: 'amount', type: 'number', required: true, min: 0.01 }, { key: 'date', label: 'date', type: 'date', default: new Date().toISOString().slice(0, 10) }],
};
export const USERS: ResourceConfig = {
  title: 'users', singular: 'user', path: 'users', permission: 'users', canCreate: false, canEdit: false, canDelete: false,
  columns: [col('fullName'), col('email'), col('roles', 'text', false), col('isActive', 'bool')], fields: [],
};
export const AUDIT: ResourceConfig = {
  title: 'auditLogs', singular: 'auditLogs', path: 'audit-logs', permission: 'audit', canCreate: false, canEdit: false, canDelete: false,
  columns: [col('createdAt', 'datetime'), col('userName'), col('action'), col('entityName'), col('entityId', 'text', false)], fields: [],
};

export const PURCHASE_ORDERS: OrdersConfig = {
  title: 'purchaseOrders', singular: 'purchaseOrder', path: 'purchase-orders', permission: 'purchasing',
  partnerField: 'supplierId', partnerPath: 'suppliers', partnerLabel: 'supplier', priceField: 'unitCost', productPriceKey: 'purchasePrice',
  statuses: ['Draft', 'PendingApproval', 'Approved', 'Rejected', 'Received'],
  actions: [
    { label: 'submit', suffix: 'submit', statuses: ['Draft'], permission: 'purchasing.write', icon: 'send' },
    { label: 'approve', suffix: 'approve', statuses: ['PendingApproval'], permission: 'purchasing.approve', icon: 'check', confirm: true },
    { label: 'reject', suffix: 'reject', statuses: ['PendingApproval'], permission: 'purchasing.approve', icon: 'close', confirm: true, danger: true },
    { label: 'receive', suffix: 'receive', statuses: ['Approved'], permission: 'purchasing.receive', icon: 'inventory', prompt: [{ key: 'warehouseId', label: 'warehouse', type: 'select', required: true, lookup: { path: 'warehouses' } }] },
  ],
};
export const SALES_ORDERS: OrdersConfig = {
  title: 'salesOrders', singular: 'salesOrder', path: 'sales-orders', permission: 'sales',
  partnerField: 'customerId', partnerPath: 'customers', partnerLabel: 'customer', priceField: 'unitPrice', productPriceKey: 'sellingPrice',
  statuses: ['PendingApproval', 'Confirmed', 'Completed', 'Cancelled'],
  actions: [
    { label: 'confirmOrder', suffix: 'confirm', statuses: ['PendingApproval'], permission: 'sales.approve', icon: 'check', confirm: true },
    { label: 'cancelOrder', suffix: 'cancel', statuses: ['PendingApproval', 'Confirmed'], permission: 'sales.approve', icon: 'block', confirm: true, danger: true },
  ],
};
