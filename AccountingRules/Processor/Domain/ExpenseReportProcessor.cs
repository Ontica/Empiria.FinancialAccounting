/* Empiria Financial *****************************************************************************************
*                                                                                                            *
*  Module   : Financial Accounting Rules                   Component : Domain Layer                          *
*  Assembly : FinancialAccounting.AccountingRules.dll      Pattern   : Service provider                      *
*  Type     : ExpenseReportProcessor                       License   : Please read LICENSE.txt file          *
*                                                                                                            *
*  Summary  : Processes an expense report financial transaction using the applicable accounting rule.        *
*                                                                                                            *
************************* Copyright(c) La Vía Óntica SC, Ontica LLC and contributors. All rights reserved. **/

using System;
using System.Linq;

using Empiria.Json;
using Empiria.StateEnums;

using Empiria.FinancialAccounting.Transactions;
using Empiria.FinancialAccounting.Vouchers.Adapters;

namespace Empiria.FinancialAccounting.AccountingRules {

  /// <summary>Processes expense report financial transactions.</summary>
  internal sealed class ExpenseReportProcessor {

    internal AccountingRuleProcessingResult Process(FinancialTransaction transaction) {

      Assertion.Require(transaction, nameof(transaction));

      var result = new AccountingRuleProcessingResult();

      var context = new AccountingRuleContext(transaction);

      if (!ValidateTransaction(context, result)) {
        return result;
      }

      var guide = AccountingGuide.ParseWithCode(
          transaction.TransactionType.Key);

      BillTaxAccumulator taxes = ResolveTaxes(guide, transaction, result);

      if (result.HasPendingItems) {
        return result;
      }

      if (!ValidateSettlementAmount(transaction, taxes, result)) {
        return result;
      }

      AccountingRule settlementRule = FindRule(guide, context, result);

      if (settlementRule.IsEmptyInstance) {
        return result;
      }

      ProcessExpenses(transaction, result);

      if (result.HasPendingItems) {
        return result;
      }

      ProcessTaxes(guide, transaction, taxes, result);

      if (result.HasPendingItems) {
        return result;
      }

      new AccountingRuleEntryProcessor().Process(
          settlementRule, context, result);

      if (result.HasPendingItems) {
        return result;
      }

      ProcessRefund(guide, context, result);

      return result;
    }

    #region Helpers

    private void AddTaxMovement(
    FinancialTransaction transaction,
    AccountingRuleProcessingResult result,
    string accountNo,
    string subledgerAccountNo,
    decimal debitAmount,
    decimal creditAmount) {

      JsonObject payload = transaction.Payload;

      result.AddMovement(new VoucherMovementFields {

        LedgerAccountNo = accountNo,
        SubledgerAccountNo = subledgerAccountNo,
        ResponsibilityAreaCode = payload.Get<string>("orgUnitCode"),
        BudgetAccountCode = string.Empty,
        BudgetControlNo = string.Empty,
        CurrencyISOCode = payload.Get<string>("currencyISOCode"),
        ExchangeRate = payload.Get<decimal>("exchangeRate"),
        Concept = transaction.Description,
        DebitAmount = debitAmount,
        CreditAmount = creditAmount
      });
    }


    private AccountingRule FindRefundRule(AccountingGuide guide,
                                          AccountingRuleContext context,
                                          AccountingRuleProcessingResult result) {

      JsonObject payload = context.Transaction.Payload;

      string debtorType = payload.Get<string>("debtorType");
      string expenseType = payload.Get<string>("expenseType");
      string officeType = payload.Get<string>("refundOfficeType");

      DateTime applicationDate = context.Transaction.ApplicationDate.Date;

      var candidates = guide.Rules.FindAll(x => x.Status == EntityStatus.Active &&
                                                x.StartDate.Date <= applicationDate &&
                                                x.EndDate.Date >= applicationDate &&
                                                x.SelectorValues.Contains("MN_REFUND"));

      foreach (AccountingRule candidate in candidates) {

        JsonObject conditions = candidate.Conditions;

        if (conditions.ItemsCount != 3 ||
            !conditions.HasValue("debtorType") ||
            !conditions.HasValue("expenseType") ||
            !conditions.HasValue("refundOfficeType")) {

          result.AddPendingItem($"Accounting rule '{candidate.Code}' has unsupported conditions.");

          return AccountingRule.Empty;
        }
      }

      var matching = candidates.FindAll(x => x.Conditions.Get<string>("debtorType") == debtorType &&
                                             x.Conditions.Get<string>("expenseType") == expenseType &&
                                             x.Conditions.Get<string>("refundOfficeType") == officeType);

      if (matching.Count == 1) {
        return matching[0];
      }

      string description = $"Currency=MN, DebtorType={debtorType}, " +
                           $"ExpenseType={expenseType}, OfficeType={officeType}.";

      if (matching.Count == 0) {

        result.AddPendingItem($"No expense refund accounting rule found. {description}");

      } else {

        result.AddPendingItem($"Multiple expense refund accounting rules found. {description}");
      }

      return AccountingRule.Empty;
    }


    private AccountingRule FindRule(AccountingGuide guide,
                                    AccountingRuleContext context,
                                    AccountingRuleProcessingResult result) {

      JsonObject payload = context.Transaction.Payload;

      string debtorType = payload.Get<string>("debtorType");
      string expenseType = payload.Get<string>("expenseType");

      DateTime applicationDate = context.Transaction.ApplicationDate.Date;

      var candidates = guide.Rules.FindAll(x => x.Status == EntityStatus.Active &&
                                                x.StartDate.Date <= applicationDate &&
                                                x.EndDate.Date >= applicationDate &&
                                                x.SelectorValues.Contains("MN"));

      foreach (AccountingRule candidate in candidates) {

        JsonObject conditions = candidate.Conditions;

        if (conditions.ItemsCount != 2 ||
            !conditions.HasValue("debtorType") ||
            !conditions.HasValue("expenseType")) {

          result.AddPendingItem($"Accounting rule '{candidate.Code}' has unsupported conditions.");

          return AccountingRule.Empty;
        }
      }

      var matching = candidates.FindAll(x => x.Conditions.Get<string>("debtorType") == debtorType &&
                                             x.Conditions.Get<string>("expenseType") == expenseType);

      if (matching.Count == 1) {
        return matching[0];
      }

      string description = $"Currency=MN, DebtorType={debtorType}, ExpenseType={expenseType}.";

      if (matching.Count == 0) {

        result.AddPendingItem($"No expense report accounting rule found. {description}");

      } else {

        result.AddPendingItem($"Multiple expense report accounting rules found. {description}");
      }

      return AccountingRule.Empty;
    }


    private void ProcessExpenses(FinancialTransaction transaction,
                                 AccountingRuleProcessingResult result) {

      var guide = AccountingGuide.ParseWithCode("PROVISION_DE_PAGO");

      var resolver = new BudgetAccountingRuleResolver();

      var entryProcessor = new AccountingRuleEntryProcessor();

      var entries = transaction.Payload.GetFixedList<JsonObject>("entries");

      foreach (JsonObject entry in entries) {

        var context = new AccountingRuleContext(transaction, entry);

        AccountingRule rule = resolver.Resolve(guide, context, result);

        if (rule.IsEmptyInstance) {
          continue;
        }

        var expenseEntries = rule.Entries.FindAll(x => x.RoleCode == "EXPENSE");

        if (expenseEntries.Any(x => x.SubledgerAccountSource == "PayeeSubledgerAccountNo") &&
                                   !transaction.Payload.HasValue("payeeSubledgerAccountNo")) {

          result.AddPendingItem($"Expense report for accounting rule '{rule.Code}' " +
                                $"requires a payee subledger account.");

          continue;
        }

        entryProcessor.ProcessByRole(rule, "EXPENSE", context, result);
      }
    }


    private void ProcessRefund(AccountingGuide guide,
                               AccountingRuleContext context,
                               AccountingRuleProcessingResult result) {

      decimal refundAmount = context.Transaction.Payload.Get("refundAmount", 0m);

      if (refundAmount == 0m) {
        return;
      }

      AccountingRule rule = FindRefundRule(guide, context, result);

      if (rule.IsEmptyInstance) {
        return;
      }

      new AccountingRuleEntryProcessor().Process(rule, context, result);
    }


    private void ProcessTaxes(AccountingGuide guide,
                              FinancialTransaction transaction,
                              BillTaxAccumulator taxes,
                              AccountingRuleProcessingResult result) {

      AccountingGuideAccounts accounts = guide.Accounts;

      if (taxes.TransferredVat > 0m) {

        if (string.IsNullOrWhiteSpace(accounts.VatCreditableAccount) ||
            string.IsNullOrWhiteSpace(accounts.VatSubledgerAccount)) {

          result.AddPendingItem("The creditable VAT accounting account and " +
                                "subledger account are required.");

          return;
        }

        AddTaxMovement(transaction, result,
                       accounts.VatCreditableAccount,
                       accounts.VatSubledgerAccount,
                       taxes.TransferredVat, 0m);
      }

      foreach (var withholding in taxes.Withholdings) {

        AddTaxMovement(transaction, result,
                       withholding.Key,
                       string.Empty,
                       0m, withholding.Value);
      }
    }


    private BillTaxAccumulator ResolveTaxes(AccountingGuide guide,
                                            FinancialTransaction transaction,
                                            AccountingRuleProcessingResult result) {

      var accumulator = new BillTaxAccumulator(guide.Accounts);

      var bills = transaction.Payload.GetFixedList<JsonObject>("bills");

      foreach (JsonObject bill in bills) {

        string categoryCode = bill.Get<string>("billCategoryCode");

        if (categoryCode != "BILL-CFDI-FE") {

          result.AddPendingItem($"Expense report bill category '{categoryCode}' is not supported yet.");

          continue;
        }

        var taxEntries = bill.GetFixedList<JsonObject>("taxes");

        foreach (JsonObject tax in taxEntries) {

          decimal amount = tax.Get<decimal>("amount");

          if (amount == 0m) {
            continue;
          }

          string code = tax.Get<string>("taxCode");
          string method = tax.Get<string>("taxMethod");

          bool supported = (code == "002" && method == "Traslado") ||
                           (code == "002" && method == "Retencion") ||
                           (code == "001" && method == "Retencion");

          if (!supported || amount < 0m) {

            result.AddPendingItem($"Unsupported expense report tax. " +
                                  $"Code={code}, Method={method}, Amount={amount}.");
          }
        }

        if (result.HasPendingItems) {
          return accumulator;
        }

        accumulator.Add(new BillTaxAmounts(bill), result);
      }

      return accumulator;
    }


    private bool ValidateSettlementAmount(FinancialTransaction transaction,
                                          BillTaxAccumulator taxes,
                                          AccountingRuleProcessingResult result) {

      JsonObject payload = transaction.Payload;

      var entries = payload.GetFixedList<JsonObject>("entries");

      decimal expenseAmount = entries.Sum(x => x.Get<decimal>("amount"));

      decimal expectedTotal = expenseAmount + taxes.TransferredVat - taxes.TotalWithholdings;

      decimal total = payload.Get<decimal>("total");

      if (expectedTotal != total) {

        result.AddPendingItem($"Expense report amounts do not match. " +
                              $"Expenses={expenseAmount}, " +
                              $"VAT={taxes.TransferredVat}, " +
                              $"Withholdings={taxes.TotalWithholdings}, " +
                              $"Expected={expectedTotal}, Total={total}.");
      }

      return !result.HasPendingItems;
    }


    private bool ValidateTransaction(AccountingRuleContext context,
                                     AccountingRuleProcessingResult result) {

      JsonObject payload = context.Transaction.Payload;

      if (!payload.HasValue("debtorSubledgerAccountNo")) {

        result.AddPendingItem("The debtor subledger account is required.");
      }

      if (!payload.HasValue("debtorType")) {

        result.AddPendingItem("The debtor type is required.");
      }

      if (!payload.HasValue("expenseType")) {

        result.AddPendingItem("The expense type is required.");
      }

      if (!payload.HasValue("orgUnitCode")) {

        result.AddPendingItem("The transaction organizational unit is required.");
      }

      string currencyISOCode = payload.Get("currencyISOCode", string.Empty);

      if (currencyISOCode != "MXN") {

        result.AddPendingItem("Only expense reports in MXN are supported.");
      }

      decimal exchangeRate = payload.Get("exchangeRate", 0m);

      if (exchangeRate != 1m) {

        result.AddPendingItem("The exchange rate must be one for MXN transactions.");
      }

      decimal advanceAmount = payload.Get("advanceAmount", 0m);
      decimal total = payload.Get("total", 0m);
      decimal refundAmount = payload.Get("refundAmount", 0m);

      if (advanceAmount <= 0m || total <= 0m) {

        result.AddPendingItem("Advance and settlement amounts must be greater than zero.");
      }

      if (refundAmount < 0m) {

        result.AddPendingItem("The refund amount cannot be negative.");
      }

      if (total > advanceAmount) {

        result.AddPendingItem("Expense reports with reimbursements are not supported yet.");
      }

      if (advanceAmount != total + refundAmount) {

        result.AddPendingItem("The advance amount does not match the expense report total " +
                              "plus the refund amount.");
      }

      if (refundAmount > 0m) {

        string officeType = payload.Get("refundOfficeType", string.Empty);

        if (officeType != "Central" && officeType != "Promotion") {

          result.AddPendingItem($"Unsupported refund office type '{officeType}'.");
        }
      }

      var entries = payload.GetFixedList<JsonObject>("entries");

      if (entries.Count == 0) {

        result.AddPendingItem("The expense report has no budget entries.");
      }

      if (entries.Any(x => x.Get("amount", 0m) <= 0m)) {

        result.AddPendingItem("Budget entry amounts must be greater than zero.");
      }

      return !result.HasPendingItems;
    }

    #endregion Helpers

  }  // class ExpenseReportProcessor

}  // namespace Empiria.FinancialAccounting.AccountingRules
