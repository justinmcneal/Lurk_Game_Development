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
