const { expect } = require("chai");
const { ethers } = require("hardhat");

describe("LurkShop", function () {
  let shop;
  let owner;
  let buyer;

  beforeEach(async function () {
    [owner, buyer] = await ethers.getSigners();
    const LurkShop = await ethers.getContractFactory("LurkShop");
    shop = await LurkShop.deploy();
    await shop.waitForDeployment();
  });

  describe("Deployment", function () {
    it("should set the deployer as owner", async function () {
      expect(await shop.owner()).to.equal(owner.address);
    });

    it("should start with zero items", async function () {
      expect(await shop.getItemCount()).to.equal(0);
    });
  });

  describe("Item Management", function () {
    it("should allow owner to add an item", async function () {
      const priceWei = ethers.parseEther("0.0001");
      await expect(shop.addItem("oxygen_small", priceWei))
        .to.emit(shop, "ItemAdded")
        .withArgs("oxygen_small", priceWei);

      expect(await shop.getItemCount()).to.equal(1);
    });

    it("should reject duplicate itemId", async function () {
      const priceWei = ethers.parseEther("0.0001");
      await shop.addItem("oxygen_small", priceWei);
      await expect(shop.addItem("oxygen_small", priceWei)).to.be.revertedWith(
        "Item already exists"
      );
    });

    it("should reject empty itemId", async function () {
      await expect(
        shop.addItem("", ethers.parseEther("0.001"))
      ).to.be.revertedWith("Invalid itemId");
    });

    it("should reject non-owner adding items", async function () {
      await expect(
        shop.connect(buyer).addItem("oxygen_small", ethers.parseEther("0.0001"))
      ).to.be.revertedWithCustomError(shop, "OwnableUnauthorizedAccount");
    });

    it("should allow owner to update an item", async function () {
      await shop.addItem("oxygen_small", ethers.parseEther("0.0001"));

      const newPrice = ethers.parseEther("0.0002");
      await expect(shop.updateItem("oxygen_small", newPrice, false))
        .to.emit(shop, "ItemUpdated")
        .withArgs("oxygen_small", newPrice, false);
    });

    it("should reject updating non-existent item", async function () {
      await expect(
        shop.updateItem("fake_item", ethers.parseEther("0.001"), true)
      ).to.be.revertedWith("Item not found");
    });
  });

  describe("Purchases", function () {
    const itemPrice = ethers.parseEther("0.00024");

    beforeEach(async function () {
      await shop.addItem("flashlight", itemPrice);
    });

    it("should allow purchase with exact ETH", async function () {
      await expect(
        shop.connect(buyer).purchaseItem("flashlight", { value: itemPrice })
      ).to.emit(shop, "ItemPurchased");
    });

    it("should refund excess ETH", async function () {
      const excessAmount = ethers.parseEther("0.01");
      const balanceBefore = await ethers.provider.getBalance(buyer.address);

      const tx = await shop
        .connect(buyer)
        .purchaseItem("flashlight", { value: excessAmount });
      const receipt = await tx.wait();
      const gasCost = receipt.gasUsed * receipt.gasPrice;

      const balanceAfter = await ethers.provider.getBalance(buyer.address);
      // Buyer should only have spent itemPrice + gas, not the full excessAmount
      const spent = balanceBefore - balanceAfter;
      expect(spent).to.be.closeTo(itemPrice + gasCost, ethers.parseEther("0.0001"));
    });

    it("should reject purchase with insufficient ETH", async function () {
      await expect(
        shop.connect(buyer).purchaseItem("flashlight", {
          value: ethers.parseEther("0.00001"),
        })
      ).to.be.revertedWith("Insufficient ETH");
    });

    it("should reject purchase of inactive item", async function () {
      await shop.updateItem("flashlight", itemPrice, false);
      await expect(
        shop
          .connect(buyer)
          .purchaseItem("flashlight", { value: itemPrice })
      ).to.be.revertedWith("Item not available");
    });
  });

  describe("Withdraw", function () {
    it("should allow owner to withdraw funds", async function () {
      const itemPrice = ethers.parseEther("0.00024");
      await shop.addItem("flashlight", itemPrice);
      await shop
        .connect(buyer)
        .purchaseItem("flashlight", { value: itemPrice });

      const balanceBefore = await ethers.provider.getBalance(owner.address);

      const tx = await shop.withdraw();
      const receipt = await tx.wait();
      const gasCost = receipt.gasUsed * receipt.gasPrice;

      const balanceAfter = await ethers.provider.getBalance(owner.address);
      expect(balanceAfter).to.be.closeTo(
        balanceBefore + itemPrice - gasCost,
        ethers.parseEther("0.0001")
      );
    });

    it("should reject withdraw with no funds", async function () {
      await expect(shop.withdraw()).to.be.revertedWith("No funds");
    });

    it("should reject non-owner withdraw", async function () {
      await expect(
        shop.connect(buyer).withdraw()
      ).to.be.revertedWithCustomError(shop, "OwnableUnauthorizedAccount");
    });
  });

  describe("View Functions", function () {
    it("should return all items", async function () {
      await shop.addItem("oxygen_small", ethers.parseEther("0.0001"));
      await shop.addItem("flashlight", ethers.parseEther("0.00024"));

      const allItems = await shop.getAllItems();
      expect(allItems.length).to.equal(2);
      expect(allItems[0].itemId).to.equal("oxygen_small");
      expect(allItems[1].itemId).to.equal("flashlight");
    });
  });
});
