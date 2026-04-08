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
