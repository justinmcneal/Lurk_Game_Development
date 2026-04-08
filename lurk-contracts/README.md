# LURK Contracts Guide

Simple guide for deploying and testing `LurkShop.sol`.

## What This Folder Contains

- `contracts/LurkShop.sol`: smart contract
- `scripts/deploy.js`: deploy script (also seeds shop items)
- `test/LurkShop.test.js`: contract tests
- `hardhat.config.js`: network and compiler config

## Prerequisites

- Node.js 22 LTS recommended (Hardhat warning appears on Node 25)
- npm

Check version:

```bash
node -v
npm -v
```

If you are on Node 25, switch to Node 22 with `nvm` (recommended):

```bash
nvm install 22
nvm use 22
```

## Install Dependencies

From this folder (`lurk-contracts`):

```bash
npm install
```

## 1) Fast Local Workflow (No MetaMask, No Sepolia)

Use this first if you are new to blockchain.

Terminal A:

```bash
npm run node
```

Terminal B:

```bash
npm run deploy:local
```

What you should see:

- Contract deployed address
- Shop items added one by one

## 2) Run Tests

```bash
npm test
```

Expected result: all tests pass.

## 3) Sepolia Deployment (Real Testnet)

### 3.1 Prepare `.env`

Create `.env` from template:

```bash
cp .env.example .env
```

Fill these values:

```dotenv
SEPOLIA_RPC_URL=https://eth-sepolia.g.alchemy.com/v2/YOUR_KEY
PRIVATE_KEY=0xYOUR_PRIVATE_KEY
ETHERSCAN_API_KEY=YOUR_ETHERSCAN_KEY
```

Important:

- `PRIVATE_KEY` must be real, not placeholder
- Keep `.env` private and never commit it

### 3.2 Get MetaMask + Sepolia ETH

1. Install MetaMask extension.
2. Create a wallet.
3. Switch network to `Sepolia`.
4. Copy your wallet address (`0x...`).
5. Request free Sepolia ETH from a faucet.

### 3.3 Deploy

```bash
npm run deploy:sepolia
```

The script will:

- Deploy `LurkShop`
- Add item catalog on-chain
- Try to verify automatically on Etherscan

### 3.4 Manual Verify (if needed)

```bash
npx hardhat verify --network sepolia <DEPLOYED_ADDRESS>
```

## 4) Connect Contract To Backend + Unity

After deployment, copy the deployed contract address.

Set backend env:

- File: `lurk-backend/.env`
- Key: `SHOP_CONTRACT_ADDRESS=<DEPLOYED_ADDRESS>`

Set Unity value:

- File: `Lurk-V2/Assets/UI/Shop/ShopUIController.cs`
- Field: `shopContractAddress`

## 5) Marking Phase 2 Checklist

- `2.4 Deploy to Sepolia`: done after `npm run deploy:sepolia` succeeds
- `2.5 Verify on Etherscan`: done after verify succeeds and source is visible
- `2.6 Add items via owner`: done automatically by `scripts/deploy.js`
- `2.7 Test purchases with MetaMask`: done after a real wallet purchase confirms

## Troubleshooting

### `npm run node` fails

Common causes:

1. Unsupported Node version (use Node 22 LTS).
2. Port conflict on default Hardhat port (`8545`).
3. Missing dependencies (`npm install` again).

Quick checks:

```bash
node -v
npm install
npx hardhat node
```

If you see `Error HH8 ... private key too short`, your `.env` is using a placeholder private key.

- For local development, leave `PRIVATE_KEY=` empty.
- For Sepolia deployment, set `PRIVATE_KEY=0x...` with a real 64-hex private key.

### Deployment fails with account errors

- Ensure `PRIVATE_KEY` starts with `0x`
- Ensure wallet has Sepolia ETH
- Ensure `SEPOLIA_RPC_URL` is valid

### Etherscan verify fails

- Ensure `ETHERSCAN_API_KEY` is correct
- Wait a minute and retry verify command
- Confirm deployment network is Sepolia

## Security Notes

- Never share private key or seed phrase
- Use a dedicated test wallet for deployment
- If private key is exposed, abandon wallet and create a new one
