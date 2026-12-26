import { Injectable, Pipe, PipeTransform, inject } from '@angular/core';

export type Lang = 'en' | 'ar';
const KEY = 'smartflow.lang';

/** English only needs overrides; everything else is humanized from the key (sellingPrice -> Selling price). */
const EN: Record<string, string> = {
  sku: 'SKU', noData: 'Nothing here yet', signIn: 'Sign in', signOut: 'Sign out',
  forbiddenText: 'Your role does not have access to this page.',
  notFoundText: 'That page does not exist.',
  deleteMessage: 'Delete "{name}"? This cannot be undone.',
  loadError: 'Could not load data. Check your connection and try again.',
  saved: 'Saved', deleted: 'Deleted', done: 'Done',
  minValue: 'Must be at least {min}', maxLength: 'At most {max} characters',
  required: 'This field is required', demoAccounts: 'Demo accounts - password Pass123!',
  invalidLogin: 'Email or password is incorrect.',
  poNumber: 'PO number', soNumber: 'Order number',
};

const AR: Record<string, string> = {
  smartflow: 'سمارت فلو', dashboard: 'لوحة التحكم', catalog: 'الكتالوج', products: 'المنتجات', categories: 'التصنيفات', units: 'وحدات القياس',
  inventory: 'المخزون', stock: 'أرصدة المخزون', warehouses: 'المخازن', purchasing: 'المشتريات', suppliers: 'الموردون', purchaseOrders: 'أوامر الشراء',
  sales: 'المبيعات', customers: 'العملاء', salesOrders: 'أوامر البيع', finance: 'المالية', invoices: 'الفواتير', payments: 'المدفوعات', expenses: 'المصروفات',
  reports: 'التقارير', administration: 'الإدارة', users: 'المستخدمون', auditLogs: 'سجل العمليات',
  product: 'منتج', category: 'تصنيف', unit: 'وحدة', warehouse: 'مخزن', supplier: 'مورد', customer: 'عميل', invoice: 'فاتورة', payment: 'دفعة', expense: 'مصروف',
  purchaseOrder: 'أمر شراء', salesOrder: 'أمر بيع',
  name: 'الاسم', sku: 'رمز المنتج (SKU)', barcode: 'الباركود', description: 'الوصف', categoryName: 'التصنيف', unitName: 'الوحدة', categoryId: 'التصنيف', unitId: 'الوحدة',
  purchasePrice: 'سعر الشراء', sellingPrice: 'سعر البيع', minimumStock: 'الحد الأدنى للمخزون', isActive: 'نشط', symbol: 'الرمز', location: 'الموقع',
  email: 'البريد الإلكتروني', phone: 'الهاتف', address: 'العنوان', number: 'الرقم', supplierName: 'المورد', customerName: 'العميل', orderDate: 'تاريخ الأمر',
  total: 'الإجمالي', status: 'الحالة', amount: 'المبلغ', method: 'طريقة الدفع', date: 'التاريخ', paymentDate: 'تاريخ الدفع', invoiceId: 'الفاتورة', invoiceNumber: 'رقم الفاتورة',
  balance: 'المتبقي', paid: 'المدفوع', issueDate: 'تاريخ الإصدار', fullName: 'الاسم الكامل', roles: 'الأدوار', userName: 'المستخدم', action: 'العملية', entityName: 'الكيان',
  entityId: 'معرّف الكيان', createdAt: 'التاريخ', quantity: 'الكمية', reservedQuantity: 'المحجوز', available: 'المتاح', warehouseName: 'المخزن', warehouseId: 'المخزن',
  productName: 'المنتج', productId: 'المنتج', reason: 'السبب', fromWarehouseId: 'من مخزن', toWarehouseId: 'إلى مخزن', price: 'السعر', line: 'البند',
  category_: 'الفئة',
  add: 'إضافة', edit: 'تعديل', delete: 'حذف', save: 'حفظ', cancel: 'إلغاء', confirm: 'تأكيد', search: 'بحث', retry: 'إعادة المحاولة', close: 'إغلاق',
  noData: 'لا توجد بيانات بعد', loadError: 'تعذّر تحميل البيانات. تحقق من الاتصال وحاول مرة أخرى.', signIn: 'تسجيل الدخول', signOut: 'تسجيل الخروج',
  password: 'كلمة المرور', welcome: 'مرحبًا', language: 'English', notifications: 'الإشعارات', markAllRead: 'تعليم الكل كمقروء', noNotifications: 'لا توجد إشعارات',
  deleteMessage: 'هل تريد حذف "{name}"؟ لا يمكن التراجع عن ذلك.', saved: 'تم الحفظ', deleted: 'تم الحذف', done: 'تم',
  required: 'هذا الحقل مطلوب', minValue: 'الحد الأدنى {min}', maxLength: 'الحد الأقصى {max} حرفًا', demoAccounts: 'حسابات تجريبية - كلمة المرور Pass123!',
  invalidLogin: 'البريد الإلكتروني أو كلمة المرور غير صحيحة.', forbidden: 'غير مصرّح', forbiddenText: 'دورك الحالي لا يملك صلاحية الوصول لهذه الصفحة.',
  notFound: 'الصفحة غير موجودة', notFoundText: 'هذه الصفحة غير موجودة.', goHome: 'العودة للرئيسية',
  adjustStock: 'تسوية المخزون', transfer: 'تحويل بين المخازن', newOrder: 'أمر جديد', view: 'عرض', approve: 'اعتماد', reject: 'رفض', submit: 'إرسال للاعتماد',
  receive: 'استلام', confirmOrder: 'تأكيد الأمر', cancelOrder: 'إلغاء الأمر', subtotal: 'المجموع الفرعي', discountPercent: 'الخصم %', taxPercent: 'الضريبة %',
  discount: 'الخصم', tax: 'الضريبة', lines: 'البنود', addLine: 'إضافة بند', from: 'من', to: 'إلى', exportCsv: 'تصدير CSV', allWarehouses: 'كل المخازن', allStatuses: 'كل الحالات',
  lowOnly: 'المنخفض فقط', totalRevenue: 'إجمالي الإيرادات', totalPurchases: 'إجمالي المشتريات', grossProfit: 'مجمل الربح', pendingApprovals: 'بانتظار الاعتماد',
  lowStock: 'مخزون منخفض', outstanding: 'أرصدة مستحقة', monthlyTrend: 'الإيرادات والمشتريات شهريًا', recentActivity: 'آخر العمليات', revenue: 'الإيرادات',
  purchases: 'المشتريات', cost: 'التكلفة', profit: 'الربح', orders: 'الأوامر', items: 'الأصناف', value: 'القيمة', salesReport: 'تقرير المبيعات', inventoryReport: 'تقرير المخزون',
  inventoryValue: 'قيمة المخزون', allGood: 'كل الأصناف فوق الحد الأدنى', minimum: 'الحد الأدنى', orderTotals: 'ملخص الأمر', partner: 'الطرف',
  Draft: 'مسودة', PendingApproval: 'بانتظار الاعتماد', Approved: 'معتمد', Rejected: 'مرفوض', Received: 'تم الاستلام', Confirmed: 'مؤكد', Cancelled: 'ملغي',
  Completed: 'مكتمل', Open: 'مفتوحة', PartiallyPaid: 'مدفوعة جزئيًا', Paid: 'مدفوعة', Cash: 'نقدًا', Card: 'بطاقة', BankTransfer: 'تحويل بنكي',
  poNumber: 'رقم أمر الشراء', soNumber: 'رقم أمر البيع', Admin: 'مدير النظام', Manager: 'مدير', SalesEmployee: 'موظف مبيعات', InventoryEmployee: 'موظف مخزون', Accountant: 'محاسب',
};

function humanize(key: string): string {
  const s = key.replace(/([a-z0-9])([A-Z])/g, '$1 $2').replace(/[-_.]+/g, ' ').trim().toLowerCase();
  return s.charAt(0).toUpperCase() + s.slice(1);
}

@Injectable({ providedIn: 'root' })
export class I18n {
  readonly lang: Lang = localStorage.getItem(KEY) === 'ar' ? 'ar' : 'en';
  readonly dir: 'ltr' | 'rtl' = this.lang === 'ar' ? 'rtl' : 'ltr';

  constructor() {
    document.documentElement.lang = this.lang;
    document.documentElement.dir = this.dir;
  }

  /** Language is applied at startup (so CDK overlays pick up the direction), hence the reload. */
  toggle(): void {
    localStorage.setItem(KEY, this.lang === 'ar' ? 'en' : 'ar');
    location.reload();
  }

  t(key: string, params?: Record<string, string | number>): string {
    let s = (this.lang === 'ar' ? AR[key] : undefined) ?? EN[key] ?? humanize(key);
    if (params) for (const [k, v] of Object.entries(params)) s = s.replaceAll(`{${k}}`, String(v));
    return s;
  }
}

@Pipe({ name: 'translate' })
export class TranslatePipe implements PipeTransform {
  private readonly i18n = inject(I18n);
  transform(key: unknown, params?: Record<string, string | number>): string {
    return typeof key === 'string' ? this.i18n.t(key, params) : String(key ?? '');
  }
}
