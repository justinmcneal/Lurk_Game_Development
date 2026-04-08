import { Router, Request, Response } from 'express';
import { requireAuth } from '../middleware/auth.middleware';
import { validate } from '../middleware/validate.middleware';
import { walletService } from '../services/wallet.service';
import { walletBridgeService } from '../services/wallet-bridge.service';
import { z } from 'zod';
import path from 'path';
import fs from 'fs';

const router = Router();
const ETH_ADDRESS_REGEX = /^0x[a-fA-F0-9]{40}$/;
const TX_HASH_REGEX = /^0x[a-fA-F0-9]{64}$/;

function applyWalletBridgeCsp(res: Response) {
  // Bridge page intentionally loads a WalletConnect UMD script and uses inline bootstrapping JS.
  // Keep this override scoped to the bridge HTML endpoint only.
  const csp = [
    "default-src 'self'",
    "script-src 'self' 'unsafe-inline' https://unpkg.com",
    "style-src 'self' 'unsafe-inline'",
    "img-src 'self' data: blob:",
    "font-src 'self' data:",
    "connect-src 'self' https: wss:",
    "frame-src 'self' https:",
    "object-src 'none'",
    "base-uri 'self'",
    "form-action 'self'"
  ].join('; ');

  res.setHeader('Content-Security-Policy', csp);
}

// Validation schemas
const getNonceSchema = z.object({
  params: z.object({
    address: z.string().regex(ETH_ADDRESS_REGEX, 'Invalid Ethereum address'),
  }),
});

const linkWalletSchema = z.object({
  body: z.object({
    address: z.string().regex(ETH_ADDRESS_REGEX, 'Invalid Ethereum address'),
    signature: z.string().min(1, 'Signature required'),
    nonce: z.string().uuid('Invalid nonce'),
  }),
});

const desktopTxSessionSchema = z.object({
  body: z.object({
    to: z.string().regex(ETH_ADDRESS_REGEX, 'Invalid destination wallet address'),
    valueWei: z.string().regex(/^\d+$/, 'valueWei must be a positive integer string'),
  }),
});

const desktopSessionParamsSchema = z.object({
  params: z.object({
    sessionId: z.string().uuid('Invalid session id'),
  }),
});

const bridgeSessionSchema = z.object({
  params: z.object({
    sessionId: z.string().uuid('Invalid session id'),
  }),
  query: z.object({
    token: z.string().min(1, 'Missing session token'),
  }),
});

const bridgeConnectCompleteSchema = z.object({
  params: z.object({
    sessionId: z.string().uuid('Invalid session id'),
  }),
  body: z.object({
    token: z.string().min(1, 'Missing session token'),
    address: z.string().regex(ETH_ADDRESS_REGEX, 'Invalid wallet address'),
    signature: z.string().min(1, 'Signature required'),
  }),
});

const bridgeTxCompleteSchema = z.object({
  params: z.object({
    sessionId: z.string().uuid('Invalid session id'),
  }),
  body: z.object({
    token: z.string().min(1, 'Missing session token'),
    address: z.string().regex(ETH_ADDRESS_REGEX, 'Invalid wallet address'),
    txHash: z.string().regex(TX_HASH_REGEX, 'Invalid transaction hash'),
  }),
});

const bridgeFailSchema = z.object({
  params: z.object({
    sessionId: z.string().uuid('Invalid session id'),
  }),
  body: z.object({
    token: z.string().min(1, 'Missing session token'),
    error: z.string().max(500, 'Error message too long').optional(),
  }),
});

function resolveBridgeHtmlPath() {
  const candidates = [
    path.resolve(process.cwd(), 'src/static/wallet-bridge.html'),
    path.resolve(process.cwd(), 'dist/static/wallet-bridge.html'),
    path.resolve(__dirname, '../static/wallet-bridge.html'),
  ];

  for (const candidate of candidates) {
    if (fs.existsSync(candidate)) {
      return candidate;
    }
  }

  return null;
}

// GET /api/wallet/bridge - Desktop wallet bridge page (opened by Unity)
router.get('/bridge', (_req: Request, res: Response) => {
  const bridgePath = resolveBridgeHtmlPath();

  if (!bridgePath) {
    return res.status(500).send('Wallet bridge page not found.');
  }

  applyWalletBridgeCsp(res);

  return res.sendFile(bridgePath);
});

// POST /api/wallet/desktop/connect-session - Unity desktop starts a wallet-link session
router.post('/desktop/connect-session', requireAuth, async (req: Request, res: Response) => {
  try {
    const userId = req.user!.userId;
    const session = walletBridgeService.createConnectSession(userId);
    return res.json({ success: true, data: session });
  } catch (error) {
    return res.status(500).json({ success: false, error: 'Failed to create connect session' });
  }
});

// POST /api/wallet/desktop/tx-session - Unity desktop starts a tx session
router.post(
  '/desktop/tx-session',
  requireAuth,
  validate(desktopTxSessionSchema),
  async (req: Request, res: Response) => {
    try {
      const userId = req.user!.userId;
      const { to, valueWei } = req.body;
      const session = walletBridgeService.createTxSession(userId, to, valueWei);
      return res.json({ success: true, data: session });
    } catch (error) {
      const message = error instanceof Error ? error.message : 'Failed to create tx session';
      return res.status(400).json({ success: false, error: message });
    }
  }
);

// GET /api/wallet/desktop/session/:sessionId - Unity polls session status
router.get(
  '/desktop/session/:sessionId',
  requireAuth,
  validate(desktopSessionParamsSchema),
  async (req: Request, res: Response) => {
    try {
      const { sessionId } = req.params;
      const userId = req.user!.userId;
      const session = walletBridgeService.getSessionForUser(userId, sessionId);

      if (!session) {
        return res.status(404).json({ success: false, error: 'Session not found' });
      }

      return res.json({ success: true, data: session });
    } catch (error) {
      return res.status(500).json({ success: false, error: 'Failed to fetch desktop session' });
    }
  }
);

// GET /api/wallet/bridge/session/:sessionId?token=... - Browser fetches bridge session data
router.get(
  '/bridge/session/:sessionId',
  validate(bridgeSessionSchema),
  async (req: Request, res: Response) => {
    const { sessionId } = req.params;
    const token = String(req.query.token || '');

    const result = walletBridgeService.getBridgeSession(sessionId, token);
    if (!result.success) {
      return res.status(404).json({ success: false, error: result.error });
    }

    return res.json({ success: true, data: result.data });
  }
);

// POST /api/wallet/bridge/session/:sessionId/connect-complete
router.post(
  '/bridge/session/:sessionId/connect-complete',
  validate(bridgeConnectCompleteSchema),
  async (req: Request, res: Response) => {
    try {
      const { sessionId } = req.params;
      const { token, address, signature } = req.body;
      const result = await walletBridgeService.completeConnectSession(sessionId, token, address, signature);

      if (!result.success) {
        return res.status(400).json({ success: false, error: result.error });
      }

      return res.json({ success: true, data: result.data });
    } catch (error) {
      return res.status(500).json({ success: false, error: 'Failed to complete connect session' });
    }
  }
);

// POST /api/wallet/bridge/session/:sessionId/tx-complete
router.post(
  '/bridge/session/:sessionId/tx-complete',
  validate(bridgeTxCompleteSchema),
  async (req: Request, res: Response) => {
    try {
      const { sessionId } = req.params;
      const { token, address, txHash } = req.body;
      const result = walletBridgeService.completeTxSession(sessionId, token, address, txHash);

      if (!result.success) {
        return res.status(400).json({ success: false, error: result.error });
      }

      return res.json({ success: true, data: result.data });
    } catch (error) {
      return res.status(500).json({ success: false, error: 'Failed to complete tx session' });
    }
  }
);

// POST /api/wallet/bridge/session/:sessionId/fail
router.post(
  '/bridge/session/:sessionId/fail',
  validate(bridgeFailSchema),
  async (req: Request, res: Response) => {
    const { sessionId } = req.params;
    const { token, error } = req.body;

    const result = walletBridgeService.failSession(sessionId, token, error);
    if (!result.success) {
      return res.status(400).json({ success: false, error: result.error });
    }

    return res.json({ success: true });
  }
);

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

// GET /api/wallet/balance - Get current user's wallet balance
router.get('/balance', requireAuth, async (req: Request, res: Response) => {
  try {
    const userId = req.user!.userId;
    const balance = await walletService.getBalance(userId);

    res.json({ success: true, data: balance });
  } catch (error) {
    const message = error instanceof Error ? error.message : 'Failed to get balance';
    const status = message === 'No wallet linked' ? 404 : 500;
    res.status(status).json({ success: false, error: message });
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
