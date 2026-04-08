import prisma from '../config/database';
import { hashPassword, verifyPassword } from '../utils/password';
import { 
  generateAccessToken, 
  generateRefreshToken, 
  verifyRefreshToken,
  getRefreshTokenExpiry,
  getAccessTokenExpiry
} from '../utils/jwt';
import { RegisterInput, LoginInput } from '../validators/auth.validator';
import { v4 as uuidv4 } from 'uuid';

export interface AuthResult {
  success: boolean;
  error?: string;
  user?: UserPublic;
  accessToken?: string;
  refreshToken?: string;
  expiresAt?: string;
}

export interface UserPublic {
  id: string;
  username: string;
  email: string | null;
  displayName: string | null;
  role: string;
  createdAt: string;
  lastLoginAt: string | null;
}

export interface SessionInfo {
  isAuthenticated: boolean;
  user: UserPublic | null;
  expiresAt: string | null;
}

class AuthService {
  /**
   * Register a new user
   */
  async register(input: RegisterInput): Promise<AuthResult> {
    try {
      // Check if username exists
      const existingUser = await prisma.user.findUnique({
        where: { username: input.username.toLowerCase() },
      });
      
      if (existingUser) {
        return { success: false, error: 'Username already taken' };
      }
      
      // Check if email exists (if provided)
      if (input.email) {
        const existingEmail = await prisma.user.findUnique({
          where: { email: input.email.toLowerCase() },
        });
        
        if (existingEmail) {
          return { success: false, error: 'Email already registered' };
        }
      }
      
      // Hash password
      const passwordHash = await hashPassword(input.password);
      
      // Create user
      const user = await prisma.user.create({
        data: {
          username: input.username.toLowerCase(),
          email: input.email?.toLowerCase() || null,
          displayName: input.displayName || input.username,
          passwordHash,
        },
      });
      
      // Generate tokens
      const tokenPayload = {
        userId: user.id,
        username: user.username,
        role: user.role,
      };
      
      // Create refresh token in DB
      const refreshTokenId = uuidv4();
      const refreshTokenExpiry = getRefreshTokenExpiry();
      
      const refreshToken = generateRefreshToken(tokenPayload, refreshTokenId);
      
      await prisma.refreshToken.create({
        data: {
          id: refreshTokenId,
          token: refreshToken,
          userId: user.id,
          expiresAt: refreshTokenExpiry,
        },
      });
      
      const accessToken = generateAccessToken(tokenPayload);
      
      // Update last login
      await prisma.user.update({
        where: { id: user.id },
        data: { lastLoginAt: new Date() },
      });
      
      return {
        success: true,
        user: this.toPublicUser(user),
        accessToken,
        refreshToken,
        expiresAt: getAccessTokenExpiry().toISOString(),
      };
    } catch (error) {
      console.error('[AuthService] Register error:', error);
      return { success: false, error: 'Registration failed. Please try again.' };
    }
  }
  
  /**
   * Login an existing user
   */
  async login(input: LoginInput): Promise<AuthResult> {
    try {
      // Find user
      const user = await prisma.user.findUnique({
        where: { username: input.username.toLowerCase() },
      });
      
      if (!user) {
        return { success: false, error: 'Invalid username or password' };
      }
      
      // Check if banned
      if (user.isBanned) {
        return { success: false, error: 'Account is suspended' };
      }
      
      // Verify password
      const isValidPassword = await verifyPassword(input.password, user.passwordHash);
      if (!isValidPassword) {
        return { success: false, error: 'Invalid username or password' };
      }
      
      // Generate tokens
      const tokenPayload = {
        userId: user.id,
        username: user.username,
        role: user.role,
      };
      
      // Create refresh token in DB
      const refreshTokenId = uuidv4();
      const refreshTokenExpiry = getRefreshTokenExpiry();
      
      const refreshToken = generateRefreshToken(tokenPayload, refreshTokenId);
      
      await prisma.refreshToken.create({
        data: {
          id: refreshTokenId,
          token: refreshToken,
          userId: user.id,
          deviceId: input.deviceId || null,
          expiresAt: refreshTokenExpiry,
        },
      });
      
      const accessToken = generateAccessToken(tokenPayload);
      
      // Update last login
      await prisma.user.update({
        where: { id: user.id },
        data: { lastLoginAt: new Date() },
      });
      
      return {
        success: true,
        user: this.toPublicUser(user),
        accessToken,
        refreshToken,
        expiresAt: getAccessTokenExpiry().toISOString(),
      };
    } catch (error) {
      console.error('[AuthService] Login error:', error);
      return { success: false, error: 'Login failed. Please try again.' };
    }
  }
  
  /**
   * Refresh access token using refresh token
   */
  async refresh(refreshTokenStr: string): Promise<AuthResult> {
    try {
      // Verify JWT
      const decoded = verifyRefreshToken(refreshTokenStr);
      if (!decoded) {
        return { success: false, error: 'Invalid refresh token' };
      }
      
      // Check if token exists in DB and not revoked
      const storedToken = await prisma.refreshToken.findUnique({
        where: { id: decoded.tokenId },
        include: { user: true },
      });
      
      if (!storedToken || storedToken.isRevoked) {
        return { success: false, error: 'Refresh token has been revoked' };
      }
      
      if (storedToken.expiresAt < new Date()) {
        return { success: false, error: 'Refresh token has expired' };
      }
      
      if (storedToken.user.isBanned) {
        return { success: false, error: 'Account is suspended' };
      }
      
      // Revoke old refresh token (rotation)
      await prisma.refreshToken.update({
        where: { id: storedToken.id },
        data: { isRevoked: true },
      });
      
      // Generate new tokens
      const tokenPayload = {
        userId: storedToken.user.id,
        username: storedToken.user.username,
        role: storedToken.user.role,
      };
      
      // Create new refresh token
      const newRefreshTokenId = uuidv4();
      const refreshTokenExpiry = getRefreshTokenExpiry();
      
      const newRefreshToken = generateRefreshToken(tokenPayload, newRefreshTokenId);
      
      await prisma.refreshToken.create({
        data: {
          id: newRefreshTokenId,
          token: newRefreshToken,
          userId: storedToken.user.id,
          deviceId: storedToken.deviceId,
          expiresAt: refreshTokenExpiry,
        },
      });
      
      const accessToken = generateAccessToken(tokenPayload);
      
      return {
        success: true,
        user: this.toPublicUser(storedToken.user),
        accessToken,
        refreshToken: newRefreshToken,
        expiresAt: getAccessTokenExpiry().toISOString(),
      };
    } catch (error) {
      console.error('[AuthService] Refresh error:', error);
      return { success: false, error: 'Token refresh failed' };
    }
  }
  
  /**
   * Logout - revoke refresh tokens
   */
  async logout(userId: string, refreshTokenStr?: string, allDevices: boolean = false): Promise<{ success: boolean; error?: string }> {
    try {
      if (allDevices) {
        // Revoke all refresh tokens for user
        await prisma.refreshToken.updateMany({
          where: { userId, isRevoked: false },
          data: { isRevoked: true },
        });
      } else if (refreshTokenStr) {
        // Revoke specific token
        const decoded = verifyRefreshToken(refreshTokenStr);
        if (decoded) {
          await prisma.refreshToken.update({
            where: { id: decoded.tokenId },
            data: { isRevoked: true },
          });
        }
      }
      
      return { success: true };
    } catch (error) {
      console.error('[AuthService] Logout error:', error);
      return { success: false, error: 'Logout failed' };
    }
  }
  
  /**
   * Get user by ID
   */
  async getUserById(userId: string): Promise<UserPublic | null> {
    const user = await prisma.user.findUnique({
      where: { id: userId },
    });
    
    return user ? this.toPublicUser(user) : null;
  }
  
  /**
   * Convert DB user to public user object
   */
  private toPublicUser(user: {
    id: string;
    username: string;
    email: string | null;
    displayName: string | null;
    role: string;
    createdAt: Date;
    lastLoginAt: Date | null;
  }): UserPublic {
    return {
      id: user.id,
      username: user.username,
      email: user.email,
      displayName: user.displayName,
      role: user.role,
      createdAt: user.createdAt.toISOString(),
      lastLoginAt: user.lastLoginAt?.toISOString() || null,
    };
  }
}

export const authService = new AuthService();
