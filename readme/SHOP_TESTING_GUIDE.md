# L.U.R.K — Complete Shop Testing Guide

> **Purpose**: Step-by-step guide to fully test the blockchain shop system, from backend setup through Unity desktop purchase flow (with optional WebGL path).

---

## Table of Contents

1. [Prerequisites](#prerequisites)
2. [Phase 1: Backend Setup](#phase-1-backend-setup)
3. [Phase 2: Backend API Testing (curl)](#phase-2-backend-api-testing-curl)
4. [Phase 3: Unity Runtime Setup (Desktop First)](#phase-3-unity-runtime-setup-desktop-first)
5. [Phase 4: Full End-to-End Test (Desktop + Wallet Bridge)](#phase-4-full-end-to-end-test-desktop--wallet-bridge)
6. [Phase 5: Error & Edge Case Testing](#phase-5-error--edge-case-testing)
7. [Troubleshooting](#troubleshooting)

---

## Prerequisites

Before starting, make sure you have:

| Requirement | Details |
|------------|---------|
| **Node.js** | v18+ (`node --version`) |
| **PostgreSQL** | Running locally on port 5432 |
| **Wallet** | MetaMask extension and/or WalletConnect-compatible mobile wallet |
| **Sepolia ETH** | Test ETH in your MetaMask wallet (get from faucet below) |
| **Unity** | 2022.3+ |
| **Browser** | Chrome or Firefox (for wallet bridge page) |

### Get Sepolia Test ETH

1. Open MetaMask → Switch network to **Sepolia test network**
2. Copy your wallet address
3. Go to one of these faucets:
   - https://sepoliafaucet.com
   - https://www.alchemy.com/faucets/ethereum-sepolia
   - https://cloud.google.com/application/web3/faucet/ethereum/sepolia
4. Paste your address and request ETH
5. Wait for the ETH to arrive (usually 10-30 seconds)

### Smart Contract Info

| Field | Value |
|-------|-------|
| Network | Sepolia Testnet (Chain ID: 11155111) |
| Contract Address | `0x1A76197e1705A10211C9ed439CC367d8E4654f0C` |
| Etherscan | https://sepolia.etherscan.io/address/0x1A76197e1705A10211C9ed439CC367d8E4654f0C |

---

## Phase 1: Backend Setup

### Step 1.1 — Start PostgreSQL

If using Docker:

```bash
docker run -d \
  --name lurk-postgres \
  -e POSTGRES_DB=lurk_db \
  -e POSTGRES_USER=postgres \
  -e POSTGRES_PASSWORD=postgres \
  -p 5432:5432 \
  postgres:15
```

If using Homebrew (macOS):

```bash
brew services start postgresql@15
```

Verify it's running:

```bash
psql -U postgres -h localhost -c "SELECT 1;"
```

### Step 1.2 — Configure Environment

```bash
cd lurk-backend
```

Make sure your `.env` file exists with these values:

```env
# Database
DATABASE_URL="postgresql://postgres:postgres@localhost:5432/lurk_db?schema=public"

# Server
PORT=3000
NODE_ENV=development

# JWT
JWT_ACCESS_SECRET="lurk-access-secret-change-in-production-abc123"
JWT_REFRESH_SECRET="lurk-refresh-secret-change-in-production-xyz789"
ACCESS_TOKEN_EXPIRY="15m"
REFRESH_TOKEN_EXPIRY="7d"

# CORS
CORS_ORIGINS="*"

# Blockchain
SHOP_CONTRACT_ADDRESS=0x1A76197e1705A10211C9ed439CC367d8E4654f0C
```

### Step 1.3 — Install Dependencies & Setup Database

```bash
# Install packages
npm install

# Generate Prisma client
npm run db:generate

# Push schema to database (creates tables)
npm run db:push

# Seed shop items into the database
npx ts-node prisma/seed.ts
```

**Expected seed output:**

```
Seeding shop items...
  ✓ Oxygen Canister (0.0001 ETH)
  ✓ Battery Pack (0.00016 ETH)
  ✓ Medkit (0.0002 ETH)
  ✓ Flashlight (0.00024 ETH)
Seeding complete!
```

### Step 1.4 — Start the Backend Server

```bash
npm run dev
```

**Expected output:**

```
Server running on port 3000
Environment: development
```

### Step 1.5 — Verify Server is Running

Open a new terminal:

```bash
curl http://localhost:3000/health
```

**Expected response:**

```json
{"status":"ok","timestamp":"..."}
```

---

## Phase 2: Backend API Testing (curl)

Test every endpoint in order. Each step builds on the previous one.

> **Tip**: Keep the backend terminal running. Open a separate terminal for curl commands.

### Step 2.1 — Register a Test Account

```bash
curl -s -X POST http://localhost:3000/api/auth/register \
  -H "Content-Type: application/json" \
  -d '{
    "username": "shoptest",
    "password": "test123456",
    "email": "shoptest@test.com"
  }' | json_pp
```

**Expected response** (save the `accessToken`):

```json
{
  "success": true,
  "user": {
    "id": "some-uuid",
    "username": "shoptest",
    "role": "PLAYER"
  },
  "accessToken": "eyJhbGciOiJI...",
  "refreshToken": "eyJhbGciOiJI...",
  "expiresAt": "..."
}
```

**Save the access token** — you'll need it for all protected endpoints:

```bash
# Copy the accessToken value from the response and set it:
export TOKEN="eyJhbGciOiJI...paste_full_token_here"
```

### Step 2.2 — Login (if you already registered)

```bash
curl -s -X POST http://localhost:3000/api/auth/login \
  -H "Content-Type: application/json" \
  -d '{
    "username": "shoptest",
    "password": "test123456"
  }' | json_pp
```

Save the new `accessToken`:

```bash
export TOKEN="eyJhbGciOiJI...paste_new_token_here"
```

### Step 2.3 — Verify Authentication

```bash
curl -s http://localhost:3000/api/auth/me \
  -H "Authorization: Bearer $TOKEN" | json_pp
```

**Expected**: Your user data with `"success": true`.

### Step 2.4 — Get Shop Items (Public Endpoint)

```bash
curl -s http://localhost:3000/api/shop/items | json_pp
```

**Expected response** — 4 seeded items:

```json
{
  "success": true,
  "data": [
    {
      "itemId": "oxygen_small",
      "displayName": "Oxygen Canister",
      "description": "Restores a small amount of oxygen.",
      "priceWei": "100000000000000",
      "priceEth": 0.0001,
      "oneTimePurchase": false,
      "category": "CONSUMABLE"
    },
    {
      "itemId": "battery_pack",
      "displayName": "Battery Pack",
      "priceWei": "160000000000000",
      "priceEth": 0.00016,
      "oneTimePurchase": false,
      "category": "CONSUMABLE"
    },
    {
      "itemId": "medkit",
      "displayName": "Medkit",
      "priceWei": "200000000000000",
      "priceEth": 0.0002,
      "oneTimePurchase": false,
      "category": "CONSUMABLE"
    },
    {
      "itemId": "flashlight",
      "displayName": "Flashlight",
      "priceWei": "240000000000000",
      "priceEth": 0.00024,
      "oneTimePurchase": true,
      "category": "EQUIPMENT"
    }
  ]
}
```

### Step 2.5 — Get Single Shop Item

```bash
curl -s http://localhost:3000/api/shop/items/flashlight | json_pp
```

**Expected**: Single flashlight item data.

### Step 2.6 — Check Inventory (Should Be Empty)

```bash
curl -s http://localhost:3000/api/inventory \
  -H "Authorization: Bearer $TOKEN" | json_pp
```

**Expected**:

```json
{
  "success": true,
  "data": []
}
```

### Step 2.7 — Check Owned Items (Should Be Empty)

```bash
curl -s http://localhost:3000/api/inventory/owned \
  -H "Authorization: Bearer $TOKEN" | json_pp
```

**Expected**:

```json
{
  "success": true,
  "data": []
}
```

### Step 2.8 — Get Wallet Nonce

Replace `0xYOUR_METAMASK_ADDRESS` with your actual MetaMask wallet address:

```bash
curl -s http://localhost:3000/api/wallet/nonce/0xYOUR_METAMASK_ADDRESS | json_pp
```

**Expected**:

```json
{
  "success": true,
  "data": {
    "nonce": "some-uuid",
    "message": "Sign this message to link your wallet to L.U.R.K\n\nNonce: some-uuid"
  }
}
```

### Step 2.9 — Check Wallet (Should Be Empty Before Linking)

```bash
curl -s http://localhost:3000/api/wallet \
  -H "Authorization: Bearer $TOKEN" | json_pp
```

**Expected**: `404` with `"No wallet linked"`.

### Step 2.10 — Test Purchase Validation (No Real TX)

Test with a fake transaction hash to verify validation works:

```bash
curl -s -X POST http://localhost:3000/api/shop/purchase \
  -H "Content-Type: application/json" \
  -H "Authorization: Bearer $TOKEN" \
  -d '{
    "itemId": "oxygen_small",
    "txHash": "0xaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
    "walletAddress": "0x0000000000000000000000000000000000000000"
  }' | json_pp
```

**Expected**: `"success": true` with `"status": "PENDING"`. The backend will attempt to verify the fake tx on-chain and eventually set it to `FAILED` since the hash doesn't exist on Sepolia.

### Step 2.11 — Check Purchase Status

Use the fake txHash from above:

```bash
curl -s http://localhost:3000/api/shop/purchase/0xaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa \
  -H "Authorization: Bearer $TOKEN" | json_pp
```

**Expected**: Status will be `PENDING` immediately, then `FAILED` after the verification timeout.

### Step 2.12 — Get Purchase History

```bash
curl -s http://localhost:3000/api/shop/purchases \
  -H "Authorization: Bearer $TOKEN" | json_pp
```

**Expected**: Array with the fake purchase record.

---

## Phase 3: Unity Runtime Setup (Desktop First)

### Step 3.1 — Open the Unity Project

1. Open **Unity Hub**
2. Open the project at `Lurk-V2/`
3. Wait for compilation to finish (no errors expected)

### Step 3.2 — Verify Shop Scene Setup

1. Open **ShopScene** (`Assets/Scenes/ShopScene`)
2. In the Hierarchy, confirm these GameObjects exist:
   - `ShopUI` — Main shop controller
   - `ShopAPIService` — API singleton
   - `WalletManager` — Wallet connection singleton
   - `ConnectWalletButton` — Wallet connect/disconnect
   - `TransactionPanel` — Transaction status overlay (starts inactive)
3. Select `ShopUI` and verify in Inspector:
   - `Shop Contract Address` = `0x1A76197e1705A10211C9ed439CC367d8E4654f0C`
   - All UI references are assigned

### Step 3.3 — Verify AuthService Configuration

1. Open **LoginScene** (`Assets/Scenes/LoginScene`)
2. Find `AuthService` or `LoginUI`
3. Ensure `Base Url` is:
   - `http://localhost:3000/api`

### Step 3.4 — Configure Backend Env for Desktop Wallet Bridge

In `lurk-backend/.env`, make sure these exist:

```env
SHOP_CONTRACT_ADDRESS=0x1A76197e1705A10211C9ed439CC367d8E4654f0C
BLOCKCHAIN_RPC_URL=https://rpc.sepolia.org
BLOCKCHAIN_NETWORK_ID=11155111
WALLET_BRIDGE_BASE_URL=http://localhost:3000
WALLET_BRIDGE_SESSION_TTL_MS=300000
WALLETCONNECT_PROJECT_ID=your_walletconnect_project_id
```

Notes:
- `WALLETCONNECT_PROJECT_ID` is required for WalletConnect QR.
- If project ID is empty, browser wallet extension mode still works.

### Step 3.5 — Run the Game in Desktop Mode

Use either:
- **Unity Editor**: press Play
- **Standalone build**: build and run desktop target

When wallet actions are triggered, Unity opens:

`http://localhost:3000/api/wallet/bridge?...`

### Step 3.6 — Optional WebGL Path (Not Required for Desktop)

Only use this if you want browser-hosted Unity:
1. Install WebGL module in Unity Hub
2. Build Web profile to `Builds/WebGL/`
3. Serve with local HTTP server and open in browser

---

## Phase 4: Full End-to-End Test (Desktop + Wallet Bridge)

> Make sure backend is running (`npm run dev` in `lurk-backend/`) before starting.

### Step 4.1 — Launch the Game

1. Start Unity Editor Play Mode or desktop build executable
2. Wait for Splash/Login flow
3. Reach **Login Scene**

### Step 4.2 — Register or Login

**To Register a new account:**

1. Click **Sign Up**
2. Enter:
   - **Username**: `testplayer`
   - **Password**: `test123456`
   - **Email**: `test@test.com` (optional)
3. Click **Register**

**To Login with existing account:**

1. Enter username and password
2. Click **Login**

**Expected**: Scene transitions to **StartScene**.

### Step 4.3 — Navigate to Shop

1. Click **Shop** from StartScene
2. ShopScene loads

**Expected**:
- Items are listed with ETH prices
- Buy buttons show **No Wallet**
- Wallet status shows **No wallet connected**

### Step 4.4 — Connect Wallet Through Bridge

1. Click **Connect Wallet** in Shop
2. Browser opens `/api/wallet/bridge?...`
3. On bridge page choose one:
   - **Use Browser Wallet** (MetaMask extension)
   - **Use WalletConnect QR** (scan with mobile wallet)
4. Approve connect + signature
5. Return to Unity

**Expected in Unity:**
- Wallet status shows shortened address
- Connect button becomes **Disconnect**
- Buy buttons become **Buy**

### Step 4.5 — Purchase a Consumable Item (Oxygen Canister)

1. Click **Buy** on Oxygen Canister
2. Browser bridge opens for tx approval
3. Approve wallet transaction

**Expected:**
- Unity shows submitted tx hash and confirmation progress
- Purchase confirms after on-chain verification
- Consumable can still be bought again

### Step 4.6 — Purchase an Equipment Item (Flashlight)

1. Click **Buy** on Flashlight
2. Approve transaction through bridge

**Expected:**
- Purchase confirms
- Flashlight shows **Owned**
- Button becomes disabled

### Step 4.7 — Try to Re-Buy Owned Equipment

1. Flashlight should be marked **Owned**
2. Button should be disabled

**Expected**: Cannot buy again.

### Step 4.8 — Buy Consumable Again

1. Buy Oxygen Canister again
2. Approve transaction

**Expected**: Purchase succeeds; quantity increases.

### Step 4.9 — Verify Inventory via API

```bash
curl -s http://localhost:3000/api/inventory \
  -H "Authorization: Bearer $TOKEN" | json_pp
```

**Expected**:

```json
{
  "success": true,
  "data": [
    { "itemId": "oxygen_small", "quantity": 2 },
    { "itemId": "flashlight", "quantity": 1 }
  ]
}
```

### Step 4.10 — Verify Owned Items via API

```bash
curl -s http://localhost:3000/api/inventory/owned \
  -H "Authorization: Bearer $TOKEN" | json_pp
```

**Expected**: `["oxygen_small", "flashlight"]`

### Step 4.11 — Verify Purchase History via API

```bash
curl -s http://localhost:3000/api/shop/purchases \
  -H "Authorization: Bearer $TOKEN" | json_pp
```

**Expected**: Purchase rows with `CONFIRMED` status and tx hashes.

### Step 4.12 — Verify on Etherscan

1. Copy tx hash from purchase history
2. Open `https://sepolia.etherscan.io/tx/<txHash>`
3. Verify `From`, `To`, `Value`, and status

### Step 4.13 — Disconnect Wallet

1. Click **Disconnect**

**Expected:**
- Wallet status resets
- Buy buttons return to **No Wallet**
- Owned tags remain visible

### Step 4.14 — Reconnect Wallet

1. Click **Connect Wallet** again
2. Complete bridge flow again

**Expected**: Previous wallet reconnects and shop state restores.

---

## Phase 5: Error & Edge Case Testing

### Test 5.1 — Reject Wallet Transaction

1. Click **"Buy"** on any item
2. In wallet approval UI (browser wallet or mobile wallet), click **Reject**
3. **Expected**: Transaction panel shows `"Transaction failed: User denied transaction signature"` or similar

### Test 5.2 — Insufficient Funds

1. Switch to a wallet account with 0 Sepolia ETH
2. Connect wallet
3. Try to buy an item
4. **Expected**: Wallet shows insufficient funds error, or transaction panel shows failure

### Test 5.3 — Shop Without Login

1. Start a fresh game session without logging in
2. Navigate to shop (if possible)
3. **Expected**: API calls requiring auth should fail gracefully. UI should handle unauthenticated state.

### Test 5.4 — Duplicate Transaction Hash

1. After a successful purchase, note the `txHash`
2. Try to submit the same txHash again via curl:

```bash
curl -s -X POST http://localhost:3000/api/shop/purchase \
  -H "Content-Type: application/json" \
  -H "Authorization: Bearer $TOKEN" \
  -d '{
    "itemId": "oxygen_small",
    "txHash": "0xTHE_SAME_TX_HASH_FROM_BEFORE",
    "walletAddress": "0xYOUR_WALLET"
  }' | json_pp
```

3. **Expected**: `"error": "Transaction already recorded"`

### Test 5.5 — Invalid Item ID

```bash
curl -s -X POST http://localhost:3000/api/shop/purchase \
  -H "Content-Type: application/json" \
  -H "Authorization: Bearer $TOKEN" \
  -d '{
    "itemId": "nonexistent_item",
    "txHash": "0xbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb",
    "walletAddress": "0x0000000000000000000000000000000000000000"
  }' | json_pp
```

**Expected**: `"error": "Item not found or unavailable"`

### Test 5.6 — Use (Consume) an Item

```bash
curl -s -X POST http://localhost:3000/api/inventory/use/oxygen_small \
  -H "Authorization: Bearer $TOKEN" | json_pp
```

**Expected**: `{"success": true, "data": {"remaining": 1}}` (quantity decremented by 1).

### Test 5.7 — Try to Consume Equipment

```bash
curl -s -X POST http://localhost:3000/api/inventory/use/flashlight \
  -H "Authorization: Bearer $TOKEN" | json_pp
```

**Expected**: `"error": "Item is not consumable"` (one-time equipment can't be consumed).

### Test 5.8 — Consume Until Depleted

Keep calling use on `oxygen_small` until quantity reaches 0:

```bash
# If you had 1 remaining:
curl -s -X POST http://localhost:3000/api/inventory/use/oxygen_small \
  -H "Authorization: Bearer $TOKEN" | json_pp

# Then try again when depleted:
curl -s -X POST http://localhost:3000/api/inventory/use/oxygen_small \
  -H "Authorization: Bearer $TOKEN" | json_pp
```

**Expected on depletion**: `"error": "Item not owned or depleted"`

### Test 5.9 — Token Expiry

1. Wait 15 minutes (access token expires) or manually test with a bad token
2. Try an authenticated request

```bash
curl -s http://localhost:3000/api/inventory \
  -H "Authorization: Bearer invalid_token_here" | json_pp
```

**Expected**: `401` with `"code": "INVALID_TOKEN"`

### Test 5.10 — Rate Limiting

Run many requests quickly:

```bash
for i in {1..15}; do
  curl -s -o /dev/null -w "%{http_code} " -X POST http://localhost:3000/api/auth/login \
    -H "Content-Type: application/json" \
    -d '{"username":"shoptest","password":"wrong"}'
done
echo ""
```

**Expected**: First 10 return `401`, then `429` (Too Many Requests) after hitting the rate limit.

---

## Troubleshooting

### Backend Issues

| Problem | Solution |
|---------|----------|
| `ECONNREFUSED` on port 3000 | Backend not running. Run `npm run dev` in `lurk-backend/` |
| `Cannot find module '@prisma/client'` | Run `npm run db:generate` |
| `Database connection failed` | Check PostgreSQL is running and `DATABASE_URL` is correct |
| `Relation does not exist` | Run `npm run db:push` to create tables |
| `No shop items returned` | Run `npx ts-node prisma/seed.ts` to seed items |

### Unity / Desktop Bridge Issues

| Problem | Solution |
|---------|----------|
| Build fails with errors | Check Console for compile errors. Run the game in Editor first |
| Browser bridge page does not open | Verify backend is running and `WALLET_BRIDGE_BASE_URL` is reachable |
| WalletConnect button is disabled on bridge | Set `WALLETCONNECT_PROJECT_ID` in `lurk-backend/.env` |
| Wallet bridge says "Session not found" | Session expired. Start connect/buy flow again in Unity |
| Wallet won't connect | Ensure wallet network is Sepolia and retry bridge flow |
| Items don't load | Verify backend on port 3000 and Unity `Base Url` is correct |

### MetaMask Issues

| Problem | Solution |
|---------|----------|
| Wrong network | Switch to Sepolia in MetaMask |
| No test ETH | Use a Sepolia faucet (links in Prerequisites) |
| Transaction stuck pending | Check Sepolia network status. Try increasing gas in MetaMask |
| `Internal JSON-RPC error` | Usually means contract reverted — check the item is active |

### WalletConnect Issues

| Problem | Solution |
|---------|----------|
| QR modal not opening | Ensure `WALLETCONNECT_PROJECT_ID` is set and browser can reach WalletConnect services |
| Mobile wallet connects but action fails | Confirm wallet is on Sepolia and retry the action from Unity |
| Session immediately expires | Increase `WALLET_BRIDGE_SESSION_TTL_MS` in backend env |

### Verifying Database State

Open Prisma Studio to browse the database directly:

```bash
cd lurk-backend
npm run db:studio
```

This opens a web UI at **http://localhost:5555** where you can:
- View all `ShopItem` records
- View `Purchase` records and their status
- View `PlayerInventory` records
- View `Wallet` records
- View `User` records

---

## Quick Reference: API Endpoints

| Method | Endpoint | Auth | Purpose |
|--------|----------|------|---------|
| `POST` | `/api/auth/register` | No | Create new account |
| `POST` | `/api/auth/login` | No | Login and get tokens |
| `GET` | `/api/auth/me` | Yes | Get current user |
| `POST` | `/api/auth/refresh` | No | Refresh access token |
| `POST` | `/api/auth/logout` | Yes | Logout |
| `GET` | `/api/shop/items` | No | List all shop items |
| `GET` | `/api/shop/items/:itemId` | No | Get single item |
| `POST` | `/api/shop/purchase` | Yes | Submit purchase with txHash |
| `GET` | `/api/shop/purchase/:txHash` | Yes | Check purchase status |
| `GET` | `/api/shop/purchases` | Yes | Get purchase history |
| `GET` | `/api/wallet/nonce/:address` | No | Get signing nonce |
| `POST` | `/api/wallet/link` | Yes | Link wallet to account |
| `GET` | `/api/wallet` | Yes | Get linked wallet |
| `DELETE` | `/api/wallet` | Yes | Unlink wallet |
| `POST` | `/api/wallet/desktop/connect-session` | Yes | Start desktop wallet-link session |
| `POST` | `/api/wallet/desktop/tx-session` | Yes | Start desktop tx session |
| `GET` | `/api/wallet/desktop/session/:sessionId` | Yes | Poll desktop session status |
| `GET` | `/api/wallet/bridge` | No | Browser wallet bridge page |
| `GET` | `/api/inventory` | Yes | Get full inventory |
| `GET` | `/api/inventory/owned` | Yes | Get owned item IDs |
| `POST` | `/api/inventory/use/:itemId` | Yes | Consume an item |

---

## Quick Reference: Shop Items

| Item ID | Name | Price (ETH) | Price (Wei) | Type |
|---------|------|-------------|-------------|------|
| `oxygen_small` | Oxygen Canister | 0.0001 | 100000000000000 | Consumable |
| `battery_pack` | Battery Pack | 0.00016 | 160000000000000 | Consumable |
| `medkit` | Medkit | 0.0002 | 200000000000000 | Consumable |
| `flashlight` | Flashlight | 0.00024 | 240000000000000 | Equipment (one-time) |

---

## Test Completion Checklist

### Backend API

- [ ] Health check returns OK
- [ ] Register new account
- [ ] Login with credentials
- [ ] Get current user with token
- [ ] List shop items (4 items returned)
- [ ] Get single item by ID
- [ ] Check empty inventory
- [ ] Check empty owned items
- [ ] Get wallet nonce
- [ ] Submit purchase (pending/failed with fake tx)
- [ ] Check purchase status
- [ ] Get purchase history

### Unity Desktop Flow

- [ ] Game runs in Unity Editor or standalone desktop build
- [ ] Login/Register works
- [ ] Navigate to ShopScene
- [ ] Shop items load with ETH prices
- [ ] Buttons show "No Wallet" before connecting
- [ ] Wallet bridge page opens from Unity
- [ ] Wallet connects via browser wallet or WalletConnect QR
- [ ] Wallet address displayed after connection
- [ ] Buttons change to "Buy" after connecting
- [ ] Purchase consumable (Oxygen Canister) — success
- [ ] Purchase equipment (Flashlight) — success
- [ ] Flashlight shows "Owned" after purchase
- [ ] Cannot re-buy owned equipment
- [ ] Can re-buy consumables (quantity increases)
- [ ] Disconnect wallet works
- [ ] Reconnect wallet restores state
- [ ] Transaction visible on Sepolia Etherscan

### Error Cases

- [ ] Reject wallet transaction in bridge flow — handled gracefully
- [ ] Insufficient funds — error shown
- [ ] Duplicate txHash rejected by backend
- [ ] Invalid item ID rejected by backend
- [ ] Consume a consumable item — quantity decrements
- [ ] Cannot consume equipment
- [ ] Expired token returns 401
- [ ] Rate limiting kicks in after 10 auth requests
