using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.Core;
using Unity.Services.Authentication;
using UnityEngine;
using UnityEngine.Purchasing;
using UnityEngine.Purchasing.Extension;
using UnityEngine.Events;

public class InAppPurchases : MonoBehaviour
{
    [SerializeField] bool m_UseNative = true;
    [SerializeField] bool m_UseD2C = true;

    PurchasingController m_Controller;
    IPaymentOptionProvider m_PurchaseOptions;
    readonly IRemoteCatalogProvider m_Catalog = new RemoteCatalogProvider();

   [SerializeField] private UnityEvent purchaseHappened;

    async void Start()
    {
        try
        {
            await SetUpAsync();
        }
        catch (Exception e)
        {
            Debug.LogError($"In-App Purchasing setup failed: {e.Message}");
        }
    }

    async Task SetUpAsync()
    {
        await UnityServices.InitializeAsync();

        AuthenticationService.Instance.SignedIn += OnSignedIn;
        AuthenticationService.Instance.SignInFailed += OnSignInFailed;
        AuthenticationService.Instance.SignedOut += OnSignedOut;

        if (!AuthenticationService.Instance.IsSignedIn)
        {
            await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        var storeNames = new List<string>();
        if (m_UseNative)
        {
            storeNames.Add(UnityIAPServices.GetDefaultStore());
        }
        if (m_UseD2C)
        {
            storeNames.Add(PaymentProvider.Name);
        }
        if (storeNames.Count == 0)
        {
            Debug.LogWarning("Enable at least one store.");
            return;
        }
        m_Controller = new PurchasingController(storeNames.ToArray());

        m_Controller.OnStoreDisconnected += OnStoreDisconnected;
        m_Controller.OnProductsFetched += OnProductsFetched;
        m_Controller.OnProductsFetchFailed += OnProductsFetchFailed;
        m_Controller.OnPurchasePending += OnPurchasePending;

        await m_Controller.Connect();
        m_PurchaseOptions = m_Controller.PaymentProvidersExtendedService?.GetPaymentOptionProviderUGUI();

        var result = await m_Catalog.FetchRemoteCatalog();
        if (!result.Success)
        {
            Debug.LogError($"Could not fetch the Remote Catalog: {result.Exception?.Message}");
            return;
        }

        foreach (var storeName in m_Controller.StoreNames)
        {
            m_Controller.FetchProductsWithNoRetries(m_Catalog.GetProducts(storeName), storeName);
        }
    }

    public async void Buy(string catalogListingId)
    {
        if (m_PurchaseOptions != null)
        {
            await m_PurchaseOptions.ShowPurchaseOption(catalogListingId);
            return;
        }

        if (m_Controller != null && m_UseNative)
        {
            m_Controller.PurchaseProduct(catalogListingId, UnityIAPServices.GetDefaultStore());
        }
        else
        {
            Debug.LogWarning($"No way to pay for {catalogListingId}.");
        }
    }

    void OnPurchasePending(string storeName, PendingOrder order)
    {
        purchaseHappened.Invoke();

        m_Controller.ConfirmPurchase(order);
    }

    void OnProductsFetched(string storeName, List<Product> products) =>
        Debug.Log($"{storeName}: {products.Count} products are ready to display.");

    void OnProductsFetchFailed(string storeName, ProductFetchFailed failure) =>
        Debug.LogError($"{storeName}: product fetch failed: {failure.FailureReason}");

    void OnStoreDisconnected(string storeName, StoreConnectionFailureDescription description) =>
        Debug.LogError($"{storeName}: store disconnected: {description.message}");

    void OnSignedIn() => Debug.Log($"Signed in as {AuthenticationService.Instance.PlayerId}.");
    void OnSignInFailed(RequestFailedException e) => Debug.LogError($"Sign-in failed: {e.Message}");
    void OnSignedOut() => Debug.Log("Signed out.");

    void OnDestroy()
    {
        if (m_Controller != null)
        {
            m_Controller.OnStoreDisconnected -= OnStoreDisconnected;
            m_Controller.OnProductsFetched -= OnProductsFetched;
            m_Controller.OnProductsFetchFailed -= OnProductsFetchFailed;
            m_Controller.OnPurchasePending -= OnPurchasePending;
        }

        AuthenticationService.Instance.SignedIn -= OnSignedIn;
        AuthenticationService.Instance.SignInFailed -= OnSignInFailed;
        AuthenticationService.Instance.SignedOut -= OnSignedOut;
    }
}
