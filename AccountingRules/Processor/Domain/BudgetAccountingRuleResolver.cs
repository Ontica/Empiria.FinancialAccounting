/* Empiria Financial *****************************************************************************************
*                                                                                                            *
*  Module   : Financial Accounting Rules                   Component : Domain Layer                          *
*  Assembly : FinancialAccounting.AccountingRules.dll      Pattern   : Service provider                      *
*  Type     : BudgetAccountingRuleResolver                 License   : Please read LICENSE.txt file          *
*                                                                                                            *
*  Summary  : Resolves accounting rules for budget accounts and their accounting classifications.            *
*                                                                                                            *
************************* Copyright(c) La Vía Óntica SC, Ontica LLC and contributors. All rights reserved. **/

using Empiria.Json;

namespace Empiria.FinancialAccounting.AccountingRules {

  /// <summary>Resolves accounting rules for budget accounts and their accounting classifications.</summary>
  internal sealed class BudgetAccountingRuleResolver {

    internal AccountingRule Resolve(AccountingGuide guide,
                                    AccountingRuleContext context,
                                    AccountingRuleProcessingResult result) {

      Assertion.Require(guide, nameof(guide));
      Assertion.Require(context, nameof(context));
      Assertion.Require(result, nameof(result));

      string budgetAccountCode = context.Entry.Get<string>("budgetAccountCode");

      string classification = context.Entry.Get("accountingClassificationUID", string.Empty);

      var candidates = guide.Rules.FindAll(x => x.SelectorValues.Contains(budgetAccountCode));

      // Validate the conditions supported by this resolver.
      foreach (AccountingRule candidate in candidates) {

        JsonObject conditions = candidate.Conditions;

        if (!conditions.HasItems) {
          continue;
        }

        if (!conditions.HasValue("accountingClassificationUID") ||
            conditions.ItemsCount != 1) {

          result.AddPendingItem(
              $"La regla '{candidate.Code}' tiene condiciones " +
              $"no admitidas para la partida '{budgetAccountCode}'.");

          return AccountingRule.Empty;
        }
      }

      if (!string.IsNullOrWhiteSpace(classification)) {

        var specialized = candidates.FindAll(x => x.Conditions.HasItems &&
                                                  x.Conditions.Get<string>("accountingClassificationUID") == classification);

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

        return AccountingRule.Empty;
      }

      var ordinary = candidates.FindAll(x => !x.Conditions.HasItems);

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

      return AccountingRule.Empty;
    }

  }  // class BudgetAccountingRuleResolver

}  // namespace Empiria.FinancialAccounting.AccountingRules
