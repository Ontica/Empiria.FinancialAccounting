/* Empiria Financial *****************************************************************************************
*                                                                                                            *
*  Module   : Financial Accounting Rules                   Component : Domain Layer                          *
*  Assembly : FinancialAccounting.AccountingRules.dll      Pattern   : Information holder                    *
*  Type     : BillTaxAccountResolver                       License   : Please read LICENSE.txt file          *
*                                                                                                            *
*  Summary  : Resolves accounting accounts for bill taxes.                                                   *
*                                                                                                            *
************************* Copyright(c) La Vía Óntica SC, Ontica LLC and contributors. All rights reserved. **/

namespace Empiria.FinancialAccounting.AccountingRules {

  /// <summary>Resolves accounting accounts for bill taxes.</summary>
  internal sealed class BillTaxAccountResolver {

    private readonly AccountingGuideAccounts _accounts;

    internal BillTaxAccountResolver(AccountingGuideAccounts accounts) {

      Assertion.Require(accounts, nameof(accounts));

      _accounts = accounts;
    }


    internal string ResolveIsrWithholdingAccount(BillTaxAmounts taxes,
                                                 AccountingRuleProcessingResult result) {

      if (taxes.WithheldIsr == 0m) {
        return string.Empty;
      }

      if (taxes.IssuerFiscalRegimeCode == "626") {

        return ResolveAccount(_accounts.IsrResicoWithholdingAccount, "RESICO ISR withholding", result);
      }

      result.AddPendingItem($"ISR withholding account cannot be determined for issuer " +
                            $"fiscal regime '{taxes.IssuerFiscalRegimeCode}'.");

      return string.Empty;
    }


    internal string ResolveVatWithholdingAccount(BillTaxAmounts taxes,
                                                 AccountingRuleProcessingResult result) {

      if (taxes.WithheldVat == 0m) {
        return string.Empty;
      }

      return ResolveAccount(_accounts.VatWithholdingAccount, "VAT withholding", result);
    }


    #region Helpers

    private string ResolveAccount(string accountNo,
                                  string description,
                                  AccountingRuleProcessingResult result) {

      if (string.IsNullOrWhiteSpace(accountNo)) {

        result.AddPendingItem($"No accounting account configured for {description}.");

        return string.Empty;
      }

      return accountNo;
    }

    #endregion Helpers

  }  // class BillTaxAccountResolver

}  // namespace Empiria.FinancialAccounting.AccountingRules

