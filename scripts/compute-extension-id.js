const fs = require("fs");
const path = require("path");
const crypto = require("crypto");

const root = path.resolve(__dirname, "..");
const pemPath = path.join(root, "browser-extension", "chromium.pem");
const crxPath = path.join(root, "browser-extension", "chromium.crx");
const distDir = path.join(root, "browser-extension", "dist", "chromium");

const pem = fs.readFileSync(pemPath, "utf8");
const privateKey = crypto.createPrivateKey(pem);
const publicDer = crypto.createPublicKey(privateKey).export({
  type: "spki",
  format: "der"
});
const hash = crypto.createHash("sha256").update(publicDer).digest();
const alphabet = "abcdefghijklmnop";
let id = "";
for (const byte of hash.subarray(0, 16)) {
  id += alphabet[byte >> 4] + alphabet[byte & 15];
}

fs.mkdirSync(distDir, { recursive: true });
fs.copyFileSync(crxPath, path.join(distDir, "reels-redirect.crx"));
fs.writeFileSync(path.join(distDir, "extension-id.txt"), `${id}\n`, "ascii");
process.stdout.write(id);
