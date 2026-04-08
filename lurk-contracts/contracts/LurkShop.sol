// SPDX-License-Identifier: MIT
pragma solidity ^0.8.20;

import "@openzeppelin/contracts/access/Ownable.sol";
import "@openzeppelin/contracts/utils/ReentrancyGuard.sol";

contract LurkShop is Ownable, ReentrancyGuard {
    struct Item {
        string itemId;
        uint256 priceWei;
        bool isActive;
    }

    mapping(string => Item) public items;
    string[] public itemIds;

    event ItemPurchased(
        address indexed buyer,
        string itemId,
        uint256 amount,
        uint256 timestamp
    );

    event ItemAdded(string itemId, uint256 priceWei);
    event ItemUpdated(string itemId, uint256 priceWei, bool isActive);
    event Withdrawn(address indexed to, uint256 amount);

    constructor() Ownable(msg.sender) {}

    // Admin: Add item
    function addItem(string calldata itemId, uint256 priceWei) external onlyOwner {
        require(bytes(itemId).length > 0, "Invalid itemId");
        require(items[itemId].priceWei == 0, "Item already exists");

        items[itemId] = Item({
            itemId: itemId,
            priceWei: priceWei,
            isActive: true
        });
        itemIds.push(itemId);

        emit ItemAdded(itemId, priceWei);
    }

    // Admin: Update item
    function updateItem(
        string calldata itemId,
        uint256 priceWei,
        bool isActive
    ) external onlyOwner {
        require(items[itemId].priceWei > 0, "Item not found");

        items[itemId].priceWei = priceWei;
        items[itemId].isActive = isActive;

        emit ItemUpdated(itemId, priceWei, isActive);
    }

    // Player: Purchase item
    function purchaseItem(string calldata itemId) external payable nonReentrant {
        Item memory item = items[itemId];
        require(item.isActive, "Item not available");
        require(msg.value >= item.priceWei, "Insufficient ETH");

        // Refund excess
        if (msg.value > item.priceWei) {
            payable(msg.sender).transfer(msg.value - item.priceWei);
        }

        emit ItemPurchased(msg.sender, itemId, item.priceWei, block.timestamp);
    }

    // Admin: Withdraw funds
    function withdraw() external onlyOwner {
        uint256 balance = address(this).balance;
        require(balance > 0, "No funds");

        payable(owner()).transfer(balance);
        emit Withdrawn(owner(), balance);
    }

    // View: Get all items
    function getAllItems() external view returns (Item[] memory) {
        Item[] memory allItems = new Item[](itemIds.length);
        for (uint i = 0; i < itemIds.length; i++) {
            allItems[i] = items[itemIds[i]];
        }
        return allItems;
    }

    // View: Get item count
    function getItemCount() external view returns (uint256) {
        return itemIds.length;
    }

    receive() external payable {}
}
