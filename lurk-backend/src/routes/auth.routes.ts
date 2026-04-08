import { Router, Request, Response } from 'express';
import { authService } from '../services/auth.service';
import { requireAuth } from '../middleware/auth.middleware';
import { validate } from '../middleware/validate.middleware';
import { 
  registerSchema, 
  loginSchema, 
  refreshSchema,
  logoutSchema 
} from '../validators/auth.validator';
import { getAccessTokenExpiry } from '../utils/jwt';

const router = Router();

/**
 * POST /auth/register
 * Create a new user account
 */
router.post('/register', validate(registerSchema), async (req: Request, res: Response) => {
  const result = await authService.register(req.body);
  
  if (!result.success) {
    res.status(400).json(result);
    return;
  }
  
  res.status(201).json(result);
});

/**
 * POST /auth/login
 * Authenticate user and return tokens
 */
router.post('/login', validate(loginSchema), async (req: Request, res: Response) => {
  const result = await authService.login(req.body);
  
  if (!result.success) {
    res.status(401).json(result);
    return;
  }
  
  res.json(result);
});

/**
 * POST /auth/refresh
 * Rotate refresh token and return new access token
 */
router.post('/refresh', validate(refreshSchema), async (req: Request, res: Response) => {
  const { refreshToken } = req.body;
  const result = await authService.refresh(refreshToken);
  
  if (!result.success) {
    res.status(401).json(result);
    return;
  }
  
  res.json(result);
});

/**
 * POST /auth/logout
 * Revoke refresh token(s)
 */
router.post('/logout', requireAuth, validate(logoutSchema), async (req: Request, res: Response) => {
  const { refreshToken, allDevices } = req.body;
  const userId = req.user!.userId;
  
  const result = await authService.logout(userId, refreshToken, allDevices);
  
  if (!result.success) {
    res.status(400).json(result);
    return;
  }
  
  res.json({ success: true, message: 'Logged out successfully' });
});

/**
 * GET /auth/me
 * Get current user profile
 */
router.get('/me', requireAuth, async (req: Request, res: Response) => {
  const user = await authService.getUserById(req.user!.userId);
  
  if (!user) {
    res.status(404).json({
      success: false,
      error: 'User not found',
    });
    return;
  }
  
  res.json({
    success: true,
    user,
  });
});

/**
 * GET /auth/session
 * Get current session status
 */
router.get('/session', requireAuth, async (req: Request, res: Response) => {
  const user = await authService.getUserById(req.user!.userId);
  
  res.json({
    success: true,
    isAuthenticated: true,
    user,
    expiresAt: getAccessTokenExpiry().toISOString(),
  });
});

export default router;
