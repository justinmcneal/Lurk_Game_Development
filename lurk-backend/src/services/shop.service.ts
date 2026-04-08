import { PrismaClient, TxStatus } from '@prisma/client';
import { ethers, JsonRpcProvider } from 'ethers';
import { config } from '../config';

const prisma = new PrismaClient();

export class ShopService {
  private providers: JsonRpcProvider[];
  private verifyingPurchaseIds = new Set<string>();
  private readonly maxVerifyAttempts = 3;

  constructor() {
    const urls =
      (config.blockchain.rpcUrls && config.blockchain.rpcUrls.length > 0
        ? config.blockchain.rpcUrls
        : [config.blockchain.rpcUrl])
        .filter(Boolean);

    this.providers = urls.map(
      (url) =>
        new JsonRpcProvider(
          url,
          {
            chainId: config.blockchain.networkId,
            name: 'sepolia',
          },
          {
            staticNetwork: true,
          }
        )
    );

    console.info('[ShopService] RPC providers configured:', urls);
  }

  private async waitForTransactionWithFallback(
    txHash: string,
    confirmations = 1,
    timeoutMs = 120000
  ) {
    let lastError: unknown = null;

    for (const provider of this.providers) {
      const label = (provider as any)?.connection?.url ?? 'unknown-rpc';
      try {
        console.info(`[ShopService] waitForTransaction on ${label}`);
        const receipt = await provider.waitForTransaction(txHash, confirmations, timeoutMs);
        if (receipt) {
          return receipt;
        }
      } catch (error) {
        const msg = (error as Error)?.message || '';
        console.warn(`[ShopService] waitForTransaction failed on ${label}: ${msg}`);
        // Skip mismatched or offline endpoints and try next.
        if (msg.includes('network changed') || msg.includes('522')) {
          continue;
        }
        lastError = error;
      }
    }

    if (lastError) {
      throw lastError;
    }

    return null;
  }

  private async getTransactionWithFallback(txHash: string) {
    let lastError: unknown = null;

    for (const provider of this.providers) {
      const label = (provider as any)?.connection?.url ?? 'unknown-rpc';
      try {
        console.info(`[ShopService] getTransaction on ${label}`);
        const tx = await provider.getTransaction(txHash);
        if (tx) {
          return tx;
        }
      } catch (error) {
        const msg = (error as Error)?.message || '';
        console.warn(`[ShopService] getTransaction failed on ${label}: ${msg}`);
        if (msg.includes('network changed') || msg.includes('522')) {
          continue;
        }
        lastError = error;
      }
    }

    if (lastError) {
      throw lastError;
    }

    return null;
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
    expectedAmountWei: string,
    attempt = 1
  ): Promise<void> {
    if (this.verifyingPurchaseIds.has(purchaseId)) {
      return;
    }

    this.verifyingPurchaseIds.add(purchaseId);

    try {
      // Wait for transaction confirmation (up to ~2 minutes)
      const receipt = await this.waitForTransactionWithFallback(txHash, 1, 120000);

      if (!receipt || receipt.status === 0) {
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

      const tx = await this.getTransactionWithFallback(txHash);
      if (!tx || !tx.to) {
        await prisma.purchase.update({
          where: { id: purchaseId },
          data: { status: TxStatus.FAILED },
        });
        return;
      }

      const configuredContract = config.blockchain.shopContractAddress?.toLowerCase();
      const txTo = tx.to.toLowerCase();
      const txFrom = (tx.from || '').toLowerCase();
      const purchaseWallet = purchase.walletAddress.toLowerCase();

      // Reject if tx isn't from the declared buyer wallet.
      if (txFrom !== purchaseWallet) {
        await prisma.purchase.update({
          where: { id: purchaseId },
          data: { status: TxStatus.FAILED },
        });
        return;
      }

      // Reject if tx target doesn't match configured shop contract.
      if (!configuredContract || txTo !== configuredContract) {
        await prisma.purchase.update({
          where: { id: purchaseId },
          data: { status: TxStatus.FAILED },
        });
        return;
      }

      // Contract accepts >= and refunds excess, so backend should allow >= as valid.
      const paidWei = tx.value;
      if (paidWei < BigInt(expectedAmountWei)) {
        await prisma.purchase.update({
          where: { id: purchaseId },
          data: { status: TxStatus.FAILED },
        });
        return;
      }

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

      if (attempt < this.maxVerifyAttempts) {
        const delayMs = 10_000 * attempt;
        setTimeout(() => {
          this.verifyTransaction(purchaseId, txHash, expectedAmountWei, attempt + 1);
        }, delayMs);
        return;
      }

      await prisma.purchase.update({
        where: { id: purchaseId },
        data: { status: TxStatus.FAILED },
      });
    } finally {
      this.verifyingPurchaseIds.delete(purchaseId);
    }
  }

  /**
   * Get purchase status by txHash
   */
  async getPurchaseStatus(txHash: string) {
    const purchase = await prisma.purchase.findUnique({
      where: { txHash },
      select: {
        id: true,
        txHash: true,
        amountWei: true,
        status: true,
        blockNumber: true,
        confirmedAt: true,
        shopItem: {
          select: { itemId: true, displayName: true },
        },
      },
    });

    // If a transaction is still pending, attempt verification again.
    // This helps recover from temporary backend/RPC outages that happened after initial submission.
    if (purchase && purchase.status === TxStatus.PENDING) {
      this.verifyTransaction(purchase.id, purchase.txHash, purchase.amountWei);
    }

    return purchase;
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
