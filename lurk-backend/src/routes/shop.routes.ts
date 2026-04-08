import { Router, Request, Response } from 'express';
import { requireAuth } from '../middleware/auth.middleware';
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
