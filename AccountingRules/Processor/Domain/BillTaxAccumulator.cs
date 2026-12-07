/* Empiria Financial *****************************************************************************************
*                                                                                                            *
*  Module   : Financial Accounting Rules                   Component : Domain Layer                          *
*  Assembly : FinancialAccounting.AccountingRules.dll      Pattern   : Service provider                      *
*  Type     : BillTaxAccumulator                           License   : Please read LICENSE.txt file          *
*                                                                                                            *
*  Summary  : Accumulates bill taxes by accounting account.                                                  *
*                                                                                                            *
************************* Copyright(c) La Vía Óntica SC, Ontica LLC and contributors. All rights reserved. **/

using System;
using System.Linq;
using System.Collections.Generic;

namespace Empiria.FinancialAccounting.AccountingRules {

  /// <summary>Accumulates bill taxes by accounting account.</summary>
  internal sealed class BillTaxAccumulator {

    private readonly BillTaxAccountResolver _resolver;

    private readonly Dictionary<string, decimal> _withholdings = new Dictionary<string, decimal>();

    private decimal _transferredVat;

    internal BillTaxAccumulator(AccountingGuideAccounts accounts) {

      _resolver = new BillTaxAccountResolver(accounts);
    }


    internal decimal TransferredVat {
      get {
        return Math.Round(_transferredVat, 2);
      }
    }


    internal decimal TotalWithholdings {
      get {
        return Withholdings.Sum(x => x.Value);
      }
    }


    internal FixedList<KeyValuePair<string, decimal>> Withholdings {
      get {
        return _withholdings.OrderBy(x => x.Key)
                            .Select(x => new KeyValuePair<string, decimal>(x.Key, Math.Round(x.Value, 2)))
                            .ToFixedList();
      }
    }


    internal void Add(BillTaxAmounts taxes,
                      AccountingRuleProcessingResult result) {

      _transferredVat += taxes.TransferredVat;

      if (taxes.WithheldIsr != 0m) {

        string accountNo = _resolver.ResolveIsrWithholdingAccount(taxes, result);

        AddWithholding(accountNo, taxes.WithheldIsr);
      }

      if (taxes.WithheldVat != 0m) {

        string accountNo = _resolver.ResolveVatWithholdingAccount(taxes, result);

        AddWithholding(accountNo, taxes.WithheldVat);
      }
    }


    #region Helpers

    private void AddWithholding(string accountNo, decimal amount) {

      if (string.IsNullOrWhiteSpace(accountNo)) {
        return;
      }

      if (!_withholdings.ContainsKey(accountNo)) {

        _withholdings.Add(accountNo, 0m);
      }

      _withholdings[accountNo] += amount;
    }

    #endregion Helpers

  }  // class BillTaxAccumulator

}  // namespace Empiria.FinancialAccounting.AccountingRules
