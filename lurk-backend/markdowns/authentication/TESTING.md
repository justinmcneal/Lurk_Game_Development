# Testing Guide: Lurk Authentication System

Complete step-by-step testing process for the authentication backend and Unity client.

---

## Prerequisites Checklist

- [ ] Node.js 18+ installed
- [ ] PostgreSQL 15+ installed (or Docker)
- [ ] Unity 2022.3+ with project open
- [ ] Terminal/Command Prompt
- [ ] curl (or Postman/Insomnia)

---

## Part 1: Backend Setup & Testing (15-20 minutes)

### Step 1: Start PostgreSQL Database

**Option A: Using Docker (Recommended)**
```bash
# Start PostgreSQL container
docker run -d \
  --name lurk-postgres \
  -e POSTGRES_DB=lurk_db \
  -e POSTGRES_USER=postgres \
  -e POSTGRES_PASSWORD=postgres \
  -p 5432:5432 \
  postgres:15

# Verify it's running
docker ps | grep lurk-postgres
```

**Option B: Local PostgreSQL**
```bash
# Create database (if using local install)
createdb lurk_db

# Update DATABASE_URL in .env with your credentials
```

**✅ Verify:** Check if port 5432 is listening:
```bash
# macOS/Linux
lsof -i :5432

# Windows
netstat -an | findstr 5432
```

---

### Step 2: Install Dependencies

```bash
cd /Users/justinmcnealcaronongan/Documents/GitHub/Lurk-V2/lurk-backend

# Install packages
npm install

# Expected output: Should install ~30-40 packages without errors
```

**✅ Verify:** Check for `node_modules/` folder:
```bash
ls -la | grep node_modules
```

---

### Step 3: Setup Database Schema

```bash
# Generate Prisma client
npm run db:generate

# Push schema to database (creates tables)
npm run db:push
```

**Expected Output:**
```
✔ Generated Prisma Client
Your database is now in sync with your Prisma schema.
```

**✅ Verify Database Tables:**
```bash
# Option 1: Open Prisma Studio (GUI)
npm run db:studio
# Opens http://localhost:5555 - you should see tables: User, RefreshToken, UserSettings, etc.

# Option 2: Connect via psql
psql lurk_db -c "\dt"
# Should list: User, RefreshToken, UserSettings, GameSession, SessionPlayer
```

---

### Step 4: Start Backend Server

```bash
# Start development server with hot reload
npm run dev
```

**Expected Output:**
```
[DB] Connected to PostgreSQL
[Server] Lurk Backend running on port 3000
[Server] Environment: development
[Server] Health check: http://localhost:3000/health
```

**✅ Verify Server is Running:**
```bash
# In a NEW terminal window
curl http://localhost:3000/health
```

**Expected Response:**
```json
{
  "success": true,
  "status": "healthy",
  "timestamp": "2026-02-08T...",
  "version": "1.0.0"
}
```

**Common Issues:**
- Port 3000 already in use → Change `PORT=3001` in `.env`
- Database connection error → Check PostgreSQL is running
- "Cannot find module" → Run `npm install` again

---

### Step 5: Test Registration Endpoint

```bash
# Register a new user
curl -X POST http://localhost:3000/api/auth/register \
  -H "Content-Type: application/json" \
  -d '{
    "username": "testplayer",
    "password": "password123",
    "email": "test@example.com"
  }'
```

**✅ Expected Success Response:**
```json
{
  "success": true,
  "user": {
    "id": "550e8400-e29b-41d4-a716-446655440000",
    "username": "testplayer",
    "email": "test@example.com",
    "displayName": "testplayer",
    "role": "PLAYER",
    "createdAt": "2026-02-08T12:00:00.000Z",
    "lastLoginAt": "2026-02-08T12:00:00.000Z"
  },
  "accessToken": "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9...",
  "refreshToken": "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9...",
  "expiresAt": "2026-02-08T12:15:00.000Z"
}
```

**Save these tokens for next steps!**

**Test Validation (should fail):**
```bash
# Username too short
curl -X POST http://localhost:3000/api/auth/register \
  -H "Content-Type: application/json" \
  -d '{"username": "ab", "password": "password123"}'

# Expected: {"success": false, "error": "Validation failed", ...}
```

---

### Step 6: Test Login Endpoint

```bash
# Login with the user you just created
curl -X POST http://localhost:3000/api/auth/login \
  -H "Content-Type: application/json" \
  -d '{
    "username": "testplayer",
    "password": "password123"
  }'
```

**✅ Expected:** Same structure as registration response (new tokens)

**Test Wrong Password (should fail):**
```bash
curl -X POST http://localhost:3000/api/auth/login \
  -H "Content-Type: application/json" \
  -d '{
    "username": "testplayer",
    "password": "wrongpassword"
  }'

# Expected: {"success": false, "error": "Invalid username or password"}
```

---

### Step 7: Test Protected Endpoint (Get Current User)

```bash
# Replace YOUR_ACCESS_TOKEN with the accessToken from step 5 or 6
export ACCESS_TOKEN="eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9..."

curl http://localhost:3000/api/auth/me \
  -H "Authorization: Bearer $ACCESS_TOKEN"
```

**✅ Expected Response:**
```json
{
  "success": true,
  "user": {
    "id": "...",
    "username": "testplayer",
    "email": "test@example.com",
    ...
  }
}
```

**Test Without Token (should fail):**
```bash
curl http://localhost:3000/api/auth/me

# Expected: {"success": false, "error": "Authorization header required", "code": "NO_AUTH_HEADER"}
```

---

### Step 8: Test Session Status

```bash
curl http://localhost:3000/api/auth/session \
  -H "Authorization: Bearer $ACCESS_TOKEN"
```

**✅ Expected Response:**
```json
{
  "success": true,
  "isAuthenticated": true,
  "user": { ... },
  "expiresAt": "2026-02-08T12:15:00.000Z"
}
```

---

### Step 9: Test Token Refresh

```bash
# Replace YOUR_REFRESH_TOKEN with the refreshToken from step 5/6
export REFRESH_TOKEN="eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9..."

curl -X POST http://localhost:3000/api/auth/refresh \
  -H "Content-Type: application/json" \
  -d "{\"refreshToken\": \"$REFRESH_TOKEN\"}"
```

**✅ Expected Response:**
```json
{
  "success": true,
  "user": { ... },
  "accessToken": "eyJ...",  // NEW access token
  "refreshToken": "eyJ...", // NEW refresh token (rotation)
  "expiresAt": "..."
}
```

**Important:** The old refresh token is now revoked! Save the new one.

---

### Step 10: Test Logout

```bash
export NEW_ACCESS_TOKEN="..." # from step 9
export NEW_REFRESH_TOKEN="..." # from step 9

curl -X POST http://localhost:3000/api/auth/logout \
  -H "Authorization: Bearer $NEW_ACCESS_TOKEN" \
  -H "Content-Type: application/json" \
  -d "{\"refreshToken\": \"$NEW_REFRESH_TOKEN\"}"
```

**✅ Expected Response:**
```json
{
  "success": true,
  "message": "Logged out successfully"
}
```

**Verify Token is Revoked:**
```bash
# Try to refresh with the revoked token
curl -X POST http://localhost:3000/api/auth/refresh \
  -H "Content-Type: application/json" \
  -d "{\"refreshToken\": \"$NEW_REFRESH_TOKEN\"}"

# Expected: {"success": false, "error": "Refresh token has been revoked"}
```

---

### ✅ Backend Testing Complete!

**Summary Checklist:**
- [✅] PostgreSQL running
- [✅] Server starts without errors
- [✅] Health check returns 200
- [✅] Can register new user
- [✅] Can login
- [✅] Can access protected `/auth/me`
- [✅] Can check session status
- [✅] Can refresh token
- [✅] Can logout
- [✅] Revoked tokens fail

---

## Part 2: Unity Client Testing (15-20 minutes)

### Step 11: Open Unity Project

```bash
# Make sure backend is still running!
# Open Unity Hub → Open Lurk-V2 project
```

---

### Step 12: Configure AuthService

1. **Open LoginScene** (`Assets/Scenes/LoginScene.unity`)
2. **Check AuthService Configuration:**
   - AuthService will auto-create on first use (Singleton pattern)
   - Verify base URL is correct: `http://localhost:3000/api`
   
3. **Optional: Pre-create AuthService GameObject:**
   - Create Empty GameObject: `GameObject → Create Empty`
   - Rename to "AuthService"
   - Add Component: `AuthService.cs`
   - Set `Base Url` to `http://localhost:3000/api`
   - Check `DontDestroyOnLoad` in Inspector

---

### Step 13: Test Registration Flow (Play Mode)

1. **Enter Play Mode** (Ctrl/Cmd + P)
2. **In the Signup Panel:**
   - Username: `unityplayer1`
   - Password: `password123`
   - Confirm Password: `password123`
   - Email: `unity@test.com` (optional)
3. **Click "Sign Up"**

**✅ Expected Behavior:**
- Loading text appears: "Connecting..."
- After ~1-2 seconds: Scene transitions to StartScene
- Console shows: `[AuthService] Logged in as: unityplayer1`

**Check Backend Terminal:**
```
POST /api/auth/register 201 - 234ms
```

---

### Step 14: Test Persistent Login

1. **Stop Play Mode**
2. **Enter Play Mode Again**

**✅ Expected Behavior:**
- LoginScene should immediately skip to StartScene
- Console shows: `[AuthService] Session restored for: unityplayer1`
- No login prompt shown (already authenticated)

---

### Step 15: Test Logout

1. **While in Play Mode (StartScene):**
2. **Open Console and run:**
   ```csharp
   // In Unity Console (Window → General → Console)
   // Type this in a debug trigger or create a logout button
   AuthService.Instance.Logout(success => {
       Debug.Log("Logout: " + success);
   });
   ```

3. **Or add a temporary logout button in StartScene:**
   - Create UI Button
   - Add this script to button OnClick:
   ```csharp
   public void TestLogout() {
       AuthService.Instance.Logout(success => {
           Debug.Log("Logged out: " + success);
           UnityEngine.SceneManagement.SceneManager.LoadScene("LoginScene");
       });
   }
   ```

**✅ Expected:**
- Console: `[AuthService] Session cleared`
- Returns to LoginScene

---

### Step 16: Test Login Flow

1. **Enter Play Mode → LoginScene**
2. **In Login Panel:**
   - Username: `unityplayer1`
   - Password: `password123`
3. **Click "Login"**

**✅ Expected:**
- Loading indicator appears
- Scene transitions to StartScene
- Console: `[LoginUI] Login successful!`

---

### Step 17: Test Invalid Login

1. **Enter Play Mode → LoginScene**
2. **Enter wrong password:**
   - Username: `unityplayer1`
   - Password: `wrongpassword`
3. **Click "Login"**

**✅ Expected:**
- Red error text appears: "Invalid username or password"
- Stays on LoginScene
- Error disappears after 3 seconds

---

### Step 18: Test Token Auto-Refresh

**This requires waiting 14+ minutes or manually setting shorter token expiry:**

**Quick Test (Backend Modification):**
1. Stop backend server
2. Edit `lurk-backend/.env`:
   ```env
   ACCESS_TOKEN_EXPIRY="30s"  # Changed from 15m
   ```
3. Restart backend: `npm run dev`
4. Login in Unity
5. Wait 20 seconds (don't close Unity)
6. Check console after 30 seconds

**✅ Expected Console Output:**
```
[AuthService] Token expiring soon, refreshing...
[AuthService] Token refreshed successfully
```

**Verify in Backend Terminal:**
```
POST /api/auth/refresh 200 - 45ms
```

---

### Step 19: Test 401 Auto-Retry

**Simulate expired token:**

1. **While logged in, manually corrupt the token:**
   - Unity → Window → General → Console
   - Add temporary code to test:
   ```csharp
   // Corrupt the access token
   var authService = AuthService.Instance;
   authService.AccessToken = "invalid_token_abc123";
   
   // Try to make an authenticated request
   authService.GetCurrentUser((user, error) => {
       if (user != null) {
           Debug.Log("Got user: " + user.username);
       } else {
           Debug.LogError("Error: " + error);
       }
   });
   ```

**✅ Expected:**
- Console: `[AuthService] Got 401, attempting token refresh...`
- Console: `[AuthService] Token refreshed successfully`
- Request succeeds after retry

---

### Step 20: Test Offline Fallback

1. **Stop the backend server** (Ctrl+C in terminal)
2. **Enter Unity Play Mode → LoginScene**
3. **Try to register:**
   - Username: `offlineplayer`
   - Password: `test123`

**✅ Expected (if `allowOfflineMode = true`):**
- Error appears: "Playing in offline mode (no server connection)"
- After 1.5 seconds: Loads StartScene
- Console: `[LoginUI] Server unavailable, trying offline mode...`

**Test Offline Login:**
- Stop and restart Play Mode
- Try logging in with the offline account
- Should work using local PlayerPrefs

---

### Step 21: Verify Data Persistence

**Check PlayerPrefs (macOS):**
```bash
defaults read ~/Library/Preferences/com.YourCompany.Lurk-V2.plist | grep Auth
```

**Check PlayerPrefs (Windows):**
- Registry Editor: `HKEY_CURRENT_USER\Software\Unity\YourCompany\Lurk-V2`

**✅ Expected Keys:**
- `Auth_AccessToken`
- `Auth_RefreshToken`
- `Auth_TokenExpiry`
- `Auth_UserData`

---

### Step 22: Test Multi-User Accounts

1. **Logout from current user**
2. **Register a second user:** `unityplayer2`
3. **Logout and login as first user:** `unityplayer1`
4. **Check backend database:**
   ```bash
   npm run db:studio
   ```
   - Open http://localhost:5555
   - Click "User" table
   - You should see both `unityplayer1` and `unityplayer2`

---

### ✅ Unity Testing Complete!

**Summary Checklist:**
- [ ] Can register new account
- [ ] Session persists after restart
- [ ] Can logout
- [ ] Can login
- [ ] Invalid credentials show error
- [ ] Token auto-refreshes before expiry
- [ ] 401 triggers automatic retry
- [ ] Offline fallback works
- [ ] PlayerPrefs stores tokens
- [ ] Multiple users can be created

---

## Part 3: Integration Testing (10 minutes)

### Test 23: Multiple Devices (Simulated)

1. **Login from Unity with `deviceId`**
2. **Check database:**
   ```bash
   npm run db:studio
   ```
3. **Navigate to RefreshToken table**

**✅ Expected:**
- See entry with `deviceId` matching Unity's `SystemInfo.deviceUniqueIdentifier`
- Multiple refresh tokens for same user = multiple devices

---

### Test 24: Logout All Devices

**Using curl:**
```bash
curl -X POST http://localhost:3000/api/auth/logout \
  -H "Authorization: Bearer $ACCESS_TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"allDevices": true}'
```

**✅ Verify in Database:**
- All refresh tokens for that user should have `isRevoked = true`

---

### Test 25: Rate Limiting

**Spam login attempts:**
```bash
for i in {1..15}; do
  curl -X POST http://localhost:3000/api/auth/login \
    -H "Content-Type: application/json" \
    -d '{"username":"test","password":"wrong"}' &
done
wait
```

**✅ Expected:**
- First 10 requests: Return normal errors
- After 10th request: `{"error": "Too many authentication attempts", "code": "AUTH_RATE_LIMIT_EXCEEDED"}`

---

### Test 26: CORS Headers

```bash
curl -v http://localhost:3000/api/auth/me \
  -H "Origin: http://localhost:3001"
```

**✅ Check Response Headers:**
```
Access-Control-Allow-Origin: *
Access-Control-Allow-Methods: GET, POST, PUT, PATCH, DELETE, OPTIONS
```

---

## Troubleshooting Guide

### Backend Issues

**Problem: "Cannot connect to database"**
```bash
# Check PostgreSQL is running
docker ps | grep postgres

# Check connection string
cat lurk-backend/.env | grep DATABASE_URL

# Test connection manually
psql "postgresql://postgres:postgres@localhost:5432/lurk_db"
```

**Problem: "Port 3000 already in use"**
```bash
# Find process using port 3000
lsof -i :3000  # macOS/Linux
netstat -ano | findstr 3000  # Windows

# Kill it or change port in .env
```

**Problem: "Module not found"**
```bash
cd lurk-backend
rm -rf node_modules package-lock.json
npm install
npm run db:generate
```

---

### Unity Issues

**Problem: "Cannot connect to server"**
1. Check backend is running: `curl http://localhost:3000/health`
2. Check AuthService Base URL: Should be `http://localhost:3000/api`
3. Check firewall isn't blocking port 3000

**Problem: "Session not persisting"**
1. Check PlayerPrefs location
2. Clear PlayerPrefs: `Tools → Clear All PlayerPrefs` (your custom tool)
3. Try login again

**Problem: "Offline mode not working"**
1. Check `allowOfflineMode = true` in LoginUI Inspector
2. Verify AuthManager.cs still exists (not deleted)

---

## Performance Benchmarks

**Expected Response Times:**

| Endpoint | Average Time |
|----------|-------------|
| `/auth/register` | 200-300ms |
| `/auth/login` | 200-300ms |
| `/auth/refresh` | 40-60ms |
| `/auth/me` | 20-40ms |
| `/auth/logout` | 30-50ms |

**If times are slower:**
- Check database connection pooling
- Verify bcrypt cost (should be 12)
- Check for network latency

---

## Next Steps After Testing

Once all tests pass:

1. **Change JWT secrets in production:**
   ```bash
   node -e "console.log(require('crypto').randomBytes(32).toString('hex'))"
   ```

2. **Deploy backend to cloud:**
   - Heroku: Free tier for testing
   - Railway: Excellent for Node.js + PostgreSQL
   - DigitalOcean: $5/month droplet

3. **Update Unity Base URL:**
   - Change from `http://localhost:3000/api`
   - To your production URL: `https://your-domain.com/api`

4. **Enable HTTPS:**
   - Required for production
   - Use Let's Encrypt (free SSL)

5. **Add monitoring:**
   - Sentry for error tracking
   - LogRocket for session replay

---

## Quick Reference: Common Commands

```bash
# Start everything
docker start lurk-postgres
cd lurk-backend && npm run dev

# Reset database
npm run db:push -- --force-reset

# View database
npm run db:studio

# Check logs
tail -f lurk-backend/logs/server.log

# Unity: Clear auth state
# Tools → Clear All PlayerPrefs
```

---

**🎉 All tests passing? You have a fully working authentication system!**
