# GPT53 Codex Blockchain Analysis

## Update (2026-03-07): Desktop WalletConnect Bridge + Current State

### What is already implemented now

- Shop currency is already ETH-based in Unity UI and backend (`priceEth`, `priceWei`).
- Backend already verifies tx hash on-chain before granting inventory:
  - checks `tx.from`, `tx.to` (shop contract), and `tx.value >= expected`.
  - marks purchase `CONFIRMED`/`FAILED`.
- Smart contract (`LurkShop.sol`) is deployed for payable purchases and item admin management.

### New implementation added in this update

- Desktop wallet flow is now implemented without requiring Unity WebGL:
  - Unity desktop creates wallet sessions via backend.
  - Unity opens browser bridge page.
  - Bridge supports:
    - Browser wallet extension (MetaMask)
    - WalletConnect QR (requires `WALLETCONNECT_PROJECT_ID`)
  - Unity polls session status and continues purchase flow after tx hash.
- New backend wallet bridge service:
  - `lurk-backend/src/services/wallet-bridge.service.ts`
  - in-memory secure session token, TTL, `CONNECT` and `TX` modes.
- New backend wallet routes:
  - `POST /api/wallet/desktop/connect-session`
  - `POST /api/wallet/desktop/tx-session`
  - `GET /api/wallet/desktop/session/:sessionId`
  - `GET /api/wallet/bridge`
  - `GET /api/wallet/bridge/session/:sessionId?token=...`
  - `POST /api/wallet/bridge/session/:sessionId/connect-complete`
  - `POST /api/wallet/bridge/session/:sessionId/tx-complete`
  - `POST /api/wallet/bridge/session/:sessionId/fail`
- New browser bridge page:
  - `lurk-backend/src/static/wallet-bridge.html`
- Unity desktop wallet integration:
  - `Lurk-V2/Assets/_Core/Scripts/Blockchain/WalletManager.cs`
  - `Lurk-V2/Assets/_Core/Scripts/API/Models/ShopModels.cs`

### Required environment fields

- `SHOP_CONTRACT_ADDRESS`
- `BLOCKCHAIN_RPC_URL`
- `BLOCKCHAIN_NETWORK_ID`
- `WALLET_BRIDGE_BASE_URL`
- `WALLET_BRIDGE_SESSION_TTL_MS`
- `WALLETCONNECT_PROJECT_ID` (required for WalletConnect QR mode)

### ShopScene assessment (current)

- `ShopScene` is wired with:
  - `ShopUIController` and `shopContractAddress`
  - `ShopAPIService`
  - `WalletManager`
  - wallet status text, connect/disconnect button, transaction panel.
- This scene setup is compatible with the new desktop bridge flow.

> Note: The sections below this update block are historical baseline notes from an earlier phase and may no longer match the current codebase.

---

## Executive Summary

Your current shop implementation is entirely local/offline and uses integer `g` values saved in `PlayerPrefs`. There is no backend authority, no purchase ledger, no wallet identity, and no blockchain verification flow yet.  
The backend is currently auth-only (users + refresh tokens + sessions), so ETH purchases require new domain models, endpoints, and verification logic.

I recommend moving to a backend-authoritative purchase pipeline first, then adding ETH payment verification on top of that. This prevents client-side tampering and gives you a clean path to blockchain integration.

---

## Scope Reviewed

- Unity scene and UI:
  - `Lurk-V2/Assets/Scenes/ShopScene.unity`
  - `Lurk-V2/Assets/Prefabs/Store/ItemCard.prefab`
  - `Lurk-V2/Assets/Prefabs/Store/ItemCard_Terminal.prefab`
  - `Lurk-V2/Assets/UI/Shop/ShopUIController.cs`
  - `Lurk-V2/Assets/UI/Shop/ShopItemCardView.cs`
  - `Lurk-V2/Assets/ScriptableObjects/Shop/ShopItemData.cs`
  - `Lurk-V2/Assets/ScriptableObjects/Shop/Shop/ShopItems/*.asset`
  - `Lurk-V2/Assets/UI/Menus/AuthService.cs`
  - `Lurk-V2/ProjectSettings/EditorBuildSettings.asset`
  - `Lurk-V2/Packages/manifest.json`
- Backend:
  - `lurk-backend/prisma/schema.prisma`
  - `lurk-backend/prisma/migrations/20260306110611_/migration.sql`
  - `lurk-backend/src/server.ts`
  - `lurk-backend/src/routes/auth.routes.ts`
  - `lurk-backend/src/config/index.ts`
  - `lurk-backend/package.json`

---

## Unity Findings (Current Shop/Game State)

### 1) Currency is local-only, integer, and hardcoded as `g`

- `ShopUIController` uses:
  - `startingCurrency` as `int` and `currencyKey = "player_currency"` (`ShopUIController.cs:16-17`)
  - `PlayerPrefs` for read/write currency (`ShopUIController.cs:73-85`)
  - `"{GetCurrency()}g"` UI formatting (`ShopUIController.cs:88-92`)
- `ShopItemCardView` price text is `"{data.price}g"` (`ShopItemCardView.cs:26`)
- `ShopItemData.price` is `int` (`ShopItemData.cs:14`)

Impact: ETH uses decimal units (or `wei` integers), so the current `int + g` model cannot represent real ETH accurately.

### 2) Purchase flow is client-authoritative and easily tampered

- `TryBuy` subtracts local currency directly and marks ownership in `PlayerPrefs` (`ShopUIController.cs:53-67`, `94-103`)
- No server call is made during purchase.
- Shop item ownership key format is `owned_{itemId}` in local storage (`ShopUIController.cs:96,101`)

Impact: players can edit local data and grant themselves currency/ownership.

### 3) Item grant logic is not implemented yet

- `TryBuy` contains TODO only (`ShopUIController.cs:68`)

Impact: even before blockchain, the shop does not yet have a full gameplay reward pipeline.

### 4) Shop scene has mixed/duplicate UI layers and hardcoded `g` text

- `ShopUI` object with `ShopUIController` is currently inactive: `m_IsActive: 0` (`ShopScene.unity:1170-1175`)
- That same `ShopUIController` still references items/prefab/currency text (`ShopScene.unity:1274-1283`)
- `ShopCanvas` is active (`ShopScene.unity:4305,4310`)
- Hardcoded text still includes `g`:
  - `CREDITS: 2000g` (`ShopScene.unity:2585`)
  - `2000g` (`ShopScene.unity:2948`)
  - Prefab default `25g` (`ItemCard.prefab:604`)
  - Terminal prefab default `'60g'` (`ItemCard_Terminal.prefab:1107`)

Impact: switching to ETH must update both runtime formatting and static TMP text in scene/prefabs.

### 5) Item catalog currently uses local ScriptableObjects only

Current shop SKUs/prices:
- `flashlight` price `60` (`Item_Flashlight.asset:15-19`)
- `medkit` price `50` (`Item_Medkit.asset:15-19`)
- `battery_pack` price `40` (`Item_BatteryPack.asset:15-19`)
- `oxygen_small` price `25` (`Item_OxygenSmall.asset:15-19`)

Impact: no backend product catalog exists yet, so pricing cannot be managed server-side.

### 6) You already have a reusable authenticated network client

- `AuthService` has authenticated request helper with token refresh/retry (`AuthService.cs:343-402`)
- Session and token persistence is implemented (`AuthService.cs:506-567`)

Impact: good foundation to add `ShopService` and blockchain/payment endpoints.

### 7) No Unity blockchain package is present right now

- `manifest.json` only lists Unity/core packages; no web3 wallet SDK package appears (`manifest.json:2-47`)

---

## Backend Findings (Current State)

### 1) Backend domain is auth-only today

- Prisma models are only:
  - `User`, `RefreshToken`, `UserSettings`, `GameSession`, `SessionPlayer` (`schema.prisma:13-85`)
- No product, order, wallet, payment, or entitlement models.

### 2) API routes are auth-only

- Registered routes are `/api/auth/*` only (`server.ts:77`)
- `/api` endpoint lists only health + auth (`server.ts:69-72`)
- `auth.routes.ts` contains register/login/refresh/logout/me/session only (`auth.routes.ts:19-113`)

### 3) No web3/payment dependencies or config

- `package.json` has Express/Prisma/JWT stack only; no ethers/web3 libraries (`package.json:15-26`)
- Config includes only JWT/CORS/rate limit settings (`config/index.ts:8-23`)

---

## Gap Analysis: What ETH + Blockchain Requires

To move from `g` to ETH, you need all of the below:

1. A wallet identity layer per user.
2. A server-side product/pricing source of truth.
3. A purchase intent + transaction verification pipeline.
4. Entitlement granting after verified payment.
5. Replay-protection and idempotency.
6. Chain/network abstraction (mainnet/testnet/chainId).
7. Decimal-safe money handling (`wei` integer or high precision decimal).
8. Operational handling for pending/failed/reorg states.

Without this, replacing `"g"` with `"ETH"` in UI only changes text, not trust/security.

---

## Recommended Target Architecture

### Flow

1. Unity asks backend for catalog (`GET /api/shop/catalog`).
2. Player selects item; Unity requests purchase intent (`POST /api/payments/intents`).
3. Backend returns expected payment details (chain, toAddress, value/token, reference id).
4. Player pays via wallet.
5. Backend verifies transaction on-chain and marks purchase confirmed.
6. Backend grants entitlement/inventory.
7. Unity refreshes entitlements/inventory from backend.

### Why this architecture

- Server remains authoritative for ownership and purchases.
- Blockchain is used for payment verification, not client trust.
- Prevents local `PlayerPrefs` tampering as a source of truth.

---

## Proposed Backend Schema Additions

Below is a practical schema blueprint. You can start small and expand.

### Add fields to existing `User`

- `walletAddress String?`
- `walletChainId Int?`
- `walletVerifiedAt DateTime?`
- `walletNonce String?` (for wallet signature challenge)

### New enums

- `PaymentStatus`: `PENDING`, `SUBMITTED`, `CONFIRMING`, `CONFIRMED`, `FAILED`, `EXPIRED`, `CANCELLED`
- `ProductType`: `CONSUMABLE`, `NON_CONSUMABLE`, `SUBSCRIPTION`
- `PaymentCurrency`: `ETH`, `ERC20`

### New models

1. `ShopProduct`
- `id String @id @default(uuid())`
- `sku String @unique`
- `displayName String`
- `description String?`
- `productType ProductType`
- `isActive Boolean @default(true)`
- `priceWei BigInt` (exact on-chain unit)
- `currency PaymentCurrency @default(ETH)`
- `chainId Int`
- `recipientAddress String`
- `tokenAddress String?` (for ERC20)
- `tokenDecimals Int?`
- `metadata Json?`
- `createdAt DateTime @default(now())`
- `updatedAt DateTime @updatedAt`

2. `PurchaseIntent`
- `id String @id @default(uuid())`
- `userId String`
- `productId String`
- `status PaymentStatus @default(PENDING)`
- `expectedAmountWei BigInt`
- `expectedCurrency PaymentCurrency`
- `chainId Int`
- `walletAddress String`
- `txHash String? @unique`
- `blockNumber BigInt?`
- `confirmations Int @default(0)`
- `failureReason String?`
- `idempotencyKey String? @unique`
- `expiresAt DateTime`
- `createdAt DateTime @default(now())`
- `updatedAt DateTime @updatedAt`

3. `OnchainTransaction`
- `id String @id @default(uuid())`
- `chainId Int`
- `txHash String @unique`
- `fromAddress String`
- `toAddress String`
- `amountWei BigInt`
- `tokenAddress String?`
- `blockNumber BigInt`
- `blockHash String`
- `confirmations Int`
- `isFinal Boolean @default(false)`
- `raw Json`
- `createdAt DateTime @default(now())`
- `updatedAt DateTime @updatedAt`

4. `UserEntitlement`
- `id String @id @default(uuid())`
- `userId String`
- `sku String`
- `quantity Int @default(1)`
- `sourceIntentId String?`
- `grantedAt DateTime @default(now())`
- `updatedAt DateTime @updatedAt`
- `@@unique([userId, sku])` for non-consumables (or split consumables table)

5. `EconomyLedger` (optional but strongly recommended)
- Immutable credit/debit records tied to purchase and grants.

---

## API Endpoints To Add

### Wallet

- `POST /api/wallet/challenge` -> nonce message
- `POST /api/wallet/verify` -> verifies signature and links wallet
- `GET /api/wallet/me` -> linked wallet status

### Shop

- `GET /api/shop/catalog`
- `GET /api/shop/entitlements`
- `POST /api/shop/redeem` (if you separate payment confirmation from grant)

### Payments

- `POST /api/payments/intents`
- `POST /api/payments/submit-tx`
- `GET /api/payments/intents/:id`
- `POST /api/payments/webhook` (if using provider/indexer webhooks)

---

## Unity Changes Required

### Immediate currency refactor

1. Replace hardcoded `g` formatters:
- `ShopUIController.cs:91`
- `ShopItemCardView.cs:26`

2. Change economy numeric type strategy:
- Avoid `int` for ETH.
- Prefer storing/displaying:
  - `wei` as integer string/`BigInteger` (best accuracy), or
  - decimal string with strict parser.

3. Move source of truth from `PlayerPrefs` to backend:
- `PlayerPrefs` can remain cache only.

### Service layer

Add `ShopService` using `AuthService.AuthenticatedRequest` (`AuthService.cs:140-143`, `343-402`) for:
- catalog retrieval
- create intent
- submit tx hash
- poll status
- load entitlements

### Scene/prefab text cleanup

Replace static `g` text in:
- `ShopScene.unity:2585`
- `ShopScene.unity:2948`
- `ItemCard.prefab:604`
- `ItemCard_Terminal.prefab:1107`

---

## Migration Strategy (Safe Order)

1. **Backend domain first**
- Add schema/models/endpoints for products, intents, entitlements.

2. **Unity API integration next**
- Keep current UI but read catalog/balance from backend.

3. **ETH verification**
- Add wallet link + tx verification + confirmations.

4. **Disable local authority**
- Stop using `PlayerPrefs` as final purchase state.

5. **UI/UX hardening**
- Pending states, failed tx states, retry, timeout, confirmation count.

---

## Risks and Critical Notes

1. **Client tampering risk now is high** because all shop logic is local.
2. **ETH volatility** can destabilize item prices unless you define pricing policy.
3. **Gas fees** can exceed low-cost item prices if every item is direct on-chain.
4. **Reorg/confirmation handling** is mandatory before entitlement grants.
5. **Replay protection** must ensure one tx hash cannot grant multiple times.
6. **Platform/legal/compliance** review is required before shipping crypto payments.

---

## Suggested First Backend Fields (Minimum Start)

If you want the smallest first migration, add these first:

1. `User.walletAddress`
2. `User.walletChainId`
3. `User.walletVerifiedAt`
4. `ShopProduct` table
5. `PurchaseIntent` table
6. `UserEntitlement` table

This gives a usable skeleton for ETH purchase flow with server authority.

---

## Final Assessment

Your project is in a good position to add blockchain because:
- You already have user auth, session handling, and a reusable authenticated request client.

But right now, the shop is effectively an offline local prototype.  
To safely move from `g` to ETH and support in-app blockchain purchases, the backend must become authoritative for pricing, payment verification, and item ownership.
