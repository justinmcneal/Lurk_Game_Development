import { randomBytes } from 'crypto';
import { v4 as uuidv4 } from 'uuid';
import { config } from '../config';
import { walletService } from './wallet.service';

export type WalletBridgeSessionType = 'CONNECT' | 'TX';
export type WalletBridgeSessionStatus = 'PENDING' | 'COMPLETED' | 'FAILED' | 'EXPIRED';

interface WalletBridgeSession {
  id: string;
  userId: string;
  type: WalletBridgeSessionType;
  status: WalletBridgeSessionStatus;
  token: string;
  createdAt: string;
  expiresAt: string;
  nonce?: string;
  message?: string;
  to?: string;
  valueWei?: string;
  walletAddress?: string;
  signature?: string;
  txHash?: string;
  error?: string;
}

interface PublicSessionView {
  sessionId: string;
  type: WalletBridgeSessionType;
  status: WalletBridgeSessionStatus;
  createdAt: string;
  expiresAt: string;
  to?: string;
  valueWei?: string;
  walletAddress?: string;
  txHash?: string;
  error?: string;
}

const ETH_ADDRESS_REGEX = /^0x[a-fA-F0-9]{40}$/;
const TX_HASH_REGEX = /^0x[a-fA-F0-9]{64}$/;

export class WalletBridgeService {
  private readonly sessions = new Map<string, WalletBridgeSession>();

  createConnectSession(userId: string) {
    this.purgeExpiredSessions();

    const id = uuidv4();
    const nonce = uuidv4();
    const now = Date.now();
    const session: WalletBridgeSession = {
      id,
      userId,
      type: 'CONNECT',
      status: 'PENDING',
      token: this.generateToken(),
      createdAt: new Date(now).toISOString(),
      expiresAt: new Date(now + this.sessionTtlMs).toISOString(),
      nonce,
      message: `Sign this message to link your wallet to L.U.R.K\n\nNonce: ${nonce}`,
    };

    this.sessions.set(id, session);
    return {
      sessionId: session.id,
      type: session.type,
      status: session.status,
      launchUrl: this.buildLaunchUrl(session.id, session.token),
      expiresAt: session.expiresAt,
    };
  }

  createTxSession(userId: string, to: string, valueWei: string) {
    this.purgeExpiredSessions();

    if (!ETH_ADDRESS_REGEX.test(to)) {
      throw new Error('Invalid destination wallet address.');
    }

    let normalizedWei = '';
    try {
      const amount = BigInt(valueWei);
      if (amount <= 0n) {
        throw new Error('Amount must be greater than zero.');
      }
      normalizedWei = amount.toString();
    } catch (_error) {
      throw new Error('Invalid wei amount.');
    }

    const id = uuidv4();
    const now = Date.now();
    const session: WalletBridgeSession = {
      id,
      userId,
      type: 'TX',
      status: 'PENDING',
      token: this.generateToken(),
      createdAt: new Date(now).toISOString(),
      expiresAt: new Date(now + this.sessionTtlMs).toISOString(),
      to: to.toLowerCase(),
      valueWei: normalizedWei,
    };

    this.sessions.set(id, session);
    return {
      sessionId: session.id,
      type: session.type,
      status: session.status,
      launchUrl: this.buildLaunchUrl(session.id, session.token),
      expiresAt: session.expiresAt,
    };
  }

  getSessionForUser(userId: string, sessionId: string): PublicSessionView | null {
    this.purgeExpiredSessions();

    const session = this.sessions.get(sessionId);
    if (!session || session.userId !== userId) {
      return null;
    }

    this.applyExpiry(session);
    return this.toPublicSession(session);
  }

  getBridgeSession(sessionId: string, token: string) {
    this.purgeExpiredSessions();

    const session = this.sessions.get(sessionId);
    if (!session) {
      return { success: false as const, error: 'Session not found.' };
    }

    if (session.token !== token) {
      return { success: false as const, error: 'Invalid session token.' };
    }

    this.applyExpiry(session);
    if (session.status === 'EXPIRED') {
      return { success: false as const, error: session.error || 'Session expired.' };
    }

    return {
      success: true as const,
      data: {
        sessionId: session.id,
        type: session.type,
        status: session.status,
        message: session.message,
        to: session.to,
        valueWei: session.valueWei,
        walletAddress: session.walletAddress,
        txHash: session.txHash,
        error: session.error,
        expiresAt: session.expiresAt,
        networkId: config.blockchain.networkId,
        walletConnectProjectId: config.walletBridge.walletConnectProjectId,
      },
    };
  }

  async completeConnectSession(
    sessionId: string,
    token: string,
    address: string,
    signature: string
  ) {
    this.purgeExpiredSessions();

    const session = this.sessions.get(sessionId);
    if (!session || session.token !== token) {
      return { success: false as const, error: 'Session not found.' };
    }

    this.applyExpiry(session);

    if (session.type !== 'CONNECT') {
      return { success: false as const, error: 'Session type mismatch.' };
    }

    // Idempotent success path for duplicate browser submissions/retries.
    if (session.status === 'COMPLETED' && session.walletAddress) {
      return {
        success: true as const,
        data: {
          sessionId: session.id,
          walletAddress: session.walletAddress,
          status: session.status,
        },
      };
    }

    if (session.status === 'EXPIRED') {
      return { success: false as const, error: session.error || 'Session expired.' };
    }

    if (session.status === 'FAILED') {
      return { success: false as const, error: session.error || 'Session already failed.' };
    }

    if (session.status !== 'PENDING') {
      return { success: false as const, error: 'Session is not pending.' };
    }

    const normalizedAddress = address.toLowerCase();
    if (!ETH_ADDRESS_REGEX.test(normalizedAddress)) {
      session.status = 'FAILED';
      session.error = 'Invalid wallet address.';
      return { success: false as const, error: session.error };
    }

    if (!signature || signature.trim().length === 0) {
      session.status = 'FAILED';
      session.error = 'Missing wallet signature.';
      return { success: false as const, error: session.error };
    }

    const result = await walletService.linkWallet(
      session.userId,
      normalizedAddress,
      signature,
      session.nonce!
    );

    if (!result.success) {
      session.status = 'FAILED';
      session.error = result.error || 'Failed to link wallet.';
      return { success: false as const, error: session.error };
    }

    session.status = 'COMPLETED';
    session.walletAddress = normalizedAddress;
    session.signature = signature;
    session.error = undefined;

    return {
      success: true as const,
      data: {
        sessionId: session.id,
        walletAddress: normalizedAddress,
        status: session.status,
      },
    };
  }

  completeTxSession(
    sessionId: string,
    token: string,
    address: string,
    txHash: string
  ) {
    this.purgeExpiredSessions();

    const session = this.sessions.get(sessionId);
    if (!session || session.token !== token) {
      return { success: false as const, error: 'Session not found.' };
    }

    this.applyExpiry(session);

    if (session.type !== 'TX') {
      return { success: false as const, error: 'Session type mismatch.' };
    }

    // Idempotent success path for duplicate browser submissions/retries.
    if (session.status === 'COMPLETED' && session.walletAddress && session.txHash) {
      return {
        success: true as const,
        data: {
          sessionId: session.id,
          walletAddress: session.walletAddress,
          txHash: session.txHash,
          status: session.status,
        },
      };
    }

    if (session.status === 'EXPIRED') {
      return { success: false as const, error: session.error || 'Session expired.' };
    }

    if (session.status === 'FAILED') {
      return { success: false as const, error: session.error || 'Session already failed.' };
    }

    if (session.status !== 'PENDING') {
      return { success: false as const, error: 'Session is not pending.' };
    }

    const normalizedAddress = address.toLowerCase();
    const normalizedHash = txHash.toLowerCase();

    if (!ETH_ADDRESS_REGEX.test(normalizedAddress)) {
      session.status = 'FAILED';
      session.error = 'Invalid wallet address.';
      return { success: false as const, error: session.error };
    }

    if (!TX_HASH_REGEX.test(normalizedHash)) {
      session.status = 'FAILED';
      session.error = 'Invalid transaction hash.';
      return { success: false as const, error: session.error };
    }

    session.status = 'COMPLETED';
    session.walletAddress = normalizedAddress;
    session.txHash = normalizedHash;
    session.error = undefined;

    return {
      success: true as const,
      data: {
        sessionId: session.id,
        walletAddress: normalizedAddress,
        txHash: normalizedHash,
        status: session.status,
      },
    };
  }

  failSession(sessionId: string, token: string, errorMessage?: string) {
    this.purgeExpiredSessions();

    const session = this.sessions.get(sessionId);
    if (!session || session.token !== token) {
      return { success: false as const, error: 'Session not found.' };
    }

    if (session.status === 'EXPIRED') {
      return { success: false as const, error: 'Session expired.' };
    }

    if (session.status === 'COMPLETED') {
      return { success: false as const, error: 'Session already completed.' };
    }

    session.status = 'FAILED';
    session.error = errorMessage?.trim() || 'Wallet action failed.';

    return { success: true as const };
  }

  private readonly sessionTtlMs = Math.max(config.walletBridge.sessionTtlMs, 60_000);

  private generateToken(): string {
    return randomBytes(24).toString('hex');
  }

  private buildLaunchUrl(sessionId: string, token: string): string {
    const base = config.walletBridge.baseUrl.replace(/\/+$/, '');
    return `${base}/api/wallet/bridge?sessionId=${encodeURIComponent(sessionId)}&token=${encodeURIComponent(token)}`;
  }

  private applyExpiry(session: WalletBridgeSession) {
    if (session.status !== 'PENDING') {
      return;
    }

    if (Date.now() > new Date(session.expiresAt).getTime()) {
      session.status = 'EXPIRED';
      session.error = session.error || 'Session expired.';
    }
  }

  private purgeExpiredSessions() {
    const now = Date.now();
    const maxRetentionMs = this.sessionTtlMs * 3;

    for (const [sessionId, session] of this.sessions.entries()) {
      this.applyExpiry(session);
      const age = now - new Date(session.createdAt).getTime();
      if (session.status === 'EXPIRED' && age > maxRetentionMs) {
        this.sessions.delete(sessionId);
      }
    }
  }

  private getMutablePendingSession(
    sessionId: string,
    token: string,
    expectedType: WalletBridgeSessionType
  ): WalletBridgeSession | null {
    this.purgeExpiredSessions();

    const session = this.sessions.get(sessionId);
    if (!session || session.token !== token) {
      return null;
    }

    this.applyExpiry(session);
    if (session.status !== 'PENDING') {
      return null;
    }

    if (session.type !== expectedType) {
      return null;
    }

    return session;
  }

  private toPublicSession(session: WalletBridgeSession): PublicSessionView {
    return {
      sessionId: session.id,
      type: session.type,
      status: session.status,
      createdAt: session.createdAt,
      expiresAt: session.expiresAt,
      to: session.to,
      valueWei: session.valueWei,
      walletAddress: session.walletAddress,
      txHash: session.txHash,
      error: session.error,
    };
  }
}

export const walletBridgeService = new WalletBridgeService();
