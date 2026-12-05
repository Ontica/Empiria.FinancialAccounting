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

  /// <summary>Processes a payment provision transaction and generates the corresponding voucher
  /// movements based on the applicable accounting rules.</summary>
  internal sealed class PaymentProvisionProcessor {

    internal AccountingRuleProcessingResult Process(
        FinancialTransaction transaction,
        AccountingGuide guide) {

      Assertion.Require(transaction, nameof(transaction));
      Assertion.Require(guide, nameof(guide));

      var result = new AccountingRuleProcessingResult();

      var entryProcessor = new AccountingRuleEntryProcessor();

      FixedList<JsonObject> budgetEntries = GetBudgetEntries(transaction);

      foreach (JsonObject budgetEntry in budgetEntries) {

        var context = new AccountingRuleContext(transaction, budgetEntry);

        AccountingRule rule = FindRule(guide, context, result);

        if (rule == null) {
          continue;
        }

        entryProcessor.Process(rule, context, result);
      }

      return result;
    }

    #region Helpers

    private AccountingRule FindRule(AccountingGuide guide,
                                    AccountingRuleContext context,
                                    AccountingRuleProcessingResult result) {

      string budgetAccountCode =
          context.Entry.Get<string>("budgetAccountCode");

      string classification =
          context.Entry.Get("accountingClassificationUID", string.Empty);

      var candidates = guide.Rules.FindAll(
          x => x.SelectorValues.Contains(budgetAccountCode));

      // Validate the conditions supported by this processor.
      foreach (AccountingRule candidate in candidates) {

        JsonObject conditions = candidate.Conditions;

        if (conditions == null || !conditions.HasItems) {
          continue;
        }

        if (!conditions.Contains("accountingClassificationUID") ||
            conditions.ToDictionary().Count != 1 ||
            !conditions.HasValue("accountingClassificationUID")) {

          result.AddPendingItem(
              $"La regla '{candidate.Code}' tiene condiciones " +
              $"no admitidas para la partida '{budgetAccountCode}'.");

          return null;
        }
      }

      if (!string.IsNullOrWhiteSpace(classification)) {

        var specialized = candidates.FindAll(x =>
            x.Conditions != null &&
            x.Conditions.HasItems &&
            x.Conditions.Get<string>("accountingClassificationUID") ==
                classification);

        if (specialized.Count == 1) {
          return specialized[0];
        }

        if (specialized.Count > 1) {
          result.AddPendingItem(
              $"Existen varias reglas para la partida " +
              $"'{budgetAccountCode}' y la clasificación " +
              $"'{classification}'.");
        } else {
          result.AddPendingItem(
              $"No existe una regla para la partida " +
              $"'{budgetAccountCode}' y la clasificación " +
              $"'{classification}'.");
        }

        return null;
      }

      var ordinary = candidates.FindAll(
          x => x.Conditions == null || !x.Conditions.HasItems);

      if (ordinary.Count == 1) {
        return ordinary[0];
      }

      if (ordinary.Count > 1) {
        result.AddPendingItem(
            $"Existen varias reglas ordinarias para la partida " +
            $"'{budgetAccountCode}'.");
      } else {
        result.AddPendingItem(
            $"No existe una regla ordinaria para la partida " +
            $"'{budgetAccountCode}'.");
      }

      return null;
    }

    private FixedList<JsonObject> GetBudgetEntries(FinancialTransaction transaction) {

      return transaction.Payload.GetFixedList<JsonObject>("entries");
    }

    #endregion Helpers

  }  // class PaymentProvisionProcessor

}  // namespace Empiria.FinancialAccounting.AccountingRules
