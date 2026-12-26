namespace SmartFlow.Domain.Enums;

public enum PurchaseOrderStatus { Draft, PendingApproval, Approved, Rejected, Received }
public enum SalesOrderStatus { PendingApproval, Confirmed, Completed, Cancelled }
public enum InvoiceStatus { Open, PartiallyPaid, Paid, Cancelled }
public enum PaymentMethod { Cash, Card, BankTransfer }
public enum StockTransactionType { PurchaseReceipt, SaleDispatch, AdjustmentIn, AdjustmentOut, TransferIn, TransferOut }
public enum ReservationStatus { Active, Released, Fulfilled }
public enum FinancialTransactionType { Income, Expense }
public enum BackgroundJobStatus { Succeeded, Failed }
