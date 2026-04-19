# HackKU26: Hybrid XRPL Economy Game

A simulation game built in Godot 4.3 (.NET) featuring a dual-currency hybrid economy: **Cash** (off-chain for gameplay) and **CHD** (on-chain XRPL issued token).

## 🚀 Quick Start: Running the Project

### 1. Prerequisites
- **Godot Engine 4.3 (.NET Edition)**
- **Node.js (v18+)** & **npm**
- **Python 3.10+** (for legacy save API support)
- **MongoDB** (Local or Atlas)

### 2. Setup the Backend
The backend handles XRPL verification, conversion rates, and player data.

1. Navigate to the `backend/` directory.
2. Create a `.env` file (copy from `.env.example` if available, or see `index.js` for required variables):
   ```env
   MONGO_URI=your_mongodb_uri
   ISSUER_SEED=your_xrpl_issuer_seed
   PORT=3000
   ```
3. Install dependencies:
   ```bash
   npm install
   ```
4. Start the server:
   ```bash
   npm start
   ```

### 3. Run the Game
1. Open Godot 4.3 (.NET).
2. Import `project.godot`.
3. Ensure your C# solution is built (Build button in the top right).
4. Run the project (F5).

---

## 🛠️ Project Structure
- `Scripts/`: C# logic for game mechanics and XRPL integration.
- `Scenes/`: Godot scenes (Main HUD, Market, Career, etc.).
- `backend/`: Node.js server and XRPL utility scripts.
- `Sprites/`: Game assets including the rare Chad Body MPT items.

## 🔗 XRPL Integration
- **CHD Token**: Earned through in-game work shifts. Issued on Testnet.
- **Conversions**: 1 CHD converts to $3 Cash via the Market.
- **MPTs (Multi-Purpose Tokens)**: Rare items like the **Chad Body Shirt** are issued as MPTs on-chain.
- **Verification**: The backend verifies all on-chain transactions before crediting the player in-game.
