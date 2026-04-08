# L.U.R.K — Shop System & Blockchain Integration Analysis

## Table of Contents

1. [Game Overview](#game-overview)
2. [Current Shop System Analysis](#current-shop-system-analysis)
3. [Current Backend Analysis](#current-backend-analysis)
4. [Gap Analysis: What's Missing for Blockchain/ETH](#gap-analysis-whats-missing-for-blockchaineth)
5. [Required Backend Changes](#required-backend-changes)
6. [Required Unity Changes](#required-unity-changes)
7. [Blockchain Integration Architecture](#blockchain-integration-architecture)
8. [Implementation Roadmap](#implementation-roadmap)

---

## Game Overview

**L.U.R.K** is a single-player horror scavenging roguelite set on the moon. Players raid lunar facilities collecting oxygen tanks to meet quotas while evading Specimens (Larry, Poto, Widow, Weepers). Between runs, players access a **Shop** to buy gear (flashlights, medkits, oxygen canisters, battery packs).

### Scene Flow

```
LoginScene → StartScene (Main Menu) → PlayerScene (Gameplay) → ShopScene (Between Runs) → PlayerScene (Next Level)
```

### Current Scenes (5 Total)

| Scene | Purpose |
|-------|---------|
| `LoginScene` | User authentication (register/login via backend) |
| `StartScene` | Main menu — New Game, Continue, Settings, Credits, Logout |
| `PlayerScene` | Core gameplay — scavenge oxygen, evade specimens |
| `TutorialScene` | Progressive tutorial system |
| `ShopScene` | Purchase items with currency between runs |

---

## Current Shop System Analysis

### Architecture

```
ShopScene
├── ShopCanvas (UI Canvas)
│   ├── Currency Display (TMP_Text) → shows "{amount}g"
│   ├── ShopPanel (ScrollView)
│   │   └── Content (Grid)
│   │       ├── ItemCard (prefab instances)
│   │       │   ├── Icon (Image)
│   │       │   ├── Name (TMP_Text)
│   │       │   ├── Price (TMP_Text) → shows "{price}g"
│   │       │   ├── Buy Button
│   │       │   └── Owned Tag
│   │       └── ... more cards
│   └── ShopUIController (MonoBehaviour)
├── EventSystem
├── Camera
└── Audio
```

### Key Scripts

#### `ShopUIController.cs` — Main shop logic

| Property | Value | Notes |
|----------|-------|-------|
| `startingCurrency` | 9000 | Default gold for new players |
| `currencyKey` | `"player_currency"` | PlayerPrefs key |
| Currency format | `"{amount}g"` | **"g" = gold** |

**Purchase Flow:**
```
Player clicks "Buy"
  → TryBuy(ShopItemData)
    → Check if already owned (one-time items)
    → Check if player can afford (GetCurrency() >= price)
    → Deduct currency: SetCurrency(money - item.price)
    → Mark owned (if oneTimePurchase): SetOwned(item, true)
    → Rebuild UI
```

#### `ShopItemCardView.cs` — Individual item card UI

- Displays: icon, name, price as `"{price}g"`, buy button
- Button states: "Buy" / "Owned" / "No funds"

#### `ShopItemData.cs` — ScriptableObject definition

```csharp
public class ShopItemData : ScriptableObject
{
    public string itemId;          // Unique ID (e.g., "flashlight")
    public string displayName;     // Display name
    public Sprite icon;            // Item icon
    public int price;              // Price in gold (integer)
    public bool oneTimePurchase;   // Can only buy once?
    public string description;     // Item description
}
```

### Current Shop Items

| Item ID | Name | Price | One-Time | Type |
|---------|------|-------|----------|------|
| `oxygen_small` | Oxygen Canister | 25g | No | Consumable |
| `battery_pack` | Battery Pack | 40g | No | Consumable |
| `medkit` | Medkit | 50g | No | Consumable |
| `flashlight` | Flashlight | 60g | Yes | Equipment |

### Data Persistence (Current)

**ALL data stored in PlayerPrefs (local only):**

| Key | Type | Purpose |
|-----|------|---------|
| `player_currency` | `int` | Gold balance |
| `owned_{itemId}` | `int` (0/1) | Ownership tracking |
| `AccessToken` | `string` | JWT access token |
| `RefreshToken` | `string` | JWT refresh token |
| `TokenExpiry` | `string` | Token expiration time |
| `UserData` | `string` (JSON) | Cached user profile |

### Problems with Current System

1. **Client-side only** — Currency/ownership stored in PlayerPrefs, easily hackable
2. **No server validation** — Purchases not verified server-side
3. **No real economy** — Gold has no real-world value
4. **No blockchain** — No wallet, no ETH, no on-chain transactions
5. **Integer currency** — Uses `int` for gold; ETH requires decimal precision
6. **No transaction history** — No record of purchases
7. **No item effects** — `TryBuy()` has a `// TODO: apply item effect here`

---

## Current Backend Analysis

### Database Schema (PostgreSQL + Prisma)

```
┌─────────────────────┐     ┌──────────────────────┐
│       User          │────►│   RefreshToken        │
│─────────────────────│     │──────────────────────│
│ id (UUID)           │     │ id, token, userId    │
│ username (unique)   │     │ deviceId, expiresAt  │
│ email (unique?)     │     │ isRevoked            │
│ passwordHash        │     └──────────────────────┘
│ displayName         │
│ role (PLAYER/MOD/   │     ┌──────────────────────┐
│       ADMIN)        │────►│   UserSettings       │
│ isBanned            │     │──────────────────────│
│ createdAt/Updated   │     │ displaySettings(JSON)│
│ lastLoginAt         │     │ audioSettings (JSON) │
│                     │     │ controlSettings(JSON)│
│                     │     └──────────────────────┘
│                     │
│                     │     ┌──────────────────────┐
│                     │────►│   GameSession         │
│                     │     │  (future multiplayer) │
│                     │     └──────────────────────┘
│                     │
│                     │     ┌──────────────────────┐
│                     │────►│   SessionPlayer       │
│                     │     │  (future multiplayer) │
└─────────────────────┘     └──────────────────────┘
```

### API Endpoints (Current)

| Method | Endpoint | Auth | Purpose |
|--------|----------|------|---------|
| GET | `/health` | No | Health check |
| GET | `/api` | No | API info |
| POST | `/api/auth/register` | No | Create account |
| POST | `/api/auth/login` | No | Authenticate |
| POST | `/api/auth/refresh` | No | Rotate tokens |
| POST | `/api/auth/logout` | Yes | Revoke tokens |
| GET | `/api/auth/me` | Yes | Get user profile |
| GET | `/api/auth/session` | Yes | Session status |

### Backend Stack

| Component | Technology |
|-----------|-----------|
| Runtime | Node.js 18+ / TypeScript |
| Framework | Express.js |
| ORM | Prisma |
| Database | PostgreSQL 15 (Docker) |
| Auth | JWT (access + refresh tokens) |
| Hashing | bcryptjs (12 rounds) |
| Validation | Zod |
| Security | Helmet, CORS, rate limiting |

### What the Backend DOES NOT Have

- ❌ Currency/wallet management
- ❌ Shop item definitions or catalog
- ❌ Purchase/transaction endpoints
- ❌ Inventory tracking
- ❌ Blockchain/Web3 integration
- ❌ ETH wallet address storage
- ❌ Transaction verification
- ❌ Item ownership records
- ❌ Player progression data

---

## Gap Analysis: What's Missing for Blockchain/ETH

### Currency Change: Gold → ETH

| Aspect | Current (Gold) | Target (ETH) |
|--------|---------------|---------------|
| **Type** | `int` | `Decimal` / `BigInt` (wei) |
| **Symbol** | `"g"` | `"ETH"` |
| **Format** | `"25g"` | `"0.0025 ETH"` |
| **Storage** | PlayerPrefs (client) | On-chain + backend DB |
| **Validation** | Client-side only | Smart contract + server |
| **Precision** | Whole numbers | 18 decimal places (wei) |
| **Source of truth** | Local device | Blockchain |

### Missing Infrastructure

| Layer | What's Needed |
|-------|--------------|
| **Blockchain** | Ethereum network connection (testnet/mainnet) |
| **Smart Contract** | Shop contract for item purchases, ownership |
| **Wallet** | MetaMask or embedded wallet integration |
| **Backend** | Wallet address storage, transaction verification, item catalog API |
| **Unity Client** | Web3 library, wallet connection UI, ETH price display |

---

## Required Backend Changes

### New Database Models

```prisma
// Add to schema.prisma:

model Wallet {
  id            String   @id @default(uuid())
  userId        String   @unique
  user          User     @relation(fields: [userId], references: [id], onDelete: Cascade)
  address       String   @unique             // Ethereum wallet address (0x...)
  nonce         String   @default(uuid())    // For signature verification
  isPrimary     Boolean  @default(true)
  linkedAt      DateTime @default(now())

  @@index([address])
}

model ShopItem {
  id              String   @id @default(uuid())
  itemId          String   @unique             // Matches Unity ScriptableObject itemId
  displayName     String
  description     String?
  priceWei        String                       // Price in wei (BigInt as string)
  priceEth        Float                        // Human-readable ETH price
  isActive        Boolean  @default(true)
  oneTimePurchase Boolean  @default(true)
  category        ItemCategory @default(CONSUMABLE)
  createdAt       DateTime @default(now())
  updatedAt       DateTime @updatedAt

  purchases       Purchase[]

  @@index([itemId])
}

model Purchase {
  id              String   @id @default(uuid())
  userId          String
  user            User     @relation(fields: [userId], references: [id])
  itemId          String
  item            ShopItem @relation(fields: [itemId], references: [id])
  txHash          String   @unique             // Blockchain transaction hash
  walletAddress   String                       // Buyer's wallet address
  amountWei       String                       // Amount paid in wei
  status          TxStatus @default(PENDING)
  blockNumber     Int?                         // Confirmed block number
  networkId       Int      @default(1)         // 1=mainnet, 11155111=sepolia
  createdAt       DateTime @default(now())
  confirmedAt     DateTime?

  @@index([txHash])
  @@index([userId])
  @@index([status])
}

model PlayerInventory {
  id          String   @id @default(uuid())
  userId      String
  user        User     @relation(fields: [userId], references: [id], onDelete: Cascade)
  itemId      String
  quantity    Int      @default(1)
  acquiredAt  DateTime @default(now())

  @@unique([userId, itemId])
  @@index([userId])
}

enum ItemCategory {
  CONSUMABLE    // Oxygen, Medkit, Battery
  EQUIPMENT     // Flashlight, tools
  UPGRADE       // Permanent upgrades
}

enum TxStatus {
  PENDING       // Transaction submitted
  CONFIRMED     // Mined and verified
  FAILED        // Transaction reverted
  REFUNDED      // Refund issued
}
```

### New API Endpoints Needed

| Method | Endpoint | Auth | Purpose |
|--------|----------|------|---------|
| POST | `/api/wallet/link` | Yes | Link ETH wallet to account |
| GET | `/api/wallet/nonce/:address` | No | Get nonce for wallet signature |
| POST | `/api/wallet/verify` | Yes | Verify wallet ownership via signature |
| GET | `/api/shop/items` | No | Get all shop items with ETH prices |
| GET | `/api/shop/items/:itemId` | No | Get single item details |
| POST | `/api/shop/purchase` | Yes | Initiate purchase (submit txHash) |
| GET | `/api/shop/purchase/:txHash` | Yes | Check purchase status |
| GET | `/api/inventory` | Yes | Get player's owned items |
| GET | `/api/inventory/balance` | Yes | Get player's in-game balance |

### New Environment Variables

```env
# Blockchain
ETHEREUM_RPC_URL="https://sepolia.infura.io/v3/YOUR_PROJECT_ID"
ETHEREUM_NETWORK_ID=11155111
SHOP_CONTRACT_ADDRESS="0x..."
SHOP_OWNER_PRIVATE_KEY="0x..."  # For server-side verification only

# Blockchain Provider
INFURA_PROJECT_ID="your_infura_project_id"
ETHERSCAN_API_KEY="your_etherscan_api_key"
```

### New Dependencies

```json
{
  "ethers": "^6.11.0",
  "web3": "^4.5.0"
}
```

---

## Required Unity Changes

### Currency Display Changes

| File | Current | Target |
|------|---------|--------|
| `ShopUIController.cs` | `$"{GetCurrency()}g"` | `$"{GetBalance()} ETH"` |
| `ShopItemCardView.cs` | `$"{data.price}g"` | `$"{data.priceEth} ETH"` |
| `ShopItemData.cs` | `public int price = 25;` | `public float priceEth = 0.0025f;` + `public string priceWei;` |

### Scripts to Modify

1. **`ShopUIController.cs`**
   - Replace PlayerPrefs currency with server-side balance fetch
   - Add wallet connection flow
   - Replace `TryBuy()` with blockchain transaction submission
   - Change currency format from `"g"` to `"ETH"`
   - Replace `int` currency with `decimal`/`float`

2. **`ShopItemCardView.cs`**
   - Change price display from `"{price}g"` to `"{priceEth} ETH"`
   - Add "No wallet" button state
   - Add transaction pending state

3. **`ShopItemData.cs`**
   - Change `int price` to `float priceEth`
   - Add `string priceWei` field
   - Prices should sync from backend API

4. **`AuthService.cs`**
   - Add wallet linking endpoints
   - Add shop API integration
   - Add inventory sync methods

### New Unity Scripts Needed

| Script | Purpose |
|--------|---------|
| `WalletManager.cs` | MetaMask/WalletConnect integration, signing |
| `BlockchainService.cs` | ETH transactions, balance checks |
| `ShopAPIService.cs` | Backend shop API calls (items, purchase, inventory) |
| `InventorySync.cs` | Sync server inventory with local game state |
| `TransactionUI.cs` | Transaction pending/confirmed/failed UI |

---

## Blockchain Integration Architecture

### Purchase Flow (New)

```
┌──────────────┐     ┌──────────────┐     ┌──────────────┐     ┌──────────────┐
│  Unity Game  │     │   Backend    │     │  Blockchain  │     │   Smart      │
│   Client     │     │   Server     │     │   Network    │     │  Contract    │
└──────┬───────┘     └──────┬───────┘     └──────┬───────┘     └──────┬───────┘
       │                    │                    │                    │
       │ 1. GET /shop/items │                    │                    │
       │───────────────────►│                    │                    │
       │ ◄── item catalog ──│                    │                    │
       │                    │                    │                    │
       │ 2. Player clicks   │                    │                    │
       │    "Buy" on item   │                    │                    │
       │                    │                    │                    │
       │ 3. Sign & send ETH │                    │                    │
       │────────────────────┼───────────────────►│                    │
       │                    │                    │──── execute ──────►│
       │                    │                    │ ◄── receipt ───────│
       │                    │                    │                    │
       │ 4. POST /purchase  │                    │                    │
       │   { txHash }       │                    │                    │
       │───────────────────►│                    │                    │
       │                    │ 5. Verify tx ──────►                    │
       │                    │ ◄── confirmed ─────│                    │
       │                    │                    │                    │
       │ ◄── purchase OK ───│                    │                    │
       │                    │ 6. Update DB       │                    │
       │                    │ (inventory +       │                    │
       │                    │  purchase record)  │                    │
       │                    │                    │                    │
       │ 7. GET /inventory  │                    │                    │
       │───────────────────►│                    │                    │
       │ ◄── owned items ───│                    │                    │
       │                    │                    │                    │
       │ 8. Apply items     │                    │                    │
       │    in-game         │                    │                    │
       └────────────────────┴────────────────────┴────────────────────┘
```

### Wallet Linking Flow

```
1. Player registers/logs in (existing auth)
2. Player clicks "Connect Wallet" in Shop
3. Unity opens MetaMask / WalletConnect
4. Player signs a challenge message (nonce from backend)
5. Backend verifies signature → links wallet address to user account
6. Wallet is now ready for purchases
```

### Smart Contract (Outline)

```solidity
// LurkShop.sol — Simplified shop contract
contract LurkShop {
    address public owner;
    
    struct Item {
        string itemId;
        uint256 priceWei;
        bool isActive;
    }
    
    mapping(string => Item) public items;
    
    event ItemPurchased(
        address buyer,
        string itemId,
        uint256 amount,
        uint256 timestamp
    );
    
    function purchaseItem(string calldata itemId) external payable {
        Item memory item = items[itemId];
        require(item.isActive, "Item not available");
        require(msg.value >= item.priceWei, "Insufficient ETH");
        
        emit ItemPurchased(msg.sender, itemId, msg.value, block.timestamp);
    }
    
    function withdraw() external onlyOwner {
        payable(owner).transfer(address(this).balance);
    }
}
```

---

## Implementation Roadmap

### Phase 1: Backend Shop API (No Blockchain Yet)

- [ ] Add `ShopItem`, `Purchase`, `PlayerInventory` models to Prisma schema
- [ ] Create shop service (`shop.service.ts`)
- [ ] Create shop routes (`shop.routes.ts`)
- [ ] Create inventory routes (`inventory.routes.ts`)
- [ ] Seed shop items matching Unity ScriptableObjects
- [ ] Migrate currency from PlayerPrefs to server-side

### Phase 2: Unity Shop → Backend Integration

- [ ] Create `ShopAPIService.cs` to fetch items from backend
- [ ] Replace local PlayerPrefs currency with server balance
- [ ] Change all `"g"` references to `"ETH"` in UI
- [ ] Change `int price` to `float priceEth` in `ShopItemData.cs`
- [ ] Update `ShopUIController.cs` to use API-driven purchases
- [ ] Update `ShopItemCardView.cs` price format
- [ ] Add inventory sync on login/scene load

### Phase 3: Wallet Integration

- [ ] Add `Wallet` model to Prisma schema
- [ ] Create wallet linking API endpoints
- [ ] Add MetaMask / WalletConnect to Unity (via Thirdweb or Nethereum)
- [ ] Create `WalletManager.cs` in Unity
- [ ] Add "Connect Wallet" UI to ShopScene
- [ ] Implement wallet signature verification

### Phase 4: On-Chain Purchases

- [ ] Deploy `LurkShop` smart contract (Sepolia testnet first)
- [ ] Add `ethers.js` to backend for transaction verification
- [ ] Create `BlockchainService.cs` in Unity for sending ETH
- [ ] Implement purchase → verify → grant item flow
- [ ] Add transaction status UI (pending/confirmed/failed)
- [ ] Add transaction history view

### Phase 5: Production Hardening

- [ ] Switch from testnet to mainnet (or L2 like Polygon/Base for lower fees)
- [ ] Add price oracle for ETH/USD conversion
- [ ] Add purchase receipt system
- [ ] Add refund logic for failed transactions
- [ ] Security audit of smart contract
- [ ] Rate limiting on purchase endpoints
- [ ] Admin panel for item/price management

---

## Summary of Files to Change

### Backend (New Files)

| File | Purpose |
|------|---------|
| `prisma/schema.prisma` | Add Wallet, ShopItem, Purchase, PlayerInventory models |
| `src/services/shop.service.ts` | Shop item CRUD, purchase processing |
| `src/services/wallet.service.ts` | Wallet linking, signature verification |
| `src/services/blockchain.service.ts` | On-chain transaction verification |
| `src/routes/shop.routes.ts` | Shop API endpoints |
| `src/routes/wallet.routes.ts` | Wallet API endpoints |
| `src/routes/inventory.routes.ts` | Inventory API endpoints |
| `src/validators/shop.validator.ts` | Purchase/item validation schemas |
| `src/validators/wallet.validator.ts` | Wallet validation schemas |
| `prisma/seed.ts` | Seed shop items into database |

### Unity (Files to Modify)

| File | Change |
|------|--------|
| `Assets/UI/Shop/ShopUIController.cs` | Currency "g" → "ETH", server-side balance, API purchases |
| `Assets/UI/Shop/ShopItemCardView.cs` | Price format "g" → "ETH", new button states |
| `Assets/ScriptableObjects/Shop/ShopItemData.cs` | `int price` → `float priceEth` |
| `Assets/UI/Menus/AuthService.cs` | Add shop/wallet/inventory API methods |
| All `.asset` files in `ScriptableObjects/Shop/` | Update price values to ETH amounts |

### Unity (New Files)

| File | Purpose |
|------|---------|
| `Assets/UI/Shop/ShopAPIService.cs` | Backend shop API communication |
| `Assets/UI/Shop/WalletManager.cs` | Wallet connection & signing |
| `Assets/UI/Shop/BlockchainService.cs` | ETH transaction management |
| `Assets/UI/Shop/TransactionUI.cs` | Transaction status display |
| `Assets/UI/Shop/InventorySync.cs` | Server ↔ local inventory sync |
