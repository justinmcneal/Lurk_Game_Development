import dotenv from 'dotenv';
dotenv.config();

const port = parseInt(process.env.PORT || '3000', 10);

const defaultSepoliaRpcList = [
  // PublicNode maintained endpoint (usually most reliable)
  'https://ethereum-sepolia-rpc.publicnode.com',
  // Tenderly public gateway
  'https://sepolia.gateway.tenderly.co',
  // Cloudflare public (kept last; occasionally 522s)
  'https://rpc.sepolia.org',
];

const rpcUrlList = Array.from(
  new Set(
    (process.env.BLOCKCHAIN_RPC_URLS ||
      process.env.BLOCKCHAIN_RPC_URL ||
      defaultSepoliaRpcList.join(','))
      .split(',')
      .map((entry) => entry.trim())
      .filter((entry) => entry.length > 0)
  )
);

export const config = {
  port,
  nodeEnv: process.env.NODE_ENV || 'development',
  
  jwt: {
    accessSecret: process.env.JWT_ACCESS_SECRET || 'change-me-access',
    refreshSecret: process.env.JWT_REFRESH_SECRET || 'change-me-refresh',
    accessExpiry: process.env.ACCESS_TOKEN_EXPIRY || '15m',
    refreshExpiry: process.env.REFRESH_TOKEN_EXPIRY || '7d',
  },
  
  cors: {
    origins: process.env.CORS_ORIGINS?.split(',') || ['*'],
  },
  
  rateLimit: {
    windowMs: parseInt(process.env.RATE_LIMIT_WINDOW_MS || '60000', 10),
    maxRequests: parseInt(process.env.RATE_LIMIT_MAX_REQUESTS || '100', 10),
  },

  blockchain: {
    rpcUrl: rpcUrlList[0] || 'https://rpc.sepolia.org',
    rpcUrls: rpcUrlList,
    networkId: parseInt(process.env.BLOCKCHAIN_NETWORK_ID || '11155111', 10),
    shopContractAddress: process.env.SHOP_CONTRACT_ADDRESS || '',
  },

  walletBridge: {
    baseUrl: process.env.WALLET_BRIDGE_BASE_URL || `http://localhost:${port}`,
    walletConnectProjectId: process.env.WALLETCONNECT_PROJECT_ID || '',
    sessionTtlMs: parseInt(process.env.WALLET_BRIDGE_SESSION_TTL_MS || '300000', 10),
  },
};

// Validate required config
if (config.nodeEnv === 'production') {
  if (config.jwt.accessSecret === 'change-me-access') {
    throw new Error('JWT_ACCESS_SECRET must be set in production!');
  }
  if (config.jwt.refreshSecret === 'change-me-refresh') {
    throw new Error('JWT_REFRESH_SECRET must be set in production!');
  }
}
