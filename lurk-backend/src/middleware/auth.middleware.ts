import { Request, Response, NextFunction } from 'express';
import { verifyAccessToken, AccessTokenPayload } from '../utils/jwt';

// Extend Express Request type
declare global {
  namespace Express {
    interface Request {
      user?: AccessTokenPayload;
    }
  }
}

/**
 * Middleware to require authentication
 * Extracts and validates Bearer token from Authorization header
 */
export function requireAuth(req: Request, res: Response, next: NextFunction): void {
  const authHeader = req.headers.authorization;
  
  if (!authHeader) {
    res.status(401).json({
      success: false,
      error: 'Authorization header required',
      code: 'NO_AUTH_HEADER',
    });
    return;
  }
  
  const parts = authHeader.split(' ');
  if (parts.length !== 2 || parts[0] !== 'Bearer') {
    res.status(401).json({
      success: false,
      error: 'Invalid authorization format. Use: Bearer <token>',
      code: 'INVALID_AUTH_FORMAT',
    });
    return;
  }
  
  const token = parts[1];
  const decoded = verifyAccessToken(token);
  
  if (!decoded) {
    res.status(401).json({
      success: false,
      error: 'Invalid or expired access token',
      code: 'INVALID_TOKEN',
    });
    return;
  }
  
  // Attach user to request
  req.user = decoded;
  next();
}

/**
 * Optional authentication - doesn't fail if no token
 */
export function optionalAuth(req: Request, res: Response, next: NextFunction): void {
  const authHeader = req.headers.authorization;
  
  if (authHeader) {
    const parts = authHeader.split(' ');
    if (parts.length === 2 && parts[0] === 'Bearer') {
      const decoded = verifyAccessToken(parts[1]);
      if (decoded) {
        req.user = decoded;
      }
    }
  }
  
  next();
}
