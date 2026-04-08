const hre = require("hardhat");

async function main() {
  console.log("Deploying LurkShop to", hre.network.name, "...");

  const LurkShop = await hre.ethers.getContractFactory("LurkShop");
  const shop = await LurkShop.deploy();
  await shop.waitForDeployment();

  const address = await shop.getAddress();
  console.log("LurkShop deployed to:", address);

  // Seed items matching backend seed.ts exactly
  const items = [
    { itemId: "oxygen_small", priceWei: hre.ethers.parseEther("0.0001") },
    { itemId: "battery_pack", priceWei: hre.ethers.parseEther("0.00016") },
    { itemId: "medkit", priceWei: hre.ethers.parseEther("0.0002") },
    { itemId: "flashlight", priceWei: hre.ethers.parseEther("0.00024") },
  ];

  console.log("\nAdding shop items...");
  for (const item of items) {
    const tx = await shop.addItem(item.itemId, item.priceWei);
    await tx.wait();
    console.log(`  Added ${item.itemId} @ ${hre.ethers.formatEther(item.priceWei)} ETH`);
  }

  console.log(`\nAll ${items.length} items added.`);
  console.log("\n--- IMPORTANT ---");
  console.log(`Set SHOP_CONTRACT_ADDRESS=${address} in your backend .env`);
  console.log(`Set shopContractAddress="${address}" in ShopUIController.cs`);

  // Verify on Etherscan if not localhost
  if (hre.network.name !== "hardhat" && hre.network.name !== "localhost") {
    console.log("\nWaiting for block confirmations before verification...");
    // Wait for a few confirmations
    const deployTx = shop.deploymentTransaction();
    if (deployTx) {
      await deployTx.wait(5);
    }

    try {
      await hre.run("verify:verify", {
        address: address,
        constructorArguments: [],
      });
      console.log("Contract verified on Etherscan!");
    } catch (error) {
      console.log("Verification failed:", error.message);
    }
  }
}

main().catch((error) => {
  console.error(error);
  process.exitCode = 1;
});
