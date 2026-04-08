require("dotenv").config();
function getSepoliaAccounts(privateKey) {
  const trimmed = (privateKey || "").trim();
  if (!trimmed) return "EMPTY";
  const withPrefix = trimmed.startsWith("0x") ? trimmed : `0x${trimmed}`;
  const isValid = /^0x[a-fA-F0-9]{64}$/.test(withPrefix);
  return isValid ? "VALID" : `INVALID (len=${trimmed.length}, pattern=${isValid})`;
}
console.log("SEPOLIA_RPC_URL length:", (process.env.SEPOLIA_RPC_URL || "").length);
console.log("PRIVATE_KEY status:", getSepoliaAccounts(process.env.PRIVATE_KEY));
