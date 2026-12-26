import { HttpErrorResponse, HttpInterceptorFn, HttpRequest, HttpResponse } from '@angular/common/http';
import { Observable, mergeMap, of, throwError, timer } from 'rxjs';
import { environment } from '../../environments/environment';

/**
 * In-memory stand-in for the ASP.NET Core API (same routes, paging contract, status codes and
 * permission rules). Disabled when environment.useMock = false.
 */
type Row = any;
const rw = (...m: string[]) => m.flatMap(x => [`${x}.read`, `${x}.write`]);
const ro = (...m: string[]) => m.map(x => `${x}.read`);
const ROLE_PERMS: Record<string, string[]> = {
  Admin: ['*'],
  Manager: [...ro('products', 'categories', 'units', 'warehouses', 'inventory', 'suppliers', 'customers', 'purchasing', 'sales', 'invoices', 'payments', 'expenses', 'reports', 'audit', 'dashboard'), 'purchasing.write', 'sales.write', 'purchasing.approve', 'sales.approve'],
  SalesEmployee: [...rw('customers', 'sales'), ...ro('products', 'categories', 'units', 'warehouses', 'inventory', 'invoices', 'dashboard')],
  InventoryEmployee: [...rw('products', 'categories', 'units', 'inventory'), ...ro('warehouses', 'suppliers', 'purchasing', 'dashboard'), 'purchasing.receive'],
  Accountant: [...rw('invoices', 'payments', 'expenses'), ...ro('reports', 'sales', 'purchasing', 'customers', 'suppliers', 'dashboard')],
};
const ACTION_PERM: Record<string, string> = { approve: 'approve', reject: 'approve', confirm: 'approve', cancel: 'approve', receive: 'receive', submit: 'write' };
const MODULE: Record<string, string> = { 'purchase-orders': 'purchasing', 'sales-orders': 'sales', 'audit-logs': 'audit' };

let s = 7;
const rnd = () => { s |= 0; s = (s + 0x6d2b79f5) | 0; let t = Math.imul(s ^ (s >>> 15), 1 | s); t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t; return ((t ^ (t >>> 14)) >>> 0) / 4294967296; };
const pick = <T>(a: T[]): T => a[Math.floor(rnd() * a.length)];
const int = (a: number, b: number) => a + Math.floor(rnd() * (b - a + 1));
const uid = () => crypto.randomUUID();
const daysAgo = (n: number) => new Date(Date.now() - n * 86400000).toISOString();
const round = (n: number) => Math.round(n * 100) / 100;

function calc(lines: Row[], priceKey: string, discount = 0, tax = 0) {
  const subtotal = round(lines.reduce((t, l) => t + l.quantity * l[priceKey], 0));
  const discountAmount = round(subtotal * discount / 100);
  const taxAmount = round((subtotal - discountAmount) * tax / 100);
  return { subtotal, discountAmount, taxAmount, total: round(subtotal - discountAmount + taxAmount) };
}

const db: Record<string, Row[]> = seed();
let poSeq = 1000 + db['purchase-orders'].length;
let soSeq = 5000 + db['sales-orders'].length;
let invSeq = 9000 + db['invoices'].length;

function seed(): Record<string, Row[]> {
  const categories = ['Electronics', 'Office Supplies', 'Furniture', 'Networking', 'Accessories', 'Packaging'].map(name => ({ id: uid(), name, description: `${name} products`, isActive: true }));
  const units = [['Piece', 'PCS'], ['Kilogram', 'KG'], ['Meter', 'M'], ['Box', 'BOX']].map(([name, symbol]) => ({ id: uid(), name, symbol, description: null, isActive: true }));
  const base: [string, number][] = [['Wireless Mouse', 4], ['Mechanical Keyboard', 4], ['27" Monitor', 0], ['USB-C Hub', 4], ['Laptop Stand', 4], ['Webcam HD', 0], ['Ethernet Cable 5m', 3], ['Wi-Fi Router', 3], ['Network Switch 8-port', 3], ['Office Chair', 2], ['Standing Desk', 2], ['Desk Lamp', 2], ['A4 Paper Box', 1], ['Stapler', 1], ['Whiteboard Markers', 1], ['Packing Tape', 5], ['Bubble Wrap Roll', 5], ['Cardboard Box M', 5], ['Laptop Sleeve', 4], ['Headset', 0]];
  const products = base.map(([name, ci], i) => {
    const purchasePrice = int(30, 400); const unit = units[ci === 3 ? 2 : ci === 1 || ci === 5 ? 3 : 0];
    return { id: uid(), name, sku: `PRD-${String(i + 1).padStart(3, '0')}`, barcode: `62200${100000 + i * 37}`, description: null, categoryId: categories[ci].id, categoryName: categories[ci].name, unitId: unit.id, unitName: unit.name, purchasePrice, sellingPrice: round(purchasePrice * 1.35), minimumStock: int(10, 30), isActive: true };
  });
  const warehouses = [['Cairo Central', 'Cairo'], ['Alexandria Port', 'Alexandria'], ['Delta Depot', 'Gharbia']].map(([name, location]) => ({ id: uid(), name, location, isActive: true }));
  const stock = warehouses.flatMap(w => products.map(p => ({ id: uid(), productId: p.id, warehouseId: w.id, quantity: rnd() < 0.15 ? int(0, 8) : int(25, 140), reservedQuantity: rnd() < 0.3 ? int(1, 6) : 0 })));
  const suppliers = ['Nile Tech Supplies', 'Delta Office Trading', 'Pyramid Electronics', 'Al-Amal Packaging', 'Cairo Furniture Co.', 'Red Sea Networks'].map((name, i) => ({ id: uid(), name, email: `sales${i + 1}@${name.split(' ')[0].toLowerCase().replace(/[^a-z]/g, '')}.example`, phone: `010${int(10000000, 99999999)}`, address: 'Egypt' }));
  const customers = ['Al-Noor Stores', 'Horus Retail', 'Sinai Offices', 'Giza Digital Mart', 'Mansoura Computers', 'Luxor Stationery', 'Aswan Trading', 'Fayoum Tech Hub'].map((name, i) => ({ id: uid(), name, email: `buy${i + 1}@${name.split(' ')[0].toLowerCase().replace(/[^a-z]/g, '')}.example`, phone: `011${int(10000000, 99999999)}`, address: 'Egypt' }));
  const lines = (priceKey: string, priceProp: string) => Array.from({ length: int(1, 3) }, () => { const p = pick(products); return { productId: p.id, productName: p.name, sku: p.sku, quantity: int(2, 20), [priceKey]: (p as Row)[priceProp], unitCost: p.purchasePrice }; });
  const poStatuses = ['Draft', 'PendingApproval', 'PendingApproval', 'Approved', 'Rejected', 'Received', 'Received', 'Approved'];
  const purchaseOrders = poStatuses.map((status, i) => { const sup = pick(suppliers); const l = lines('unitCost', 'purchasePrice'); return { id: uid(), number: `PO-${1000 + i}`, supplierId: sup.id, supplierName: sup.name, orderDate: daysAgo(70 - i * 8), status, lines: l, discountPercent: 0, taxPercent: 14, ...calc(l, 'unitCost', 0, 14) }; });
  const soStatuses = ['PendingApproval', 'PendingApproval', 'Confirmed', 'Confirmed', 'Completed', 'Completed', 'Completed', 'Cancelled', 'Completed', 'Confirmed'];
  const salesOrders = soStatuses.map((status, i) => { const c = pick(customers); const l = lines('unitPrice', 'sellingPrice'); return { id: uid(), number: `SO-${5000 + i}`, customerId: c.id, customerName: c.name, orderDate: daysAgo(80 - i * 8), status, lines: l, discountPercent: i % 3 === 0 ? 5 : 0, taxPercent: 14, ...calc(l, 'unitPrice', i % 3 === 0 ? 5 : 0, 14) }; });
  const invoices = salesOrders.filter(o => o.status === 'Confirmed' || o.status === 'Completed').map((o, i) => {
    const paid = o.status === 'Completed' ? o.total : i % 2 ? round(o.total * 0.4) : 0;
    return { id: uid(), number: `INV-${9000 + i}`, salesOrderId: o.id, customerId: o.customerId, customerName: o.customerName, issueDate: o.orderDate, total: o.total, paid, balance: round(o.total - paid), status: paid >= o.total ? 'Paid' : paid > 0 ? 'PartiallyPaid' : 'Open' };
  });
  const payments = invoices.filter(i => i.paid > 0).map(i => ({ id: uid(), invoiceId: i.id, invoiceNumber: i.number, amount: i.paid, method: pick(['Cash', 'Card', 'BankTransfer']), paymentDate: daysAgo(int(1, 40)) }));
  const expenses = ['Rent', 'Utilities', 'Salaries', 'Shipping', 'Maintenance', 'Utilities', 'Rent', 'Shipping'].map((category, i) => ({ id: uid(), description: `${category} — month ${i + 1}`, amount: int(900, 12000), date: daysAgo(i * 12), category }));
  const mk = (fullName: string, email: string, role: string) => ({ id: uid(), fullName, email, password: 'Pass123!', roles: [role], permissions: ROLE_PERMS[role], isActive: true });
  const users = [mk('Admin User', 'admin@smartflow.com', 'Admin'), mk('Mona Manager', 'manager@smartflow.com', 'Manager'), mk('Sami Sales', 'sales@smartflow.com', 'SalesEmployee'), mk('Ines Inventory', 'inventory@smartflow.com', 'InventoryEmployee'), mk('Adel Accountant', 'accountant@smartflow.com', 'Accountant')];
  const notifications = [['Low stock', 'Wireless Mouse is below its minimum in Cairo Central.'], ['Approval needed', 'PO-1001 is waiting for manager approval.'], ['Payment received', 'INV-9001 was partially paid.'], ['Order confirmed', 'SO-5002 was confirmed and invoiced.']].map(([title, message], i) => ({ id: uid(), title, message, isRead: i > 1, createdAt: daysAgo(i) }));
  const auditLogs = Array.from({ length: 14 }, (_, i) => ({ id: uid(), userName: pick(users).fullName, action: pick(['Created', 'Updated', 'Approved', 'Received', 'Adjusted stock']), entityName: pick(['Product', 'PurchaseOrder', 'SalesOrder', 'Payment', 'Stock']), entityId: uid().slice(0, 8), createdAt: daysAgo(i * 0.7) }));
  return { categories, units, products, warehouses, stock, suppliers, customers, 'purchase-orders': purchaseOrders, 'sales-orders': salesOrders, invoices, payments, expenses, users, notifications, 'audit-logs': auditLogs };
}

const reply = (body: unknown, status = 200): Observable<any> => timer(200).pipe(mergeMap(() => of(new HttpResponse({ status, body }))));
const fail = (status: number, title: string, errors?: Record<string, string[]>): Observable<any> =>
  timer(200).pipe(mergeMap(() => throwError(() => new HttpErrorResponse({ status, error: { title, detail: title, status, errors } }))));

function paged(rows: Row[], q: URLSearchParams) {
  const search = (q.get('search') ?? '').toLowerCase();
  let r = search ? rows.filter(x => Object.values(x).some(v => typeof v === 'string' && v.toLowerCase().includes(search))) : rows;
  const sortBy = q.get('sortBy');
  if (sortBy) { const d = q.get('sortDir') === 'desc' ? -1 : 1; r = [...r].sort((a, b) => (a[sortBy] > b[sortBy] ? 1 : a[sortBy] < b[sortBy] ? -1 : 0) * d); }
  const size = Number(q.get('pageSize') ?? 10), page = Number(q.get('pageNumber') ?? 1);
  return { items: r.slice((page - 1) * size, page * size), pageNumber: page, pageSize: size, totalCount: r.length, totalPages: Math.max(1, Math.ceil(r.length / size)) };
}
const strip = ({ password, ...rest }: Row) => rest;
const stockView = (r: Row) => { const p = db['products'].find(x => x.id === r.productId); const w = db['warehouses'].find(x => x.id === r.warehouseId); return { ...r, productName: p?.name, sku: p?.sku, warehouseName: w?.name, minimumStock: p?.minimumStock ?? 0, available: r.quantity - r.reservedQuantity }; };
const audit = (user: Row, action: string, entityName: string, entityId: string) => db['audit-logs'].unshift({ id: uid(), userName: user.fullName, action, entityName, entityId: String(entityId).slice(0, 8), createdAt: new Date().toISOString() });
const available = (productId: string) => db['stock'].filter(r => r.productId === productId).reduce((t, r) => t + r.quantity - r.reservedQuantity, 0);

function allocate(line: Row): boolean {
  let need = line.quantity; line.allocations = [];
  for (const r of db['stock'].filter(x => x.productId === line.productId).sort((a, b) => (b.quantity - b.reservedQuantity) - (a.quantity - a.reservedQuantity))) {
    const take = Math.min(need, r.quantity - r.reservedQuantity);
    if (take > 0) { r.reservedQuantity += take; line.allocations.push({ stockId: r.id, qty: take }); need -= take; }
    if (need === 0) break;
  }
  return need === 0;
}
function release(order: Row, deduct: boolean) {
  for (const l of order.lines) for (const a of l.allocations ?? []) { const r = db['stock'].find(x => x.id === a.stockId); if (r) { r.reservedQuantity -= a.qty; if (deduct) r.quantity -= a.qty; } }
}

function validate(res: string, b: Row, id?: string): Record<string, string[]> | null {
  const e: Record<string, string[]> = {};
  const add = (k: string, m: string) => (e[k] ??= []).push(m);
  if ('name' in b && !String(b.name ?? '').trim()) add('name', 'Name is required.');
  if (res === 'products') {
    if (!b.sku) add('sku', 'SKU is required.');
    else if (db['products'].some(p => p.sku.toLowerCase() === String(b.sku).toLowerCase() && p.id !== id)) add('sku', 'SKU already exists.');
    if (!db['categories'].some(c => c.id === b.categoryId)) add('categoryId', 'Select a valid category.');
    if (b.sellingPrice < b.purchasePrice) add('sellingPrice', 'Selling price is below the purchase price.');
  }
  if ((res === 'categories' || res === 'units') && db[res].some(c => c.name.toLowerCase() === String(b.name).toLowerCase() && c.id !== id)) add('name', 'Name already exists.');
  return Object.keys(e).length ? e : null;
}
function enrich(res: string, row: Row) {
  if (res === 'products') { row.categoryName = db['categories'].find(c => c.id === row.categoryId)?.name; row.unitName = db['units'].find(c => c.id === row.unitId)?.name; }
  return row;
}

function dashboard() {
  const so = db['sales-orders'].filter(o => o.status === 'Confirmed' || o.status === 'Completed');
  const po = db['purchase-orders'].filter(o => o.status === 'Approved' || o.status === 'Received');
  const revenue = round(so.reduce((t, o) => t + o.total, 0)), purchases = round(po.reduce((t, o) => t + o.total, 0));
  const cost = so.reduce((t, o) => t + o.lines.reduce((x: number, l: Row) => x + l.quantity * l.unitCost, 0), 0);
  const low = db['stock'].map(stockView).filter(r => r.available <= r.minimumStock).sort((a, b) => a.available - b.available);
  const months = Array.from({ length: 6 }, (_, i) => { const d = new Date(); d.setMonth(d.getMonth() - (5 - i)); return d.toLocaleString('en', { month: 'short' }); });
  return {
    totalRevenue: revenue, totalPurchases: purchases, grossProfit: round(revenue - cost),
    pendingApprovals: db['purchase-orders'].filter(o => o.status === 'PendingApproval').length + db['sales-orders'].filter(o => o.status === 'PendingApproval').length,
    lowStockCount: low.length, outstanding: round(db['invoices'].reduce((t, i) => t + i.balance, 0)),
    monthly: months.map((month, i) => ({ month, revenue: Math.round(revenue / 6 * (0.6 + i * 0.12)), purchases: Math.round(purchases / 6 * (0.7 + ((i * 7) % 5) * 0.1)) })),
    lowStock: low.slice(0, 6).map(r => ({ productName: r.productName, warehouseName: r.warehouseName, available: r.available, minimumStock: r.minimumStock })),
    recentActivity: db['audit-logs'].slice(0, 6),
  };
}

function salesReport(q: URLSearchParams) {
  const from = q.get('from') ? new Date(q.get('from')!).getTime() : 0, to = q.get('to') ? new Date(q.get('to')!).getTime() + 86400000 : Infinity;
  const by = new Map<string, Row>();
  for (const o of db['sales-orders'].filter(x => (x.status === 'Confirmed' || x.status === 'Completed') && +new Date(x.orderDate) >= from && +new Date(x.orderDate) < to)) {
    const k = o.orderDate.slice(0, 10), r = by.get(k) ?? { date: k, orders: 0, revenue: 0, cost: 0, profit: 0 };
    r.orders++; r.revenue = round(r.revenue + o.total); r.cost = round(r.cost + o.lines.reduce((t: number, l: Row) => t + l.quantity * l.unitCost, 0)); r.profit = round(r.revenue - r.cost); by.set(k, r);
  }
  const rows = [...by.values()].sort((a, b) => a.date.localeCompare(b.date));
  return { rows, totals: { orders: rows.reduce((t, r) => t + r.orders, 0), revenue: round(rows.reduce((t, r) => t + r.revenue, 0)), cost: round(rows.reduce((t, r) => t + r.cost, 0)), profit: round(rows.reduce((t, r) => t + r.profit, 0)) } };
}
function inventoryReport() {
  const rows = db['warehouses'].map(w => { const st = db['stock'].filter(r => r.warehouseId === w.id); return { warehouseName: w.name, items: st.length, units: st.reduce((t, r) => t + r.quantity, 0), value: round(st.reduce((t, r) => t + r.quantity * (db['products'].find(p => p.id === r.productId)?.purchasePrice ?? 0), 0)) }; });
  return { rows, totals: { items: rows.reduce((t, r) => t + r.items, 0), units: rows.reduce((t, r) => t + r.units, 0), value: round(rows.reduce((t, r) => t + r.value, 0)) } };
}

export const mockInterceptor: HttpInterceptorFn = (req, next) => {
  if (!environment.useMock || !req.url.startsWith(environment.apiUrl)) return next(req);
  return handle(req);
};

function handle(req: HttpRequest<unknown>): Observable<any> {
  const [path, query = ''] = req.urlWithParams.slice(environment.apiUrl.length + 1).split('?');
  const q = new URLSearchParams(query), parts = path.split('/'), [res, a, b] = parts, m = req.method, body: Row = req.body ?? {};

  if (res === 'auth') {
    if (a === 'login') {
      const u = db['users'].find(x => x.email.toLowerCase() === String(body.email).toLowerCase() && x.password === body.password);
      return u ? reply(tokens(u)) : fail(401, 'Invalid credentials');
    }
    if (a === 'refresh') { const u = db['users'].find(x => `refresh.${x.id}` === body.refreshToken); return u ? reply(tokens(u)) : fail(401, 'Invalid refresh token'); }
    return reply(null, 204);
  }

  const token = req.headers.get('Authorization')?.replace('Bearer ', '') ?? '';
  const user = db['users'].find(x => `mock.${x.id}` === token);
  if (!user) return fail(401, 'Unauthorized');

  if (res !== 'notifications') {
    const mod = MODULE[res] ?? res;
    const need = b ? `${mod}.${ACTION_PERM[b] ?? 'write'}` : m === 'GET' ? `${mod}.read` : `${mod}.write`;
    if (!user.permissions.includes('*') && !user.permissions.includes(need)) return fail(403, 'Forbidden');
  }

  if (res === 'dashboard') return reply(dashboard());
  if (res === 'reports') return reply(a === 'sales' ? salesReport(q) : inventoryReport());

  if (res === 'notifications') {
    if (m === 'GET') return reply(paged([...db['notifications']].sort((x, y) => y.createdAt.localeCompare(x.createdAt)), q));
    if (a === 'read-all') db['notifications'].forEach(n => (n.isRead = true)); else { const n = db['notifications'].find(x => x.id === a); if (n) n.isRead = true; }
    return reply(null, 204);
  }

  if (res === 'inventory') {
    if (a === 'stock') {
      let rows = db['stock'].map(stockView);
      if (q.get('warehouseId')) rows = rows.filter(r => r.warehouseId === q.get('warehouseId'));
      if (q.get('lowOnly') === 'true') rows = rows.filter(r => r.available <= r.minimumStock);
      return reply(paged(rows, q));
    }
    if (a === 'adjustments') {
      let r = db['stock'].find(x => x.productId === body.productId && x.warehouseId === body.warehouseId);
      if (!r) { r = { id: uid(), productId: body.productId, warehouseId: body.warehouseId, quantity: 0, reservedQuantity: 0 }; db['stock'].push(r); }
      if (r.quantity + body.quantity < r.reservedQuantity) return fail(422, 'Validation failed', { quantity: ['Adjustment would drop stock below the reserved quantity.'] });
      r.quantity += body.quantity; audit(user, 'Adjusted stock', 'Stock', r.id);
      return reply(stockView(r), 201);
    }
    if (a === 'transfers') {
      if (body.fromWarehouseId === body.toWarehouseId) return fail(422, 'Validation failed', { toWarehouseId: ['Choose a different destination warehouse.'] });
      const from = db['stock'].find(x => x.productId === body.productId && x.warehouseId === body.fromWarehouseId);
      if (!from || from.quantity - from.reservedQuantity < body.quantity) return fail(409, 'Not enough available stock in the source warehouse.');
      let to = db['stock'].find(x => x.productId === body.productId && x.warehouseId === body.toWarehouseId);
      if (!to) { to = { id: uid(), productId: body.productId, warehouseId: body.toWarehouseId, quantity: 0, reservedQuantity: 0 }; db['stock'].push(to); }
      from.quantity -= body.quantity; to.quantity += body.quantity; audit(user, 'Transferred stock', 'Stock', from.id);
      return reply(null, 201);
    }
  }

  if (res === 'purchase-orders' || res === 'sales-orders') return orders(res, a, b, m, body, q, user);

  if (res === 'payments' && m === 'POST') {
    const inv = db['invoices'].find(i => i.id === body.invoiceId);
    if (!inv) return fail(422, 'Validation failed', { invoiceId: ['Select an invoice.'] });
    if (!(body.amount > 0) || body.amount > inv.balance) return fail(422, 'Validation failed', { amount: [`Amount must be between 0.01 and the remaining balance (${inv.balance}).`] });
    inv.paid = round(inv.paid + body.amount); inv.balance = round(inv.total - inv.paid); inv.status = inv.balance === 0 ? 'Paid' : 'PartiallyPaid';
    if (inv.balance === 0) { const so = db['sales-orders'].find(o => o.id === inv.salesOrderId); if (so && so.status === 'Confirmed') { so.status = 'Completed'; release(so, true); } }
    const p = { id: uid(), invoiceId: inv.id, invoiceNumber: inv.number, amount: body.amount, method: body.method, paymentDate: new Date().toISOString() };
    db['payments'].unshift(p); audit(user, 'Recorded payment', 'Payment', p.id);
    return reply(p, 201);
  }

  const table = db[res];
  if (!table) return fail(404, 'Not found');
  const view = (r: Row) => (res === 'users' ? strip(r) : r);
  if (m === 'GET' && !a) return reply(paged(table.map(view), q));
  if (m === 'GET') { const r = table.find(x => x.id === a); return r ? reply(view(r)) : fail(404, 'Not found'); }
  if (m === 'POST') {
    const errors = validate(res, body); if (errors) return fail(422, 'Validation failed', errors);
    const row = enrich(res, { id: uid(), isActive: true, ...body }); table.unshift(row); audit(user, 'Created', res, row.id);
    return reply(row, 201);
  }
  if (m === 'PUT') {
    const row = table.find(x => x.id === a); if (!row) return fail(404, 'Not found');
    const errors = validate(res, body, a); if (errors) return fail(422, 'Validation failed', errors);
    Object.assign(row, body); enrich(res, row); audit(user, 'Updated', res, row.id);
    return reply(row);
  }
  if (m === 'DELETE') {
    if (res === 'categories' && db['products'].some(p => p.categoryId === a)) return fail(409, 'This category still has products.');
    if (res === 'units' && db['products'].some(p => p.unitId === a)) return fail(409, 'This unit is used by products.');
    if (res === 'warehouses' && db['stock'].some(r => r.warehouseId === a && r.quantity > 0)) return fail(409, 'This warehouse still holds stock.');
    const i = table.findIndex(x => x.id === a); if (i < 0) return fail(404, 'Not found');
    table.splice(i, 1); audit(user, 'Deleted', res, a); return reply(null, 204);
  }
  return fail(404, 'Not found');
}

function tokens(u: Row) { return { accessToken: `mock.${u.id}`, refreshToken: `refresh.${u.id}`, expiresAt: new Date(Date.now() + 15 * 60000).toISOString(), user: strip(u) }; }

function orders(res: string, id: string | undefined, action: string | undefined, m: string, body: Row, q: URLSearchParams, user: Row) {
  const isPo = res === 'purchase-orders', table = db[res], priceKey = isPo ? 'unitCost' : 'unitPrice';
  if (m === 'GET' && !id) { let rows = table; if (q.get('status')) rows = rows.filter(r => r.status === q.get('status')); return reply(paged(rows.map(r => ({ ...r, partnerName: isPo ? r.supplierName : r.customerName })), q)); }
  if (m === 'GET') { const r = table.find(x => x.id === id); return r ? reply(r) : fail(404, 'Not found'); }
  if (m === 'POST' && !action) {
    const partner = db[isPo ? 'suppliers' : 'customers'].find(x => x.id === body[isPo ? 'supplierId' : 'customerId']);
    if (!partner) return fail(422, 'Validation failed', { partnerId: ['Select a ' + (isPo ? 'supplier' : 'customer') + '.'] });
    if (!body.lines?.length || body.lines.some((l: Row) => !(l.quantity > 0))) return fail(422, 'Validation failed', { lines: ['Add at least one line with a quantity above zero.'] });
    const lines = body.lines.map((l: Row) => { const p = db['products'].find(x => x.id === l.productId)!; return { productId: p.id, productName: p.name, sku: p.sku, quantity: l.quantity, [priceKey]: l[priceKey], unitCost: p.purchasePrice }; });
    if (!isPo) {
      for (const l of lines) if (available(l.productId) < l.quantity) return fail(409, `Insufficient stock for ${l.productName} (available: ${available(l.productId)}).`);
      lines.forEach((l: Row) => allocate(l));
    }
    const n = isPo ? ++poSeq : ++soSeq;
    const row = { id: uid(), number: `${isPo ? 'PO' : 'SO'}-${n}`, [isPo ? 'supplierId' : 'customerId']: partner.id, [isPo ? 'supplierName' : 'customerName']: partner.name, orderDate: new Date().toISOString(), status: isPo ? 'Draft' : 'PendingApproval', lines, discountPercent: body.discountPercent ?? 0, taxPercent: body.taxPercent ?? 0, ...calc(lines, priceKey, body.discountPercent, body.taxPercent) };
    table.unshift(row); audit(user, 'Created', res, row.id);
    return reply(row, 201);
  }
  const o = table.find(x => x.id === id); if (!o) return fail(404, 'Not found');
  const need = (...st: string[]) => (st.includes(o.status) ? null : fail(409, `This action is not allowed while the order is ${o.status}.`));
  const done = (label: string) => { audit(user, label, res, o.id); return reply(o); };
  switch (`${isPo ? 'po' : 'so'}:${action}`) {
    case 'po:submit': return need('Draft') ?? (o.status = 'PendingApproval', done('Submitted'));
    case 'po:approve': return need('PendingApproval') ?? (o.status = 'Approved', done('Approved'));
    case 'po:reject': return need('PendingApproval') ?? (o.status = 'Rejected', done('Rejected'));
    case 'po:receive': {
      const bad = need('Approved'); if (bad) return bad;
      if (!db['warehouses'].some(w => w.id === body.warehouseId)) return fail(422, 'Validation failed', { warehouseId: ['Select a warehouse.'] });
      for (const l of o.lines) { let r = db['stock'].find(x => x.productId === l.productId && x.warehouseId === body.warehouseId); if (!r) { r = { id: uid(), productId: l.productId, warehouseId: body.warehouseId, quantity: 0, reservedQuantity: 0 }; db['stock'].push(r); } r.quantity += l.quantity; }
      o.status = 'Received'; return done('Received');
    }
    case 'so:confirm': {
      const bad = need('PendingApproval'); if (bad) return bad;
      o.status = 'Confirmed';
      db['invoices'].unshift({ id: uid(), number: `INV-${++invSeq}`, salesOrderId: o.id, customerId: o.customerId, customerName: o.customerName, issueDate: new Date().toISOString(), total: o.total, paid: 0, balance: o.total, status: 'Open' });
      return done('Confirmed');
    }
    case 'so:cancel': { const bad = need('PendingApproval', 'Confirmed'); if (bad) return bad; release(o, false); o.status = 'Cancelled'; return done('Cancelled'); }
    default: return fail(404, 'Not found');
  }
}
