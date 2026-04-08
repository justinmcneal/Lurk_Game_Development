import { PrismaClient } from '@prisma/client';
import { parseEther } from 'ethers';

const prisma = new PrismaClient();

async function main() {
  console.log('Seeding shop items...');

  const shopItems = [
    {
      itemId: 'oxygen_small',
      displayName: 'Oxygen Canister',
      description: 'Restores a small amount of oxygen.',
      priceEth: 0.0001,
      oneTimePurchase: false,
      category: 'CONSUMABLE' as const,
    },
    {
      itemId: 'battery_pack',
      displayName: 'Battery Pack',
      description: 'Powers devices for longer.',
      priceEth: 0.00016,
      oneTimePurchase: false,
      category: 'CONSUMABLE' as const,
    },
    {
      itemId: 'medkit',
      displayName: 'Medkit',
      description: 'Stops bleeding. Stabilizes you.',
      priceEth: 0.0002,
      oneTimePurchase: false,
      category: 'CONSUMABLE' as const,
    },
    {
      itemId: 'flashlight',
      displayName: 'Flashlight',
      description: 'Cuts through the dark.',
      priceEth: 0.00024,
      oneTimePurchase: true,
      category: 'EQUIPMENT' as const,
    },
  ];

  for (const item of shopItems) {
    const priceWei = parseEther(item.priceEth.toString()).toString();
    
    await prisma.shopItem.upsert({
      where: { itemId: item.itemId },
      update: {
        displayName: item.displayName,
        description: item.description,
        priceWei,
        priceEth: item.priceEth,
        oneTimePurchase: item.oneTimePurchase,
        category: item.category,
      },
      create: {
        itemId: item.itemId,
        displayName: item.displayName,
        description: item.description,
        priceWei,
        priceEth: item.priceEth,
        oneTimePurchase: item.oneTimePurchase,
        category: item.category,
      },
    });
    
    console.log(`  ✓ ${item.displayName} (${item.priceEth} ETH)`);
  }

  console.log('Seeding complete!');
}

main()
  .catch((e) => {
    console.error(e);
    process.exit(1);
  })
  .finally(async () => {
    await prisma.$disconnect();
  });
