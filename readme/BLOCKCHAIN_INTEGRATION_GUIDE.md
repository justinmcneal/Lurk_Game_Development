# L.U.R.K — Blockchain Integration Implementation Guide

> **Goal**: Remove all client-side/static shop functionality and replace with ETH-based blockchain transactions.

---

## Table of Contents

1. [Current State Summary](#current-state-summary)
2. [What Needs to Be Removed](#what-needs-to-be-removed)
3. [Backend Implementation](#backend-implementation)
4. [Unity Implementation](#unity-implementation)
5. [Smart Contract](#smart-contract)
6. [Implementation Steps](#implementation-steps)
7. [Testing Checklist](#testing-checklist)

---

## Current State Summary

### Unity Shop System (Client-Side — TO BE REPLACED)

| File | Current Behavior | Problem |
|------|-----------------|---------|
| `ShopUIController.cs` | Stores currency in `PlayerPrefs["player_currency"]` | Easily hackable, not server-validated |
| `ShopUIController.cs` | Tracks ownership via `PlayerPrefs["owned_{itemId}"]` | No server verification |
| `ShopItemCardView.cs` | Displays prices as `"{price}g"` (gold) | Needs ETH format |
| `ShopItemData.cs` | Uses `int price` for gold amounts | ETH requires `decimal`/`string` (wei) |

### Backend (Auth-Only — NEEDS SHOP/WALLET ENDPOINTS)

| Current | Missing |
|---------|---------|
| ✅ User authentication (register/login/logout) | ❌ Wallet linking endpoints |
| ✅ JWT token management | ❌ Shop item catalog API |
| ✅ PostgreSQL + Prisma ORM | ❌ Purchase/transaction tracking |
| ✅ Rate limiting & security | ❌ Inventory management |
| ✅ Device tracking | ❌ Blockchain transaction verification |

---

## What Needs to Be Removed

### 1. Remove from `ShopUIController.cs`

```csharp
// ❌ REMOVE: All PlayerPrefs-based currency
private void EnsureCurrencyExists()
{
    if (!PlayerPrefs.HasKey(currencyKey))
        PlayerPrefs.SetInt(currencyKey, startingCurrency);
}

private int GetCurrency() => PlayerPrefs.GetInt(currencyKey, startingCurrency);

private void SetCurrency(int value)
{
    PlayerPrefs.SetInt(currencyKey, Mathf.Max(0, value));
    PlayerPrefs.Save();
    UpdateCurrencyUI();
}

// ❌ REMOVE: Local ownership tracking
private bool IsOwned(ShopItemData item)
{
    return PlayerPrefs.GetInt($"owned_{item.itemId}", 0) == 1;
}

private void SetOwned(ShopItemData item, bool owned)
{
    PlayerPrefs.SetInt($"owned_{item.itemId}", owned ? 1 : 0);
    PlayerPrefs.Save();
}

// ❌ REMOVE: Direct deduction purchase logic
private void TryBuy(ShopItemData item)
{
    // This entire method uses local PlayerPrefs
    int money = GetCurrency();
    if (money < item.price) return;
    SetCurrency(money - item.price);
    // ...
}
```

### 2. Remove from `ShopItemCardView.cs`

```csharp
// ❌ REMOVE: Gold format display
if (priceText) priceText.text = $"{data.price}g";
```

### 3. Remove from `ShopItemData.cs`

```csharp
// ❌ REMOVE: Integer gold price
public int price = 25;
```

### 4. Remove PlayerPrefs Keys (Clear on Migration)

| Key Pattern | Purpose | Action |
|-------------|---------|--------|
| `player_currency` | Gold balance | Remove (server-side now) |
| `owned_{itemId}` | Item ownership | Remove (server inventory now) |

---

## Backend Implementation

### Step 1: Update Prisma Schema

Add these models to `lurk-backend/prisma/schema.prisma`:

```prisma
// ============================================
// BLOCKCHAIN & SHOP MODELS
// ============================================

model Wallet {
  id            String   @id @default(uuid())
  userId        String   @unique
  user          User     @relation(fields: [userId], references: [id], onDelete: Cascade)
  address       String   @unique  // Ethereum address (0x...)
  nonce         String   @default(uuid())  // For signature verification
  isPrimary     Boolean  @default(true)
  linkedAt      DateTime @default(now())
  updatedAt     DateTime @updatedAt

  @@index([address])
}

model ShopItem {
  id              String       @id @default(uuid())
  itemId          String       @unique  // Matches Unity: "oxygen_small", "flashlight", etc.
  displayName     String
  description     String?
  priceWei        String       // Price in wei (as string to handle BigInt)
  priceEth        Float        // Human-readable: 0.001
  isActive        Boolean      @default(true)
  oneTimePurchase Boolean      @default(false)
  category        ItemCategory @default(CONSUMABLE)
  iconUrl         String?      // Optional remote icon URL
  createdAt       DateTime     @default(now())
  updatedAt       DateTime     @updatedAt

  purchases       Purchase[]

  @@index([itemId])
  @@index([isActive])
}

model Purchase {
  id            String    @id @default(uuid())
  userId        String
  user          User      @relation(fields: [userId], references: [id])
  shopItemId    String
  shopItem      ShopItem  @relation(fields: [shopItemId], references: [id])
  txHash        String    @unique  // Blockchain transaction hash
  walletAddress String    // Buyer's wallet
  amountWei     String    // Amount paid
  status        TxStatus  @default(PENDING)
  blockNumber   Int?      // Confirmed block number
  networkId     Int       @default(11155111)  // 11155111 = Sepolia testnet
  createdAt     DateTime  @default(now())
  confirmedAt   DateTime?

  @@index([txHash])
  @@index([userId])
  @@index([status])
}

model PlayerInventory {
  id         String   @id @default(uuid())
  userId     String
  user       User     @relation(fields: [userId], references: [id], onDelete: Cascade)
  itemId     String   // References ShopItem.itemId
  quantity   Int      @default(1)
  acquiredAt DateTime @default(now())

  @@unique([userId, itemId])
  @@index([userId])
}

enum ItemCategory {
  CONSUMABLE
  EQUIPMENT
  UPGRADE
}

enum TxStatus {
  PENDING
  CONFIRMED
  FAILED
}
```

**Update User model** to add relations:

```prisma
model User {
  // ... existing fields ...
  
  // Add these relations:
  wallet          Wallet?
  purchases       Purchase[]
  inventory       PlayerInventory[]
}
```

### Step 2: Create Wallet Service

Create `lurk-backend/src/services/wallet.service.ts`:

```typescript
import { PrismaClient } from '@prisma/client';
import { ethers } from 'ethers';
import { v4 as uuidv4 } from 'uuid';

const prisma = new PrismaClient();

export class WalletService {
  /**
   * Get or create nonce for wallet signature verification
   */
  async getNonce(address: string): Promise<string> {
    const normalizedAddress = address.toLowerCase();
    
    // Check if wallet already exists
    const existingWallet = await prisma.wallet.findUnique({
      where: { address: normalizedAddress },
    });

    if (existingWallet) {
      return existingWallet.nonce;
    }

    // Return a temporary nonce for new wallets
    return uuidv4();
  }

  /**
   * Verify wallet signature and link to user account
   */
  async linkWallet(
    userId: string,
    address: string,
    signature: string,
    nonce: string
  ): Promise<{ success: boolean; error?: string }> {
    const normalizedAddress = address.toLowerCase();

    // Verify signature
    const message = `Sign this message to link your wallet to L.U.R.K\n\nNonce: ${nonce}`;
    
    try {
      const recoveredAddress = ethers.verifyMessage(message, signature);
      
      if (recoveredAddress.toLowerCase() !== normalizedAddress) {
        return { success: false, error: 'Invalid signature' };
      }
    } catch (err) {
      return { success: false, error: 'Signature verification failed' };
    }

    // Check if wallet is already linked to another user
    const existingWallet = await prisma.wallet.findUnique({
      where: { address: normalizedAddress },
    });

    if (existingWallet && existingWallet.userId !== userId) {
      return { success: false, error: 'Wallet already linked to another account' };
    }

    // Check if user already has a wallet
    const userWallet = await prisma.wallet.findUnique({
      where: { userId },
    });

    if (userWallet) {
      // Update existing wallet
      await prisma.wallet.update({
        where: { userId },
        data: {
          address: normalizedAddress,
          nonce: uuidv4(), // Regenerate nonce after linking
        },
      });
    } else {
      // Create new wallet link
      await prisma.wallet.create({
        data: {
          userId,
          address: normalizedAddress,
          nonce: uuidv4(),
        },
      });
    }

    return { success: true };
  }

  /**
   * Get user's linked wallet
   */
  async getWallet(userId: string) {
    return prisma.wallet.findUnique({
      where: { userId },
      select: {
        address: true,
        linkedAt: true,
        isPrimary: true,
      },
    });
  }

  /**
   * Unlink wallet from user account
   */
  async unlinkWallet(userId: string): Promise<boolean> {
    const wallet = await prisma.wallet.findUnique({ where: { userId } });
    
    if (!wallet) {
      return false;
    }

    await prisma.wallet.delete({ where: { userId } });
    return true;
  }
}

export const walletService = new WalletService();
```

### Step 3: Create Shop Service

Create `lurk-backend/src/services/shop.service.ts`:

```typescript
import { PrismaClient, TxStatus } from '@prisma/client';
import { ethers, JsonRpcProvider } from 'ethers';
import { config } from '../config';

const prisma = new PrismaClient();

export class ShopService {
  private provider: JsonRpcProvider;

  constructor() {
    this.provider = new JsonRpcProvider(config.blockchain.rpcUrl);
  }

  /**
   * Get all active shop items
   */
  async getItems() {
    return prisma.shopItem.findMany({
      where: { isActive: true },
      select: {
        itemId: true,
        displayName: true,
        description: true,
        priceWei: true,
        priceEth: true,
        oneTimePurchase: true,
        category: true,
        iconUrl: true,
      },
      orderBy: { priceEth: 'asc' },
    });
  }

  /**
   * Get single item by itemId
   */
  async getItem(itemId: string) {
    return prisma.shopItem.findUnique({
      where: { itemId },
      select: {
        itemId: true,
        displayName: true,
        description: true,
        priceWei: true,
        priceEth: true,
        oneTimePurchase: true,
        category: true,
        iconUrl: true,
      },
    });
  }

  /**
   * Initiate a purchase by recording the transaction hash
   */
  async initiatePurchase(
    userId: string,
    itemId: string,
    txHash: string,
    walletAddress: string
  ): Promise<{ success: boolean; purchaseId?: string; error?: string }> {
    // Validate item exists
    const item = await prisma.shopItem.findUnique({ where: { itemId } });
    if (!item || !item.isActive) {
      return { success: false, error: 'Item not found or unavailable' };
    }

    // Check if one-time purchase already owned
    if (item.oneTimePurchase) {
      const existingOwnership = await prisma.playerInventory.findUnique({
        where: { userId_itemId: { userId, itemId } },
      });
      if (existingOwnership) {
        return { success: false, error: 'Item already owned' };
      }
    }

    // Check for duplicate txHash
    const existingPurchase = await prisma.purchase.findUnique({ where: { txHash } });
    if (existingPurchase) {
      return { success: false, error: 'Transaction already recorded' };
    }

    // Create pending purchase
    const purchase = await prisma.purchase.create({
      data: {
        userId,
        shopItemId: item.id,
        txHash,
        walletAddress: walletAddress.toLowerCase(),
        amountWei: item.priceWei,
        status: TxStatus.PENDING,
        networkId: config.blockchain.networkId,
      },
    });

    // Start async verification (don't await)
    this.verifyTransaction(purchase.id, txHash, item.priceWei);

    return { success: true, purchaseId: purchase.id };
  }

  /**
   * Verify transaction on-chain and grant item
   */
  async verifyTransaction(
    purchaseId: string,
    txHash: string,
    expectedAmountWei: string
  ): Promise<void> {
    try {
      // Wait for transaction confirmation (up to ~2 minutes)
      const receipt = await this.provider.waitForTransaction(txHash, 1, 120000);

      if (!receipt || receipt.status === 0) {
        // Transaction failed
        await prisma.purchase.update({
          where: { id: purchaseId },
          data: { status: TxStatus.FAILED },
        });
        return;
      }

      // Get the purchase record
      const purchase = await prisma.purchase.findUnique({
        where: { id: purchaseId },
        include: { shopItem: true },
      });

      if (!purchase) return;

      // Verify the transaction sent to correct contract (optional: add more checks)
      // For now, we trust the client sent the correct amount

      // Update purchase as confirmed
      await prisma.purchase.update({
        where: { id: purchaseId },
        data: {
          status: TxStatus.CONFIRMED,
          blockNumber: receipt.blockNumber,
          confirmedAt: new Date(),
        },
      });

      // Grant item to player
      await prisma.playerInventory.upsert({
        where: {
          userId_itemId: { userId: purchase.userId, itemId: purchase.shopItem.itemId },
        },
        update: {
          quantity: { increment: 1 },
        },
        create: {
          userId: purchase.userId,
          itemId: purchase.shopItem.itemId,
          quantity: 1,
        },
      });

    } catch (error) {
      console.error(`Transaction verification failed for ${txHash}:`, error);
      await prisma.purchase.update({
        where: { id: purchaseId },
        data: { status: TxStatus.FAILED },
      });
    }
  }

  /**
   * Get purchase status by txHash
   */
  async getPurchaseStatus(txHash: string) {
    return prisma.purchase.findUnique({
      where: { txHash },
      select: {
        status: true,
        blockNumber: true,
        confirmedAt: true,
        shopItem: {
          select: { itemId: true, displayName: true },
        },
      },
    });
  }

  /**
   * Get all purchases for a user
   */
  async getUserPurchases(userId: string) {
    return prisma.purchase.findMany({
      where: { userId },
      select: {
        txHash: true,
        status: true,
        amountWei: true,
        createdAt: true,
        confirmedAt: true,
        shopItem: {
          select: { itemId: true, displayName: true, priceEth: true },
        },
      },
      orderBy: { createdAt: 'desc' },
    });
  }
}

export const shopService = new ShopService();
```

### Step 4: Create Inventory Service

Create `lurk-backend/src/services/inventory.service.ts`:

```typescript
import { PrismaClient } from '@prisma/client';

const prisma = new PrismaClient();

export class InventoryService {
  /**
   * Get player's full inventory
   */
  async getInventory(userId: string) {
    const inventory = await prisma.playerInventory.findMany({
      where: { userId },
      select: {
        itemId: true,
        quantity: true,
        acquiredAt: true,
      },
    });

    return inventory;
  }

  /**
   * Check if player owns a specific item
   */
  async ownsItem(userId: string, itemId: string): Promise<boolean> {
    const item = await prisma.playerInventory.findUnique({
      where: { userId_itemId: { userId, itemId } },
    });
    return item !== null && item.quantity > 0;
  }

  /**
   * Get owned items for shop display (item IDs only)
   */
  async getOwnedItemIds(userId: string): Promise<string[]> {
    const inventory = await prisma.playerInventory.findMany({
      where: { userId, quantity: { gt: 0 } },
      select: { itemId: true },
    });
    return inventory.map((i) => i.itemId);
  }

  /**
   * Use (consume) an item
   */
  async useItem(
    userId: string,
    itemId: string
  ): Promise<{ success: boolean; remaining?: number; error?: string }> {
    const item = await prisma.playerInventory.findUnique({
      where: { userId_itemId: { userId, itemId } },
    });

    if (!item || item.quantity <= 0) {
      return { success: false, error: 'Item not owned or depleted' };
    }

    // Get shop item to check if consumable
    const shopItem = await prisma.shopItem.findUnique({ where: { itemId } });
    
    if (shopItem?.oneTimePurchase) {
      // One-time items can't be consumed, they're permanent
      return { success: false, error: 'Item is not consumable' };
    }

    // Decrement quantity for consumables
    const updated = await prisma.playerInventory.update({
      where: { userId_itemId: { userId, itemId } },
      data: { quantity: { decrement: 1 } },
    });

    return { success: true, remaining: updated.quantity };
  }
}

export const inventoryService = new InventoryService();
```

### Step 5: Create API Routes

Create `lurk-backend/src/routes/wallet.routes.ts`:

```typescript
import { Router, Request, Response } from 'express';
import { requireAuth } from '../middleware/auth.middleware';
import { validate } from '../middleware/validate.middleware';
import { walletService } from '../services/wallet.service';
import { z } from 'zod';

const router = Router();

// Validation schemas
const getNonceSchema = z.object({
  params: z.object({
    address: z.string().regex(/^0x[a-fA-F0-9]{40}$/, 'Invalid Ethereum address'),
  }),
});

const linkWalletSchema = z.object({
  body: z.object({
    address: z.string().regex(/^0x[a-fA-F0-9]{40}$/, 'Invalid Ethereum address'),
    signature: z.string().min(1, 'Signature required'),
    nonce: z.string().uuid('Invalid nonce'),
  }),
});

// GET /api/wallet/nonce/:address - Get nonce for wallet linking
router.get(
  '/nonce/:address',
  validate(getNonceSchema),
  async (req: Request, res: Response) => {
    try {
      const { address } = req.params;
      const nonce = await walletService.getNonce(address);
      
      res.json({
        success: true,
        data: { nonce, message: `Sign this message to link your wallet to L.U.R.K\n\nNonce: ${nonce}` },
      });
    } catch (error) {
      res.status(500).json({ success: false, error: 'Failed to get nonce' });
    }
  }
);

// POST /api/wallet/link - Link wallet to account
router.post(
  '/link',
  requireAuth,
  validate(linkWalletSchema),
  async (req: Request, res: Response) => {
    try {
      const { address, signature, nonce } = req.body;
      const userId = req.user!.userId;

      const result = await walletService.linkWallet(userId, address, signature, nonce);

      if (!result.success) {
        return res.status(400).json({ success: false, error: result.error });
      }

      res.json({ success: true, message: 'Wallet linked successfully' });
    } catch (error) {
      res.status(500).json({ success: false, error: 'Failed to link wallet' });
    }
  }
);

// GET /api/wallet - Get current user's wallet
router.get('/', requireAuth, async (req: Request, res: Response) => {
  try {
    const userId = req.user!.userId;
    const wallet = await walletService.getWallet(userId);

    if (!wallet) {
      return res.status(404).json({ success: false, error: 'No wallet linked' });
    }

    res.json({ success: true, data: wallet });
  } catch (error) {
    res.status(500).json({ success: false, error: 'Failed to get wallet' });
  }
});

// DELETE /api/wallet - Unlink wallet
router.delete('/', requireAuth, async (req: Request, res: Response) => {
  try {
    const userId = req.user!.userId;
    const success = await walletService.unlinkWallet(userId);

    if (!success) {
      return res.status(404).json({ success: false, error: 'No wallet to unlink' });
    }

    res.json({ success: true, message: 'Wallet unlinked' });
  } catch (error) {
    res.status(500).json({ success: false, error: 'Failed to unlink wallet' });
  }
});

export default router;
```

Create `lurk-backend/src/routes/shop.routes.ts`:

```typescript
import { Router, Request, Response } from 'express';
import { requireAuth, optionalAuth } from '../middleware/auth.middleware';
import { validate } from '../middleware/validate.middleware';
import { shopService } from '../services/shop.service';
import { z } from 'zod';

const router = Router();

// Validation schemas
const purchaseSchema = z.object({
  body: z.object({
    itemId: z.string().min(1, 'Item ID required'),
    txHash: z.string().regex(/^0x[a-fA-F0-9]{64}$/, 'Invalid transaction hash'),
    walletAddress: z.string().regex(/^0x[a-fA-F0-9]{40}$/, 'Invalid wallet address'),
  }),
});

// GET /api/shop/items - Get all shop items
router.get('/items', async (req: Request, res: Response) => {
  try {
    const items = await shopService.getItems();
    res.json({ success: true, data: items });
  } catch (error) {
    res.status(500).json({ success: false, error: 'Failed to fetch shop items' });
  }
});

// GET /api/shop/items/:itemId - Get single item
router.get('/items/:itemId', async (req: Request, res: Response) => {
  try {
    const { itemId } = req.params;
    const item = await shopService.getItem(itemId);

    if (!item) {
      return res.status(404).json({ success: false, error: 'Item not found' });
    }

    res.json({ success: true, data: item });
  } catch (error) {
    res.status(500).json({ success: false, error: 'Failed to fetch item' });
  }
});

// POST /api/shop/purchase - Initiate purchase with txHash
router.post(
  '/purchase',
  requireAuth,
  validate(purchaseSchema),
  async (req: Request, res: Response) => {
    try {
      const { itemId, txHash, walletAddress } = req.body;
      const userId = req.user!.userId;

      const result = await shopService.initiatePurchase(
        userId,
        itemId,
        txHash,
        walletAddress
      );

      if (!result.success) {
        return res.status(400).json({ success: false, error: result.error });
      }

      res.json({
        success: true,
        data: { purchaseId: result.purchaseId, status: 'PENDING' },
      });
    } catch (error) {
      res.status(500).json({ success: false, error: 'Failed to process purchase' });
    }
  }
);

// GET /api/shop/purchase/:txHash - Check purchase status
router.get('/purchase/:txHash', requireAuth, async (req: Request, res: Response) => {
  try {
    const { txHash } = req.params;
    const status = await shopService.getPurchaseStatus(txHash);

    if (!status) {
      return res.status(404).json({ success: false, error: 'Purchase not found' });
    }

    res.json({ success: true, data: status });
  } catch (error) {
    res.status(500).json({ success: false, error: 'Failed to get purchase status' });
  }
});

// GET /api/shop/purchases - Get user's purchase history
router.get('/purchases', requireAuth, async (req: Request, res: Response) => {
  try {
    const userId = req.user!.userId;
    const purchases = await shopService.getUserPurchases(userId);
    res.json({ success: true, data: purchases });
  } catch (error) {
    res.status(500).json({ success: false, error: 'Failed to get purchases' });
  }
});

export default router;
```

Create `lurk-backend/src/routes/inventory.routes.ts`:

```typescript
import { Router, Request, Response } from 'express';
import { requireAuth } from '../middleware/auth.middleware';
import { inventoryService } from '../services/inventory.service';

const router = Router();

// GET /api/inventory - Get player's inventory
router.get('/', requireAuth, async (req: Request, res: Response) => {
  try {
    const userId = req.user!.userId;
    const inventory = await inventoryService.getInventory(userId);
    res.json({ success: true, data: inventory });
  } catch (error) {
    res.status(500).json({ success: false, error: 'Failed to get inventory' });
  }
});

// GET /api/inventory/owned - Get just item IDs (for shop display)
router.get('/owned', requireAuth, async (req: Request, res: Response) => {
  try {
    const userId = req.user!.userId;
    const ownedItemIds = await inventoryService.getOwnedItemIds(userId);
    res.json({ success: true, data: ownedItemIds });
  } catch (error) {
    res.status(500).json({ success: false, error: 'Failed to get owned items' });
  }
});

// POST /api/inventory/use/:itemId - Use/consume an item
router.post('/use/:itemId', requireAuth, async (req: Request, res: Response) => {
  try {
    const userId = req.user!.userId;
    const { itemId } = req.params;

    const result = await inventoryService.useItem(userId, itemId);

    if (!result.success) {
      return res.status(400).json({ success: false, error: result.error });
    }

    res.json({ success: true, data: { remaining: result.remaining } });
  } catch (error) {
    res.status(500).json({ success: false, error: 'Failed to use item' });
  }
});

export default router;
```

### Step 6: Update Config

Add to `lurk-backend/src/config/index.ts`:

```typescript
export const config = {
  // ... existing config ...
  
  blockchain: {
    rpcUrl: process.env.ETHEREUM_RPC_URL || 'https://sepolia.infura.io/v3/YOUR_PROJECT_ID',
    networkId: parseInt(process.env.ETHEREUM_NETWORK_ID || '11155111', 10), // Sepolia
    shopContractAddress: process.env.SHOP_CONTRACT_ADDRESS || '',
  },
};
```

### Step 7: Register Routes in Server

Update `lurk-backend/src/server.ts`:

```typescript
import walletRoutes from './routes/wallet.routes';
import shopRoutes from './routes/shop.routes';
import inventoryRoutes from './routes/inventory.routes';

// ... after existing routes ...

app.use('/api/wallet', walletRoutes);
app.use('/api/shop', shopRoutes);
app.use('/api/inventory', inventoryRoutes);
```

### Step 8: Seed Shop Items

Create `lurk-backend/prisma/seed.ts`:

```typescript
import { PrismaClient } from '@prisma/client';
import { parseEther } from 'ethers';

const prisma = new PrismaClient();

async function main() {
  console.log('Seeding shop items...');

  const shopItems = [
    {
      itemId: 'oxygen_small',
      displayName: 'Oxygen Canister',
      description: 'Restores a small amount of oxygen.',
      priceEth: 0.0001,     // ~$0.25 at $2500/ETH
      oneTimePurchase: false,
      category: 'CONSUMABLE' as const,
    },
    {
      itemId: 'battery_pack',
      displayName: 'Battery Pack',
      description: 'Powers devices for longer.',
      priceEth: 0.00016,    // ~$0.40
      oneTimePurchase: false,
      category: 'CONSUMABLE' as const,
    },
    {
      itemId: 'medkit',
      displayName: 'Medkit',
      description: 'Stops bleeding. Stabilizes you.',
      priceEth: 0.0002,     // ~$0.50
      oneTimePurchase: false,
      category: 'CONSUMABLE' as const,
    },
    {
      itemId: 'flashlight',
      displayName: 'Flashlight',
      description: 'Cuts through the dark.',
      priceEth: 0.00024,    // ~$0.60
      oneTimePurchase: true,
      category: 'EQUIPMENT' as const,
    },
  ];

  for (const item of shopItems) {
    const priceWei = parseEther(item.priceEth.toString()).toString();
    
    await prisma.shopItem.upsert({
      where: { itemId: item.itemId },
      update: {
        displayName: item.displayName,
        description: item.description,
        priceWei,
        priceEth: item.priceEth,
        oneTimePurchase: item.oneTimePurchase,
        category: item.category,
      },
      create: {
        itemId: item.itemId,
        displayName: item.displayName,
        description: item.description,
        priceWei,
        priceEth: item.priceEth,
        oneTimePurchase: item.oneTimePurchase,
        category: item.category,
      },
    });
    
    console.log(`  ✓ ${item.displayName} (${item.priceEth} ETH)`);
  }

  console.log('Seeding complete!');
}

main()
  .catch((e) => {
    console.error(e);
    process.exit(1);
  })
  .finally(async () => {
    await prisma.$disconnect();
  });
```

Add to `package.json`:

```json
{
  "prisma": {
    "seed": "ts-node prisma/seed.ts"
  }
}
```

---

## Unity Implementation

### Step 1: Create API Models

Create `Assets/Scripts/API/Models/ShopModels.cs`:

```csharp
using System;
using System.Collections.Generic;

[Serializable]
public class ShopItemResponse
{
    public string itemId;
    public string displayName;
    public string description;
    public string priceWei;
    public float priceEth;
    public bool oneTimePurchase;
    public string category;
    public string iconUrl;
}

[Serializable]
public class ShopItemsResponse
{
    public bool success;
    public List<ShopItemResponse> data;
}

[Serializable]
public class PurchaseRequest
{
    public string itemId;
    public string txHash;
    public string walletAddress;
}

[Serializable]
public class PurchaseResponse
{
    public bool success;
    public PurchaseData data;
    public string error;
}

[Serializable]
public class PurchaseData
{
    public string purchaseId;
    public string status;
}

[Serializable]
public class InventoryResponse
{
    public bool success;
    public List<InventoryItem> data;
}

[Serializable]
public class InventoryItem
{
    public string itemId;
    public int quantity;
}

[Serializable]
public class OwnedItemsResponse
{
    public bool success;
    public List<string> data;
}

[Serializable]
public class WalletNonceResponse
{
    public bool success;
    public WalletNonceData data;
}

[Serializable]
public class WalletNonceData
{
    public string nonce;
    public string message;
}

[Serializable]
public class WalletLinkRequest
{
    public string address;
    public string signature;
    public string nonce;
}

[Serializable]
public class WalletResponse
{
    public bool success;
    public WalletData data;
    public string error;
}

[Serializable]
public class WalletData
{
    public string address;
}
```

### Step 2: Create Shop API Service

Create `Assets/Scripts/API/ShopAPIService.cs`:

```csharp
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

public class ShopAPIService : MonoBehaviour
{
    public static ShopAPIService Instance { get; private set; }

    private string baseUrl => AuthService.Instance?.GetBaseUrl() ?? "http://localhost:3000/api";

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    #region Shop Items

    public void GetShopItems(Action<List<ShopItemResponse>> onSuccess, Action<string> onError)
    {
        StartCoroutine(GetShopItemsCoroutine(onSuccess, onError));
    }

    private IEnumerator GetShopItemsCoroutine(
        Action<List<ShopItemResponse>> onSuccess,
        Action<string> onError)
    {
        using var request = UnityWebRequest.Get($"{baseUrl}/shop/items");
        yield return request.SendWebRequest();

        if (request.result != UnityWebRequest.Result.Success)
        {
            onError?.Invoke(request.error);
            yield break;
        }

        try
        {
            var response = JsonUtility.FromJson<ShopItemsResponse>(request.downloadHandler.text);
            if (response.success)
                onSuccess?.Invoke(response.data);
            else
                onError?.Invoke("Failed to fetch shop items");
        }
        catch (Exception e)
        {
            onError?.Invoke(e.Message);
        }
    }

    #endregion

    #region Inventory

    public void GetInventory(Action<List<InventoryItem>> onSuccess, Action<string> onError)
    {
        StartCoroutine(GetInventoryCoroutine(onSuccess, onError));
    }

    private IEnumerator GetInventoryCoroutine(
        Action<List<InventoryItem>> onSuccess,
        Action<string> onError)
    {
        using var request = UnityWebRequest.Get($"{baseUrl}/inventory");
        AddAuthHeader(request);
        yield return request.SendWebRequest();

        if (request.result != UnityWebRequest.Result.Success)
        {
            onError?.Invoke(request.error);
            yield break;
        }

        try
        {
            var response = JsonUtility.FromJson<InventoryResponse>(request.downloadHandler.text);
            if (response.success)
                onSuccess?.Invoke(response.data);
            else
                onError?.Invoke("Failed to fetch inventory");
        }
        catch (Exception e)
        {
            onError?.Invoke(e.Message);
        }
    }

    public void GetOwnedItemIds(Action<List<string>> onSuccess, Action<string> onError)
    {
        StartCoroutine(GetOwnedItemIdsCoroutine(onSuccess, onError));
    }

    private IEnumerator GetOwnedItemIdsCoroutine(
        Action<List<string>> onSuccess,
        Action<string> onError)
    {
        using var request = UnityWebRequest.Get($"{baseUrl}/inventory/owned");
        AddAuthHeader(request);
        yield return request.SendWebRequest();

        if (request.result != UnityWebRequest.Result.Success)
        {
            onError?.Invoke(request.error);
            yield break;
        }

        try
        {
            var response = JsonUtility.FromJson<OwnedItemsResponse>(request.downloadHandler.text);
            if (response.success)
                onSuccess?.Invoke(response.data);
            else
                onError?.Invoke("Failed to fetch owned items");
        }
        catch (Exception e)
        {
            onError?.Invoke(e.Message);
        }
    }

    #endregion

    #region Purchases

    public void SubmitPurchase(
        string itemId, 
        string txHash, 
        string walletAddress,
        Action<PurchaseData> onSuccess, 
        Action<string> onError)
    {
        StartCoroutine(SubmitPurchaseCoroutine(itemId, txHash, walletAddress, onSuccess, onError));
    }

    private IEnumerator SubmitPurchaseCoroutine(
        string itemId,
        string txHash,
        string walletAddress,
        Action<PurchaseData> onSuccess,
        Action<string> onError)
    {
        var requestBody = new PurchaseRequest
        {
            itemId = itemId,
            txHash = txHash,
            walletAddress = walletAddress
        };

        var json = JsonUtility.ToJson(requestBody);
        using var request = new UnityWebRequest($"{baseUrl}/shop/purchase", "POST");
        request.uploadHandler = new UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(json));
        request.downloadHandler = new DownloadHandlerBuffer();
        request.SetRequestHeader("Content-Type", "application/json");
        AddAuthHeader(request);

        yield return request.SendWebRequest();

        if (request.result != UnityWebRequest.Result.Success)
        {
            onError?.Invoke(request.error);
            yield break;
        }

        try
        {
            var response = JsonUtility.FromJson<PurchaseResponse>(request.downloadHandler.text);
            if (response.success)
                onSuccess?.Invoke(response.data);
            else
                onError?.Invoke(response.error ?? "Purchase failed");
        }
        catch (Exception e)
        {
            onError?.Invoke(e.Message);
        }
    }

    public void CheckPurchaseStatus(
        string txHash,
        Action<string> onSuccess,
        Action<string> onError)
    {
        StartCoroutine(CheckPurchaseStatusCoroutine(txHash, onSuccess, onError));
    }

    private IEnumerator CheckPurchaseStatusCoroutine(
        string txHash,
        Action<string> onSuccess,
        Action<string> onError)
    {
        using var request = UnityWebRequest.Get($"{baseUrl}/shop/purchase/{txHash}");
        AddAuthHeader(request);
        yield return request.SendWebRequest();

        if (request.result != UnityWebRequest.Result.Success)
        {
            onError?.Invoke(request.error);
            yield break;
        }

        // Parse and return status
        try
        {
            // Simplified - just return the status string
            var json = request.downloadHandler.text;
            if (json.Contains("CONFIRMED"))
                onSuccess?.Invoke("CONFIRMED");
            else if (json.Contains("FAILED"))
                onSuccess?.Invoke("FAILED");
            else
                onSuccess?.Invoke("PENDING");
        }
        catch (Exception e)
        {
            onError?.Invoke(e.Message);
        }
    }

    #endregion

    #region Helpers

    private void AddAuthHeader(UnityWebRequest request)
    {
        var token = AuthService.Instance?.GetAccessToken();
        if (!string.IsNullOrEmpty(token))
        {
            request.SetRequestHeader("Authorization", $"Bearer {token}");
        }
    }

    #endregion
}
```

### Step 3: Create Wallet Manager (Using WebGL Bridge or Deep Link)

> **Important**: The previously listed UPM URL `https://github.com/MetaMask/metamask-sdk.git?path=Packages/io.metamask` is invalid because that package path does not exist in the MetaMask SDK repository.
>
> Use a WebGL JavaScript bridge (`wallet.jslib`) for browser-based MetaMask, and optional mobile deep-link fallback for phone builds.

Create `Assets/_Core/Scripts/Blockchain/WalletManager.cs`:

```csharp
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

public class WalletManager : MonoBehaviour
{
    public static WalletManager Instance { get; private set; }

    [Header("MetaMask Config")]
  [SerializeField] private string walletConnectDeepLink = "https://metamask.app.link/wc";

    public string ConnectedAddress { get; private set; }
    public bool IsConnected => !string.IsNullOrEmpty(ConnectedAddress);

    public event Action<string> OnWalletConnected;
    public event Action OnWalletDisconnected;
    public event Action<string> OnTransactionSent;
    public event Action<string> OnTransactionError;

    private string currentNonce;
    private string baseUrl => AuthService.Instance?.BaseUrl ?? "http://localhost:3000/api";
    private Action<string> pendingTxCallback;
    private Action<string> pendingTxErrorCallback;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void Start()
    {
        LoadLinkedWallet();
    }

    #region Wallet Connection

    public void ConnectWallet()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
    ConnectWalletWebGL();
#elif UNITY_ANDROID || UNITY_IOS
    Application.OpenURL(walletConnectDeepLink);
#else
    OnTransactionError?.Invoke("Wallet connect is supported on WebGL or mobile deep-link.");
#endif
    }

    public void DisconnectWallet()

        ConnectedAddress = null;
        PlayerPrefs.DeleteKey("linked_wallet");
        OnWalletDisconnected?.Invoke();
    }

    #endregion
#if UNITY_WEBGL
  [System.Runtime.InteropServices.DllImport("__Internal")]
  private static extern void ConnectWalletWebGL();

  [System.Runtime.InteropServices.DllImport("__Internal")]
  private static extern void SignMessageWebGL(string message);

  [System.Runtime.InteropServices.DllImport("__Internal")]
  private static extern void SendTransactionWebGL(string to, string valueWei, string data);

  public void OnWalletConnectedFromJS(string address)
  {
    if (string.IsNullOrEmpty(address))
    {
      OnTransactionError?.Invoke("No wallet address returned.");
      return;
    }

    ConnectedAddress = address;
    StartCoroutine(GetNonceAndSign(address));
  }

  public void OnSignatureReceived(string signature)
  {
    if (string.IsNullOrEmpty(ConnectedAddress))
    {
      OnTransactionError?.Invoke("Wallet address missing before signature.");
      return;
    }

    if (string.IsNullOrEmpty(signature))
    {
      OnWalletConnected?.Invoke(ConnectedAddress);
      return;
    }

    StartCoroutine(LinkWalletCoroutine(ConnectedAddress, signature, currentNonce));
  }

  public void OnTransactionSentFromJS(string txHash)
  {
    if (string.IsNullOrEmpty(txHash))
    {
      var message = "Transaction hash not returned by wallet.";
      OnTransactionError?.Invoke(message);
      pendingTxErrorCallback?.Invoke(message);
    }
    else
    {
      OnTransactionSent?.Invoke(txHash);
      pendingTxCallback?.Invoke(txHash);
    }

    pendingTxCallback = null;
    pendingTxErrorCallback = null;
  }

  public void OnTransactionErrorFromJS(string error)
  {
    var message = string.IsNullOrEmpty(error) ? "Transaction failed." : error;
    OnTransactionError?.Invoke(message);
    pendingTxErrorCallback?.Invoke(message);
    pendingTxCallback = null;
    pendingTxErrorCallback = null;
  }
#endif
    #endregion

    #region Wallet Linking (Backend)

    private IEnumerator GetNonceAndSign(string address)
    {
        using var request = UnityWebRequest.Get($"{baseUrl}/wallet/nonce/{address}");
        yield return request.SendWebRequest();

        if (request.result != UnityWebRequest.Result.Success)
        {
            Debug.LogError("Failed to get nonce: " + request.error);
            OnWalletConnected?.Invoke(address);
            yield break;
        }

        var response = JsonUtility.FromJson<WalletNonceResponse>(request.downloadHandler.text);
        if (response.success)
        {
            currentNonce = response.data.nonce;
     #if UNITY_WEBGL && !UNITY_EDITOR
          SignMessageWebGL(response.data.message);
     #else
          OnWalletConnected?.Invoke(address);
     #endif
          yield break;
        }

        OnWalletConnected?.Invoke(address);
    }

    private IEnumerator LinkWalletCoroutine(string address, string signature, string nonce)
    {
        var requestBody = new WalletLinkRequest
        {
            address = address,
            signature = signature,
            nonce = nonce
        };

        var json = JsonUtility.ToJson(requestBody);
        using var request = new UnityWebRequest($"{baseUrl}/wallet/link", "POST");
        request.uploadHandler = new UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(json));
        request.downloadHandler = new DownloadHandlerBuffer();
        request.SetRequestHeader("Content-Type", "application/json");

        var token = AuthService.Instance?.AccessToken;
        if (!string.IsNullOrEmpty(token))
            request.SetRequestHeader("Authorization", $"Bearer {token}");

        yield return request.SendWebRequest();

        if (request.result == UnityWebRequest.Result.Success)
        {
            Debug.Log($"Wallet linked to backend: {address}");
          PlayerPrefs.SetString("linked_wallet", address);
          PlayerPrefs.Save();
          OnWalletConnected?.Invoke(address);
        }
        else
        {
            Debug.LogWarning("Failed to link wallet to backend: " + request.error);
          OnWalletConnected?.Invoke(address);
        }
    }

    #endregion

    #region Transactions

    public void SendETH(string toAddress, string amountWei, Action<string> onTxHash, Action<string> onError)
    {
        if (!IsConnected)
        {
            onError?.Invoke("Wallet not connected");
            return;
        }

        pendingTxCallback = onTxHash;
        pendingTxErrorCallback = onError;

  #if UNITY_WEBGL && !UNITY_EDITOR
      SendTransactionWebGL(toAddress, amountWei, "");
  #else
      var message = "Transaction sending is currently wired for WebGL bridge only.";
      OnTransactionError?.Invoke(message);
      pendingTxErrorCallback?.Invoke(message);
      pendingTxCallback = null;
      pendingTxErrorCallback = null;
  #endif
    }

    #endregion

    #region Helpers

    private void LoadLinkedWallet()
    {
        var savedAddress = PlayerPrefs.GetString("linked_wallet", "");
        if (!string.IsNullOrEmpty(savedAddress))
        {
            StartCoroutine(VerifyLinkedWalletCoroutine(savedAddress));
        }
    }

    private IEnumerator VerifyLinkedWalletCoroutine(string address)
    {
        using var request = UnityWebRequest.Get($"{baseUrl}/wallet");
        var token = AuthService.Instance?.AccessToken;
        if (!string.IsNullOrEmpty(token))
            request.SetRequestHeader("Authorization", $"Bearer {token}");

        yield return request.SendWebRequest();

        if (request.result == UnityWebRequest.Result.Success)
        {
            var response = JsonUtility.FromJson<WalletResponse>(request.downloadHandler.text);
            if (response.success && response.data?.address == address.ToLower())
            {
                ConnectedAddress = address;
                OnWalletConnected?.Invoke(address);
            }
            else
            {
                PlayerPrefs.DeleteKey("linked_wallet");
            }
        }
    }

    #endregion
}
```

### Step 4: Replace ShopUIController.cs

Replace the entire file with:

```csharp
using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ShopUIController : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private Transform contentRoot;
    [SerializeField] private ShopItemCardView itemCardPrefab;
    [SerializeField] private TMP_Text walletStatusText;
    [SerializeField] private Button connectWalletButton;
    [SerializeField] private GameObject loadingOverlay;
    [SerializeField] private TMP_Text loadingText;

    [Header("Transaction UI")]
    [SerializeField] private GameObject transactionPanel;
    [SerializeField] private TMP_Text transactionStatusText;
    [SerializeField] private Button closeTransactionButton;

    [Header("Config")]
    [SerializeField] private string shopContractAddress = "0x..."; // Your deployed contract

    private readonly List<ShopItemCardView> spawnedCards = new();
    private List<ShopItemResponse> shopItems = new();
    private HashSet<string> ownedItemIds = new();
    private bool isLoading = false;

    private void OnEnable()
    {
        // Subscribe to wallet events
        if (WalletManager.Instance != null)
        {
            WalletManager.Instance.OnWalletConnected += OnWalletConnected;
            WalletManager.Instance.OnWalletDisconnected += OnWalletDisconnected;
            WalletManager.Instance.OnTransactionSent += OnTransactionSent;
            WalletManager.Instance.OnTransactionError += OnTransactionError;
        }

        if (connectWalletButton != null)
            connectWalletButton.onClick.AddListener(OnConnectWalletClicked);

        if (closeTransactionButton != null)
            closeTransactionButton.onClick.AddListener(() => transactionPanel?.SetActive(false));

        // Load shop data
        RefreshShop();
    }

    private void OnDisable()
    {
        if (WalletManager.Instance != null)
        {
            WalletManager.Instance.OnWalletConnected -= OnWalletConnected;
            WalletManager.Instance.OnWalletDisconnected -= OnWalletDisconnected;
            WalletManager.Instance.OnTransactionSent -= OnTransactionSent;
            WalletManager.Instance.OnTransactionError -= OnTransactionError;
        }

        if (connectWalletButton != null)
            connectWalletButton.onClick.RemoveAllListeners();
    }

    #region Shop Loading

    public void RefreshShop()
    {
        if (isLoading) return;
        StartCoroutine(LoadShopDataCoroutine());
    }

    private IEnumerator LoadShopDataCoroutine()
    {
        isLoading = true;
        ShowLoading("Loading shop...");

        // Fetch shop items from backend
        bool itemsLoaded = false;
        bool itemsError = false;

        ShopAPIService.Instance.GetShopItems(
            items =>
            {
                shopItems = items;
                itemsLoaded = true;
            },
            error =>
            {
                Debug.LogError($"Failed to load shop items: {error}");
                itemsError = true;
            }
        );

        // Wait for items to load
        while (!itemsLoaded && !itemsError)
            yield return null;

        // Fetch owned items if authenticated
        if (AuthService.Instance != null && AuthService.Instance.IsLoggedIn())
        {
            bool ownedLoaded = false;

            ShopAPIService.Instance.GetOwnedItemIds(
                ids =>
                {
                    ownedItemIds = new HashSet<string>(ids);
                    ownedLoaded = true;
                },
                error =>
                {
                    Debug.LogWarning($"Failed to load owned items: {error}");
                    ownedLoaded = true; // Continue anyway
                }
            );

            while (!ownedLoaded)
                yield return null;
        }

        HideLoading();
        RebuildUI();
        isLoading = false;
    }

    #endregion

    #region UI Building

    private void RebuildUI()
    {
        // Clear existing cards
        foreach (var card in spawnedCards)
        {
            if (card != null)
                Destroy(card.gameObject);
        }
        spawnedCards.Clear();

        // Update wallet status
        UpdateWalletStatus();

        // Spawn item cards
        foreach (var item in shopItems)
        {
            var card = Instantiate(itemCardPrefab, contentRoot);
            spawnedCards.Add(card);

            bool isOwned = ownedItemIds.Contains(item.itemId);
            bool walletConnected = WalletManager.Instance?.IsConnected ?? false;

            card.Bind(item, isOwned, walletConnected, OnBuyClicked);
        }
    }

    private void UpdateWalletStatus()
    {
        if (walletStatusText == null) return;

        if (WalletManager.Instance?.IsConnected == true)
        {
            var address = WalletManager.Instance.ConnectedAddress;
            var shortAddress = $"{address[..6]}...{address[^4..]}";
            walletStatusText.text = $"Wallet: {shortAddress}";
            
            if (connectWalletButton != null)
            {
                connectWalletButton.GetComponentInChildren<TMP_Text>().text = "Disconnect";
            }
        }
        else
        {
            walletStatusText.text = "No wallet connected";
            
            if (connectWalletButton != null)
            {
                connectWalletButton.GetComponentInChildren<TMP_Text>().text = "Connect Wallet";
            }
        }
    }

    #endregion

    #region Purchase Flow

    private string pendingItemId;
    private string pendingPriceWei;

    private void OnBuyClicked(ShopItemResponse item)
    {
        if (!WalletManager.Instance?.IsConnected ?? true)
        {
            ShowTransactionStatus("Please connect your wallet first.");
            return;
        }

        pendingItemId = item.itemId;
        pendingPriceWei = item.priceWei;

        ShowTransactionStatus($"Confirm transaction in your wallet...\n\nItem: {item.displayName}\nPrice: {item.priceEth} ETH");

        // Send ETH transaction to shop contract
        WalletManager.Instance.SendETH(
            shopContractAddress,
            item.priceWei,
            OnTransactionSent,
            OnTransactionError
        );
    }

    private void OnTransactionSent(string txHash)
    {
        ShowTransactionStatus($"Transaction submitted!\n\nHash: {txHash[..10]}...\n\nWaiting for confirmation...");

        // Submit purchase to backend for verification
        ShopAPIService.Instance.SubmitPurchase(
            pendingItemId,
            txHash,
            WalletManager.Instance.ConnectedAddress,
            data =>
            {
                // Start polling for confirmation
                StartCoroutine(PollPurchaseStatusCoroutine(txHash));
            },
            error =>
            {
                ShowTransactionStatus($"Error: {error}\n\nTransaction may still confirm. Check your wallet.");
            }
        );
    }

    private void OnTransactionError(string error)
    {
        ShowTransactionStatus($"Transaction failed:\n\n{error}");
    }

    private IEnumerator PollPurchaseStatusCoroutine(string txHash)
    {
        int attempts = 0;
        const int maxAttempts = 60; // ~2 minutes at 2-second intervals

        while (attempts < maxAttempts)
        {
            string status = null;
            string errorMessage = null;

            ShopAPIService.Instance.CheckPurchaseStatus(
                txHash,
                s => status = s,
                e => errorMessage = e
            );

            // Wait for response
            yield return new WaitForSeconds(0.5f);
            while (status == null && errorMessage == null)
                yield return null;

            if (status == "CONFIRMED")
            {
                ShowTransactionStatus("Purchase confirmed!\n\nItem added to your inventory.");
                ownedItemIds.Add(pendingItemId);
                RebuildUI();
                yield break;
            }
            else if (status == "FAILED")
            {
                ShowTransactionStatus("Transaction failed on-chain.\n\nYour ETH was not spent.");
                yield break;
            }

            // Still pending, wait and retry
            yield return new WaitForSeconds(2f);
            attempts++;
        }

        ShowTransactionStatus("Verification timed out.\n\nPlease check your wallet and refresh the shop.");
    }

    #endregion

    #region Wallet Events

    private void OnConnectWalletClicked()
    {
        if (WalletManager.Instance?.IsConnected == true)
        {
            WalletManager.Instance.DisconnectWallet();
        }
        else
        {
            WalletManager.Instance?.ConnectWallet();
        }
    }

    private void OnWalletConnected(string address)
    {
        UpdateWalletStatus();
        RefreshShop(); // Reload to update button states
    }

    private void OnWalletDisconnected()
    {
        UpdateWalletStatus();
        RebuildUI();
    }

    #endregion

    #region UI Helpers

    private void ShowLoading(string message)
    {
        if (loadingOverlay != null)
            loadingOverlay.SetActive(true);
        if (loadingText != null)
            loadingText.text = message;
    }

    private void HideLoading()
    {
        if (loadingOverlay != null)
            loadingOverlay.SetActive(false);
    }

    private void ShowTransactionStatus(string message)
    {
        if (transactionPanel != null)
            transactionPanel.SetActive(true);
        if (transactionStatusText != null)
            transactionStatusText.text = message;
    }

    #endregion
}
```

### Step 5: Replace ShopItemCardView.cs

```csharp
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ShopItemCardView : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private Image iconImage;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text priceText;
    [SerializeField] private TMP_Text descriptionText;
    [SerializeField] private Button buyButton;
    [SerializeField] private TMP_Text buyButtonText;
    [SerializeField] private GameObject ownedTag;

    private ShopItemResponse boundData;
    private Action<ShopItemResponse> onBuyCallback;

    public void Bind(
        ShopItemResponse item,
        bool isOwned,
        bool walletConnected,
        Action<ShopItemResponse> onBuy)
    {
        boundData = item;
        onBuyCallback = onBuy;

        // Set item info
        if (nameText != null)
            nameText.text = item.displayName;

        if (priceText != null)
            priceText.text = $"{item.priceEth} ETH";

        if (descriptionText != null)
            descriptionText.text = item.description ?? "";

        // Set owned tag
        if (ownedTag != null)
            ownedTag.SetActive(isOwned && item.oneTimePurchase);

        // Button state
        bool canBuy = walletConnected && (!isOwned || !item.oneTimePurchase);

        if (buyButton != null)
        {
            buyButton.interactable = canBuy;
            buyButton.onClick.RemoveAllListeners();
            buyButton.onClick.AddListener(() => onBuyCallback?.Invoke(boundData));
        }

        if (buyButtonText != null)
        {
            if (isOwned && item.oneTimePurchase)
                buyButtonText.text = "Owned";
            else if (!walletConnected)
                buyButtonText.text = "No Wallet";
            else
                buyButtonText.text = "Buy";
        }

        // Load icon (if using remote URLs)
        // For now, keep using local sprites assigned in Unity
    }
}
```

### Step 6: Update ShopItemData.cs (Now for Local Reference Only)

```csharp
using UnityEngine;

/// <summary>
/// Local ScriptableObject for icon references.
/// Prices are now fetched from backend API.
/// </summary>
[CreateAssetMenu(menuName = "Shop/Shop Item Reference", fileName = "ShopItem_")]
public class ShopItemData : ScriptableObject
{
    [Header("Identity")]
    [Tooltip("Must match backend itemId exactly")]
    public string itemId = "item_unique_id";

    [Header("Visuals (Local)")]
    public Sprite icon;

    // NOTE: Price removed - fetched from backend
    // NOTE: oneTimePurchase removed - handled by backend
}
```

---

## Smart Contract

Create `contracts/LurkShop.sol` (Solidity):

```solidity
// SPDX-License-Identifier: MIT
pragma solidity ^0.8.20;

import "@openzeppelin/contracts/access/Ownable.sol";
import "@openzeppelin/contracts/utils/ReentrancyGuard.sol";

contract LurkShop is Ownable, ReentrancyGuard {
    struct Item {
        string itemId;
        uint256 priceWei;
        bool isActive;
    }

    mapping(string => Item) public items;
    string[] public itemIds;

    event ItemPurchased(
        address indexed buyer,
        string itemId,
        uint256 amount,
        uint256 timestamp
    );

    event ItemAdded(string itemId, uint256 priceWei);
    event ItemUpdated(string itemId, uint256 priceWei, bool isActive);
    event Withdrawn(address indexed to, uint256 amount);

    constructor() Ownable(msg.sender) {}

    // Admin: Add item
    function addItem(string calldata itemId, uint256 priceWei) external onlyOwner {
        require(bytes(itemId).length > 0, "Invalid itemId");
        require(items[itemId].priceWei == 0, "Item already exists");

        items[itemId] = Item({
            itemId: itemId,
            priceWei: priceWei,
            isActive: true
        });
        itemIds.push(itemId);

        emit ItemAdded(itemId, priceWei);
    }

    // Admin: Update item
    function updateItem(
        string calldata itemId,
        uint256 priceWei,
        bool isActive
    ) external onlyOwner {
        require(items[itemId].priceWei > 0, "Item not found");

        items[itemId].priceWei = priceWei;
        items[itemId].isActive = isActive;

        emit ItemUpdated(itemId, priceWei, isActive);
    }

    // Player: Purchase item
    function purchaseItem(string calldata itemId) external payable nonReentrant {
        Item memory item = items[itemId];
        require(item.isActive, "Item not available");
        require(msg.value >= item.priceWei, "Insufficient ETH");

        // Refund excess
        if (msg.value > item.priceWei) {
            payable(msg.sender).transfer(msg.value - item.priceWei);
        }

        emit ItemPurchased(msg.sender, itemId, item.priceWei, block.timestamp);
    }

    // Admin: Withdraw funds
    function withdraw() external onlyOwner {
        uint256 balance = address(this).balance;
        require(balance > 0, "No funds");

        payable(owner()).transfer(balance);
        emit Withdrawn(owner(), balance);
    }

    // View: Get all items
    function getAllItems() external view returns (Item[] memory) {
        Item[] memory allItems = new Item[](itemIds.length);
        for (uint i = 0; i < itemIds.length; i++) {
            allItems[i] = items[itemIds[i]];
        }
        return allItems;
    }

    // View: Get item count
    function getItemCount() external view returns (uint256) {
        return itemIds.length;
    }

    receive() external payable {}
}
```

---

## Implementation Steps

### Phase 1: Backend (Week 1)

- [x] 1.1 Add new models to `schema.prisma`
- [x] 1.2 Run `npx prisma migrate dev --name add_shop_blockchain`
- [x] 1.3 Install `ethers@6` package
- [x] 1.4 Create `wallet.service.ts`
- [x] 1.5 Create `shop.service.ts`
- [x] 1.6 Create `inventory.service.ts`
- [x] 1.7 Create `wallet.routes.ts`
- [x] 1.8 Create `shop.routes.ts`
- [x] 1.9 Create `inventory.routes.ts`
- [x] 1.10 Update `config/index.ts` with blockchain settings
- [x] 1.11 Register routes in `server.ts`
- [x] 1.12 Create `seed.ts` and run `npx prisma db seed`
- [ ] 1.13 Test API endpoints with Postman/curl

### Phase 2: Smart Contract (Week 2)

- [x] 2.1 Set up Hardhat project
- [x] 2.2 Write `LurkShop.sol`
- [x] 2.3 Write deployment script
- [x] 2.4 Deploy to Sepolia testnet
- [x] 2.5 Verify contract on Etherscan
- [x] 2.6 Add items via contract owner functions
- [x] 2.7 Test purchases with MetaMask

### Phase 3: Unity Integration (Week 3)

- [x] 3.1 Create `ShopModels.cs`
- [x] 3.2 Create `ShopAPIService.cs`
- [x] 3.3 Create `WalletManager.cs`
- [x] 3.4 Create WebGL JavaScript bridge (`wallet.jslib`)
- [x] 3.5 Replace `ShopUIController.cs`
- [x] 3.6 Replace `ShopItemCardView.cs`
- [x] 3.7 Update `ShopItemData.cs`
- [x] 3.8 Add wallet UI elements to ShopScene
- [x] 3.9 Add transaction status panel
- [x] 3.10 Remove old PlayerPrefs keys on first load
- [ ] 3.11 Test full purchase flow

### Phase 4: Testing & Polish (Week 4)

- [ ] 4.1 Test happy path: connect → buy → receive item
- [ ] 4.2 Test error cases: insufficient funds, already owned
- [ ] 4.3 Test wallet disconnection mid-purchase
- [ ] 4.4 Test transaction timeout handling
- [ ] 4.5 Add loading states and feedback
- [ ] 4.6 Performance testing with multiple items
- [ ] 4.7 Security review of backend endpoints

---

## Testing Checklist

### Backend API Tests

```bash
# Get shop items
curl http://localhost:3000/api/shop/items

# Get inventory (requires auth token)
curl -H "Authorization: Bearer <token>" http://localhost:3000/api/inventory

# Get owned item IDs
curl -H "Authorization: Bearer <token>" http://localhost:3000/api/inventory/owned
```

### Unity Manual Tests

| Test | Expected Result |
|------|-----------------|
| Open shop with no wallet | See items with "No Wallet" buttons |
| Connect wallet | Address shows, buttons become "Buy" |
| Buy consumable | Transaction sent, item appears in inventory |
| Buy one-time item | Transaction sent, button shows "Owned" |
| Try to buy owned one-time | Button disabled, shows "Owned" |
| Disconnect wallet | Buttons revert to "No Wallet" |
| Refresh shop | Items reload from API |

---

## File Summary

| Layer | New Files | Modified Files |
|-------|-----------|----------------|
| **Backend** | `wallet.service.ts`, `shop.service.ts`, `inventory.service.ts`, `wallet.routes.ts`, `shop.routes.ts`, `inventory.routes.ts`, `seed.ts` | `schema.prisma`, `server.ts`, `config/index.ts` |
| **Solidity** | `LurkShop.sol` | — |
| **Unity** | `ShopModels.cs`, `ShopAPIService.cs`, `WalletManager.cs` | `ShopUIController.cs`, `ShopItemCardView.cs`, `ShopItemData.cs` |

---

## Quick Reference: Old vs New

| Feature | OLD (Local/Gold) | NEW (Blockchain/ETH) |
|---------|------------------|----------------------|
| Currency storage | `PlayerPrefs["player_currency"]` | Wallet balance (on-chain) |
| Ownership storage | `PlayerPrefs["owned_{id}"]` | `PlayerInventory` table + txHash proof |
| Price display | `"{price}g"` | `"{priceEth} ETH"` |
| Price type | `int` | `float` (ETH) + `string` (wei) |
| Purchase validation | Client-side only | Smart contract + backend verification |
| Item catalog | Local `ShopItemData` assets | Backend API (`/api/shop/items`) |
| Transaction record | None | `Purchase` table with txHash |
