mergeInto(LibraryManager.library, (function () {
  var walletManagerObjectName = "WalletManager";

  function sendToUnity(methodName, value) {
    try {
      if (typeof unityInstance !== "undefined" && unityInstance && typeof unityInstance.SendMessage === "function") {
        unityInstance.SendMessage(walletManagerObjectName, methodName, value || "");
        return;
      }

      if (typeof SendMessage === "function") {
        SendMessage(walletManagerObjectName, methodName, value || "");
        return;
      }

      console.error("[wallet.jslib] Unity SendMessage bridge not available.");
    } catch (err) {
      console.error("[wallet.jslib] Failed to send message to Unity:", err);
    }
  }

  async function ensureEthereumProvider() {
    if (typeof window === "undefined" || !window.ethereum) {
      throw new Error("MetaMask provider not found. Install MetaMask in this browser.");
    }

    return window.ethereum;
  }

  async function requestAccount(ethereum) {
    var accounts = await ethereum.request({ method: "eth_requestAccounts" });
    if (!accounts || accounts.length === 0) {
      throw new Error("No wallet account selected.");
    }

    return accounts[0];
  }

  return {
    SetWalletManagerGameObjectWebGL: function (gameObjectNamePtr) {
      var name = UTF8ToString(gameObjectNamePtr);
      if (name && name.length > 0) {
        walletManagerObjectName = name;
      }
    },

    ConnectWalletWebGL: function () {
      (async function () {
        try {
          var ethereum = await ensureEthereumProvider();
          var account = await requestAccount(ethereum);
          sendToUnity("OnWalletConnectedFromJS", account);
        } catch (err) {
          var message = err && err.message ? err.message : "Failed to connect wallet.";
          sendToUnity("OnTransactionErrorFromJS", message);
        }
      })();
    },

    SignMessageWebGL: function (messagePtr) {
      var message = UTF8ToString(messagePtr);

      (async function () {
        try {
          var ethereum = await ensureEthereumProvider();
          var from = await requestAccount(ethereum);

          var signature = await ethereum.request({
            method: "personal_sign",
            params: [message, from]
          });

          sendToUnity("OnSignatureReceived", signature || "");
        } catch (err) {
          var messageText = err && err.message ? err.message : "Failed to sign message.";
          sendToUnity("OnTransactionErrorFromJS", messageText);
        }
      })();
    },

    SendTransactionWebGL: function (toPtr, valueWeiPtr, dataPtr) {
      var to = UTF8ToString(toPtr);
      var valueWei = UTF8ToString(valueWeiPtr);
      var data = UTF8ToString(dataPtr);

      (async function () {
        try {
          var ethereum = await ensureEthereumProvider();
          var from = await requestAccount(ethereum);

          var valueHex = valueWei;
          if (!valueHex || valueHex.length === 0) {
            valueHex = "0x0";
          } else if (!valueHex.startsWith("0x")) {
            valueHex = "0x" + BigInt(valueWei).toString(16);
          }

          var txParams = {
            from: from,
            to: to,
            value: valueHex
          };

          if (data && data.length > 0) {
            txParams.data = data;
          }

          var txHash = await ethereum.request({
            method: "eth_sendTransaction",
            params: [txParams]
          });

          sendToUnity("OnTransactionSentFromJS", txHash || "");
        } catch (err) {
          var message = err && err.message ? err.message : "Failed to send transaction.";
          sendToUnity("OnTransactionErrorFromJS", message);
        }
      })();
    }
  };
})());
