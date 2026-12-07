/* Empiria Financial *****************************************************************************************
*                                                                                                            *
*  Module   : Financial Accounting Rules                   Component : Domain Layer                          *
*  Assembly : FinancialAccounting.AccountingRules.dll      Pattern   : Service provider                      *
*  Type     : AccountingRuleEntryProcessor                 License   : Please read LICENSE.txt file          *
*                                                                                                            *
*  Summary  : Processes accounting rule entries and generates the corresponding voucher movements.           *
*                                                                                                            *
************************* Copyright(c) La Vía Óntica SC, Ontica LLC and contributors. All rights reserved. **/

using System.Linq;

using Empiria.FinancialAccounting.Vouchers;
using Empiria.FinancialAccounting.Vouchers.Adapters;

namespace Empiria.FinancialAccounting.AccountingRules {

  /// <summary>Processes accounting rule entries and generates the corresponding voucher movements.</summary>
  internal sealed class AccountingRuleEntryProcessor {

    internal void Process(AccountingRule rule,
                          AccountingRuleContext context,
                          AccountingRuleProcessingResult result) {

      Assertion.Require(rule, nameof(rule));
      Assertion.Require(context, nameof(context));
      Assertion.Require(result, nameof(result));

      if (!string.IsNullOrWhiteSpace(rule.VoucherTypeCode)) {
        result.SetVoucherTypeCode(rule.VoucherTypeCode);
      }

      ProcessEntries(rule.Entries, context, result);
    }


    #region Helpers

    private VoucherMovementFields CreateMovement(AccountingRuleEntry ruleEntry,
                                                 AccountingRuleContext context) {

      decimal amount = ResolveAmount(ruleEntry.AmountSource, context);

      var movement = new VoucherMovementFields {

        LedgerAccountNo = ruleEntry.StandardAccount.Number,

        SubledgerAccountNo = ResolveString(ruleEntry.SubledgerAccountSource, context),

        ResponsibilityAreaCode = ResolveString(ruleEntry.ResponsibilityAreaSource, context),

        BudgetAccountCode = ResolveString(ruleEntry.SelectorValueSource, context),

        BudgetControlNo = ResolveString(ruleEntry.ControlNoSource, context),

        CurrencyISOCode = context.Transaction.Payload.Get<string>("currencyISOCode"),

        ExchangeRate = context.Transaction.Payload.Get<decimal>("exchangeRate"),

        Concept = context.Transaction.Description
      };

      if (ruleEntry.EntryType == VoucherEntryType.Debit) {
        movement.DebitAmount = amount;
      } else {
        movement.CreditAmount = amount;
      }

      return movement;
    }


    internal void ProcessByRole(AccountingRule rule,
                                string roleCode,
                                AccountingRuleContext context,
                                AccountingRuleProcessingResult result) {

      Assertion.Require(rule, nameof(rule));
      Assertion.Require(roleCode, nameof(roleCode));
      Assertion.Require(context, nameof(context));
      Assertion.Require(result, nameof(result));

      var entries = rule.Entries.FindAll(x => x.RoleCode == roleCode);

      if (entries.Count == 0) {

        result.AddPendingItem(
            $"Accounting rule '{rule.Code}' has no entries " +
            $"with role '{roleCode}'.");

        return;
      }

      ProcessEntries(entries, context, result);
    }


    private void ProcessEntries(FixedList<AccountingRuleEntry> entries,
                                AccountingRuleContext context,
                                AccountingRuleProcessingResult result) {

      foreach (AccountingRuleEntry ruleEntry in entries.OrderBy(x => x.Position)) {

        VoucherMovementFields movement = CreateMovement(ruleEntry, context);

        result.AddMovement(movement);
      }
    }


    private decimal ResolveAmount(string source,
                                  AccountingRuleContext context) {

      switch (source) {

        case "Amount":
          return context.Entry.Get<decimal>("amount");

        case "Total":
          return context.Transaction.Payload.Get<decimal>("total");

        case "RefundAmount":
          return context.Transaction.Payload.Get<decimal>("refundAmount");

        default:
          throw Assertion.EnsureNoReachThisCode(
              $"Unrecognized accounting amount source '{source}'.");
      }
    }


    private string ResolveString(string source, AccountingRuleContext context) {

      if (string.IsNullOrWhiteSpace(source)) {
        return string.Empty;
      }

      switch (source) {

        case "BudgetAccountCode":
          return context.Entry.Get<string>("budgetAccountCode");

        case "BudgetControlNo":
          return context.Entry.Get<string>("budgetControlNo");

        case "AreaCode":
          return context.Entry.Get<string>("orgUnitCode");

        case "OrgUnitCode":
          return context.Transaction.Payload.Get<string>("orgUnitCode");

        case "PayeeSubledgerAccountNo":
          return context.Transaction.Payload.Get<string>("payeeSubledgerAccountNo");

        case "DebtorSubledgerAccountNo":
          return context.Transaction.Payload.Get<string>("debtorSubledgerAccountNo");

        default:
          throw Assertion.EnsureNoReachThisCode(
              $"Unrecognized accounting rule source '{source}'.");
      }
    }

    #endregion Helpers

  }  // class AccountingRuleEntryProcessor

}  // namespace Empiria.FinancialAccounting.AccountingRules
