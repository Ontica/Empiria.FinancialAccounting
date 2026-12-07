/* Empiria Financial *****************************************************************************************
*                                                                                                            *
*  Module   : Financial Accounting Rules                   Component : Domain Layer                          *
*  Assembly : FinancialAccounting.AccountingRules.dll      Pattern   : Information holder                    *
*  Type     : BillTaxAmounts                               License   : Please read LICENSE.txt file          *
*                                                                                                            *
*  Summary  : Holds tax amounts associated with a bill.                                                      *
*                                                                                                            *
************************* Copyright(c) La Vía Óntica SC, Ontica LLC and contributors. All rights reserved. **/

using System.Linq;

using Empiria.Json;

namespace Empiria.FinancialAccounting.AccountingRules {

  /// <summary>Holds tax amounts associated with a bill.</summary>
  internal sealed class BillTaxAmounts {

    private readonly FixedList<JsonObject> _taxes;


    internal BillTaxAmounts(JsonObject bill) {

      Assertion.Require(bill, nameof(bill));

      IssuerFiscalRegimeCode = bill.Get("issuerFiscalRegimeCode", string.Empty);

      _taxes = bill.GetFixedList<JsonObject>("taxes");
    }


    internal string IssuerFiscalRegimeCode {
      get;
    }

    internal decimal TransferredVat {
      get {
        return GetAmount("002", "Traslado");
      }
    }


    internal decimal WithheldIsr {
      get {
        return GetAmount("001", "Retencion");
      }
    }


    internal decimal WithheldVat {
      get {
        return GetAmount("002", "Retencion");
      }
    }


    #region Helpers

    private decimal GetAmount(string taxCode, string taxMethod) {

      return _taxes.Where(x => x.Get<string>("taxCode") == taxCode &&
                               x.Get<string>("taxMethod") == taxMethod)
                   .Sum(x => x.Get<decimal>("amount"));
    }

    #endregion Helpers

  }  // class BillTaxAmounts

}  // namespace Empiria.FinancialAccounting.AccountingRules
