import { PrismaClient } from '@prisma/client';
import { ethers, JsonRpcProvider } from 'ethers';
import { v4 as uuidv4 } from 'uuid';
import { config } from '../config';

const prisma = new PrismaClient();

export class WalletService {
  private getProviders(): JsonRpcProvider[] {
    const urls =
      (config.blockchain.rpcUrls && config.blockchain.rpcUrls.length > 0
        ? config.blockchain.rpcUrls
        : [config.blockchain.rpcUrl]).filter(Boolean);

    return urls.map(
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
  }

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
          nonce: uuidv4(),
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

  /**
   * Get on-chain balance for user's linked wallet
   */
  async getBalance(userId: string) {
    const wallet = await prisma.wallet.findUnique({ where: { userId } });
    if (!wallet) {
      throw new Error('No wallet linked');
    }

    const providers = this.getProviders();
    let lastError: unknown = null;

    for (const provider of providers) {
      try {
        const balance = await provider.getBalance(wallet.address);
        return {
          address: wallet.address,
          balanceWei: balance.toString(),
          balanceEth: ethers.formatEther(balance),
        };
      } catch (err) {
        lastError = err;
        continue;
      }
    }

    throw lastError || new Error('Unable to fetch balance from any RPC');
  }
}

export const walletService = new WalletService();
