/* Empiria Financial *****************************************************************************************
*                                                                                                            *
*  Module   : Financial Accounting Rules                          Component : Services Layer                 *
*  Assembly : FinancialAccounting.AccountingRules.dll             Pattern   : Service class                  *
*  Type     : FinancialTransactionVoucherGenerationServices       License   : Please read LICENSE.txt file   *
*                                                                                                            *
*  Summary  : Services for financial transactions voucher generation using accounting rules.                 *
*                                                                                                            *
************************* Copyright(c) La Vía Óntica SC, Ontica LLC and contributors. All rights reserved. **/

using Empiria.Services;

using Empiria.FinancialAccounting.Transactions;

using Empiria.FinancialAccounting.Vouchers;
using Empiria.FinancialAccounting.Vouchers.Adapters;
using Empiria.FinancialAccounting.Vouchers.UseCases;

namespace Empiria.FinancialAccounting.AccountingRules.Processor.Services {

  /// <summary>Services for financial transactions voucher generation using accounting rules.</summary>
  public class FinancialTransactionVoucherGenerationServices : Service {

    #region Constructors and parsers

    protected FinancialTransactionVoucherGenerationServices() {
      // no-op
    }

    static public FinancialTransactionVoucherGenerationServices ServicesInteractor() {
      return CreateInstance<FinancialTransactionVoucherGenerationServices>();
    }

    #endregion Constructors and parsers

    #region Services

    public int GenerateVoucher(FinancialTransaction transaction) {

      Assertion.Require(transaction, nameof(transaction));

      AccountingRuleProcessingResult processingResult = ProcessTransaction(transaction);

      if (processingResult.HasPendingItems) {
        string message = string.Join(", ", processingResult.PendingItems);

        Assertion.RequireFail(message);
      }

      VoucherCreationFields voucherFields = BuildVoucherCreationFields(transaction, processingResult);

      using (var usecases = VoucherCreationUseCases.UseCaseInteractor()) {

        Voucher voucher = usecases.CreateVoucher(voucherFields);

        return voucher.Id;
      }
    }


    #endregion Services

    #region Helpers

    private VoucherCreationFields BuildVoucherCreationFields(FinancialTransaction transaction,
                                                             AccountingRuleProcessingResult processingResult) {

      var guide = AccountingGuide.ParseWithCode(transaction.TransactionType.Key);

      var orgUnitCode = transaction.Payload.Get<string>("orgUnitCode");

      return new VoucherCreationFields {
        LedgerNo = orgUnitCode.StartsWith("2") ? orgUnitCode.Substring(1, 2) : "09",
        SourceSystemCode = guide.SourceSystemCode,
        OperationTypeCode = guide.OperationTypeCode,
        VoucherTypeCode = EmpiriaString.FirstWithValue(processingResult.VoucherTypeCode,
                                                       guide.VoucherTypeCode),
        OrgUnitCode = orgUnitCode,
        AccountingDate = transaction.ApplicationDate,
        Concept = transaction.Description,
        Movements = processingResult.Movements
      };
    }


    private AccountingRuleProcessingResult ProcessTransaction(FinancialTransaction transaction) {

      switch (transaction.TransactionType.Key) {

        case "PROVISION_DE_PAGO":

          var guide = AccountingGuide.ParseWithCode("PROVISION_DE_PAGO");

          return new PaymentProvisionProcessor().Process(transaction, guide);

        case "PAGO":
          return new PaymentTransactionProcessor().Process(transaction);


        case "GASTOS_POR_COMPROBAR":
          return new ExpenseAdvanceProcessor().Process(transaction);

        case "COMPROBACION_DE_GASTOS":
          return new ExpenseReportProcessor().Process(transaction);

        default:
          throw Assertion.EnsureNoReachThisCode(
              $"Unsupported financial transaction type '{transaction.TransactionType.Key}'.");
      }
    }

    #endregion Helpers

  }  // class FinancialTransactionVoucherGenerationServices

}  // namespace Empiria.FinancialAccounting.AccountingRules.Processor.Services
