/* Empiria Financial *****************************************************************************************
*                                                                                                            *
*  Module   : Financial Accounting Rules                   Component : Domain Layer                          *
*  Assembly : FinancialAccounting.AccountingRules.dll      Pattern   : Service provider                      *
*  Type     : PaymentProvisionProcessor                    License   : Please read LICENSE.txt file          *
*                                                                                                            *
*  Summary  : Processes a payment provision transaction and generates the corresponding voucher              *
*             movements based on the applicable accounting rules.                                            *
*                                                                                                            *
************************* Copyright(c) La Vía Óntica SC, Ontica LLC and contributors. All rights reserved. **/

using Empiria.Json;

using Empiria.FinancialAccounting.Transactions;

namespace Empiria.FinancialAccounting.AccountingRules {

  /// <summary>Processes a payment provision transaction and generates the corresponding voucher movements.</summary>
  internal sealed class PaymentProvisionProcessor {

    internal AccountingRuleProcessingResult Process(FinancialTransaction transaction,
                                                    AccountingGuide guide) {

      Assertion.Require(transaction, nameof(transaction));
      Assertion.Require(guide, nameof(guide));

      var result = new AccountingRuleProcessingResult();

      var ruleResolver = new BudgetAccountingRuleResolver();
      var entryProcessor = new AccountingRuleEntryProcessor();

      FixedList<JsonObject> budgetEntries = GetBudgetEntries(transaction);

      foreach (JsonObject budgetEntry in budgetEntries) {

        var context = new AccountingRuleContext(transaction, budgetEntry);

        AccountingRule rule = ruleResolver.Resolve(guide, context, result);

        if (rule.IsEmptyInstance) {
          continue;
        }

        entryProcessor.Process(rule, context, result);
      }

      return result;
    }

    #region Helpers

    private FixedList<JsonObject> GetBudgetEntries(FinancialTransaction transaction) {

      return transaction.Payload.GetFixedList<JsonObject>("entries");
    }

    #endregion Helpers

  }  // class PaymentProvisionProcessor

}  // namespace Empiria.FinancialAccounting.AccountingRules

