import { Routes } from '@angular/router';
import { OrdersConfig, ResourceConfig } from './core/models';
import { authGuard, permissionGuard } from './core/http';
import * as C from './features/configs';

const crud = (path: string, cfg: ResourceConfig) => ({
  path, canActivate: [permissionGuard], data: { permission: `${cfg.permission}.read`, cfg },
  loadComponent: () => import('./shared/crud-page').then(m => m.CrudPage),
});
const orders = (path: string, cfg: OrdersConfig) => ({
  path, canActivate: [permissionGuard], data: { permission: `${cfg.permission}.read`, cfg },
  loadComponent: () => import('./features/orders').then(m => m.OrdersPage),
});

export const routes: Routes = [
  { path: 'login', loadComponent: () => import('./features/login').then(m => m.LoginPage) },
  {
    path: '', canActivate: [authGuard], loadComponent: () => import('./features/shell').then(m => m.Shell),
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
      { path: 'dashboard', canActivate: [permissionGuard], data: { permission: 'dashboard.read' }, loadComponent: () => import('./features/dashboard').then(m => m.DashboardPage) },
      crud('products', C.PRODUCTS), crud('categories', C.CATEGORIES), crud('units', C.UNITS),
      { path: 'inventory', canActivate: [permissionGuard], data: { permission: 'inventory.read' }, loadComponent: () => import('./features/inventory').then(m => m.InventoryPage) },
      crud('warehouses', C.WAREHOUSES), crud('suppliers', C.SUPPLIERS), crud('customers', C.CUSTOMERS),
      orders('purchase-orders', C.PURCHASE_ORDERS), orders('sales-orders', C.SALES_ORDERS),
      crud('invoices', C.INVOICES), crud('payments', C.PAYMENTS), crud('expenses', C.EXPENSES),
      { path: 'reports', canActivate: [permissionGuard], data: { permission: 'reports.read' }, loadComponent: () => import('./features/reports').then(m => m.ReportsPage) },
      crud('users', C.USERS), crud('audit-logs', C.AUDIT),
      { path: 'forbidden', loadComponent: () => import('./features/shell').then(m => m.Message) },
      { path: '**', loadComponent: () => import('./features/shell').then(m => m.Message) },
    ],
  },
];
