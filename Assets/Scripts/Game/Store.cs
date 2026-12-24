using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Purchasing;

namespace RuneTrap
{
    // Google Play Billing through Unity IAP. The phone never gives runes to itself:
    // every purchase goes to our server, the server asks Google, and only then the purchase is closed.
    public class Store
    {
        readonly Online online;
        StoreController store;
        bool started, ready;
        readonly HashSet<string> checking = new HashSet<string>();
        public string Message = "";
        public Action Changed = delegate { };

        public Store(Online online) { this.online = online; }
        public bool Ready { get { return ready && online.Billing; } }

        // Starts when the player opens the shop and the server can check purchases.
        public async void Open()
        {
            if (started || !online.Billing || Application.platform != RuntimePlatform.Android) return;
            started = true;
            try
            {
                store = UnityIAPServices.StoreController();
                store.OnPurchasePending += Check;
                store.OnPurchaseFailed += o => Say(o.FailureReason == PurchaseFailureReason.UserCancelled ? "Purchase cancelled." : "The purchase did not go through. You were not charged.");
                store.OnPurchaseDeferred += o => Say("Waiting for approval. Your runes arrive when the payment is done.");
                store.OnPurchaseConfirmed += o => { };
                store.OnProductsFetched += p => { ready = true; store.FetchPurchases(); Changed(); };
                store.OnProductsFetchFailed += p => Say("The store could not load its prices.");
                store.OnPurchasesFetched += o => { foreach (PendingOrder p in o.PendingOrders) Check(p); };
                store.OnPurchasesFetchFailed += p => { };
                store.OnStoreDisconnected += d => { ready = false; Say("The Play Store is not available right now."); };
                await store.Connect();
                var google = store.GooglePlayStoreExtendedService;
                if (google != null) google.SetObfuscatedAccountId(online.Account["purchaseTag"].Str);       // ties the purchase to this account
                store.FetchProducts(online.Shop["packs"].List.Select(p => new ProductDefinition(p["sku"].Str, ProductType.Consumable)).ToList());
            }
            catch (Exception e)
            {
                started = false;
                Debug.LogWarning("Store: " + e.Message);
                Say("The Play Store is not available right now.");
            }
        }

        void Say(string text) { Message = text; Changed(); }

        // The price text comes from Google Play in the player's own currency.
        public string Price(string sku)
        {
            Product p = ready ? store.GetProductById(sku) : null;
            return p != null && p.availableToPurchase ? p.metadata.localizedPriceString : "";
        }

        public void Buy(string sku)
        {
            Product p = ready ? store.GetProductById(sku) : null;
            if (p == null) { Say("This product is not available."); return; }
            Say("Opening Google Play...");
            store.PurchaseProduct(p);
        }

        // Also called at the next start for a purchase that was paid but not delivered.
        void Check(PendingOrder order)
        {
            string token = order.Info.TransactionID;
            CartItem item = order.CartOrdered.Items().FirstOrDefault();
            if (item == null || string.IsNullOrEmpty(token) || !checking.Add(token)) return;
            Say("Checking your purchase...");
            online.Post("/v1/purchases/google", RuneTrap.Js.Write("sku", item.Product.definition.id, "token", token), j =>
            {
                checking.Remove(token);
                string state = j["state"].Str;
                if (state == "granted") { store.ConfirmPurchase(order); Say("Thank you! Your runes are here."); online.Refresh(); }
                else if (state == "pending") Say("Waiting for the payment. Your runes arrive when it is done.");
                else { store.ConfirmPurchase(order); Say("Google did not confirm this purchase."); }
            }, e => { checking.Remove(token); Say(Online.Words(e) + " Your purchase is safe and will be checked again."); });
        }

        public void Restore() { if (ready) { Say("Looking for unfinished purchases..."); store.FetchPurchases(); online.Refresh(); } }
    }
}
