
/* Empiria Financial *****************************************************************************************
*                                                                                                            *
*  Module   : Financial Accounting Rules                   Component : Domain Layer                          *
*  Assembly : FinancialAccounting.AccountingRules.dll      Pattern   : Service provider                      *
*  Type     : ExpenseAdvanceProcessor                    License   : Please read LICENSE.txt file            *
*                                                                                                            *
*  Summary  : Processes an expense advance financial transaction using the applicable accounting rule.       *
*                                                                                                            *
************************* Copyright(c) La Vía Óntica SC, Ontica LLC and contributors. All rights reserved. **/

using System;

using Empiria.Json;
using Empiria.StateEnums;

using Empiria.FinancialAccounting.Transactions;

namespace Empiria.FinancialAccounting.AccountingRules {

  /// <summary>Processes an expense advance financial transaction
  /// using the applicable accounting rule.</summary>
  internal sealed class ExpenseAdvanceProcessor {

    internal AccountingRuleProcessingResult Process(FinancialTransaction transaction) {

      Assertion.Require(transaction, nameof(transaction));

      var result = new AccountingRuleProcessingResult();

      var guide = AccountingGuide.ParseWithCode(transaction.TransactionType.Key);

      var context = new AccountingRuleContext(transaction);

      if (!ValidateTransaction(context, result)) {
        return result;
      }

      AccountingRule rule = FindRule(guide, context, result);

      if (rule == null) {
        return result;
      }

      new AccountingRuleEntryProcessor().Process(rule, context, result);

      return result;
    }


    #region Helpers

    private AccountingRule FindRule(AccountingGuide guide,
                                    AccountingRuleContext context,
                                    AccountingRuleProcessingResult result) {

      JsonObject payload = context.Transaction.Payload;

      string currencyISOCode = payload.Get<string>("currencyISOCode");

      string currencySelector = currencyISOCode == "MXN" ? "MN" : "ME";

      string debtorType = payload.Get<string>("debtorType");

      string expenseType = payload.Get<string>("expenseType");

      DateTime applicationDate = context.Transaction.ApplicationDate.Date;

      var candidates = guide.Rules.FindAll(x =>
          x.Status == EntityStatus.Active &&
          x.StartDate.Date <= applicationDate &&
          x.EndDate.Date >= applicationDate &&
          x.SelectorValues.Contains(currencySelector));

      foreach (AccountingRule candidate in candidates) {

        JsonObject conditions = candidate.Conditions;

        if (conditions == null ||
            conditions.ToDictionary().Count != 2 ||
            !conditions.HasValue("debtorType") ||
            !conditions.HasValue("expenseType")) {

          result.AddPendingItem(
              $"Accounting rule '{candidate.Code}' has unsupported conditions.");

          return null;
        }
      }

      var matching = candidates.FindAll(x =>
          x.Conditions.Get<string>("debtorType") == debtorType &&
          x.Conditions.Get<string>("expenseType") == expenseType);

      if (matching.Count == 1) {
        return matching[0];
      }

      string description =
          $"Currency={currencySelector}, " +
          $"DebtorType={debtorType}, " +
          $"ExpenseType={expenseType}.";

      if (matching.Count == 0) {

        result.AddPendingItem(
            $"No expense advance accounting rule found. {description}");

      } else {

        result.AddPendingItem(
            $"Multiple expense advance accounting rules found. {description}");
      }

      return null;
    }


    private bool ValidateTransaction(AccountingRuleContext context,
                                     AccountingRuleProcessingResult result) {

      JsonObject payload = context.Transaction.Payload;

      string debtorSubledgerAccountNo =
          payload.Get("debtorSubledgerAccountNo", string.Empty);

      if (string.IsNullOrWhiteSpace(debtorSubledgerAccountNo)) {

        result.AddPendingItem(
            "The debtor subledger account is required.");
      }

      string currencyISOCode =
          payload.Get("currencyISOCode", string.Empty);

      if (string.IsNullOrWhiteSpace(currencyISOCode)) {

        result.AddPendingItem(
            "The transaction currency is required.");
      }

      string orgUnitCode =
          payload.Get("orgUnitCode", string.Empty);

      if (string.IsNullOrWhiteSpace(orgUnitCode)) {

        result.AddPendingItem(
            "The transaction organizational unit is required.");
      }

      decimal total = payload.Get("total", 0m);

      if (total <= 0m) {

        result.AddPendingItem(
            "The expense advance total must be greater than zero.");
      }

      decimal exchangeRate = payload.Get("exchangeRate", 0m);

      if (exchangeRate <= 0m) {

        result.AddPendingItem(
            "The transaction exchange rate must be greater than zero.");
      }

      string paymentMethodCode =
          payload.Get("paymentMethodCode", string.Empty);

      if (paymentMethodCode != "40") {

        result.AddPendingItem(
            $"Payment method '{paymentMethodCode}' is not supported yet.");
      }

      return !result.HasPendingItems;
    }

    #endregion Helpers

  }  // class ExpenseAdvanceProcessor

}  // namespace Empiria.FinancialAccounting.AccountingRules
