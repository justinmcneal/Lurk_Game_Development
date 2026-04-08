# Authentication Flow Diagrams

Visual guides for understanding the authentication system.

---

## 1. Registration Flow

```
Unity Client                 Backend Server              Database
     |                             |                         |
     |  POST /auth/register        |                         |
     |  {username, password}       |                         |
     |---------------------------->|                         |
     |                             |                         |
     |                             | Validate input          |
     |                             | (username length, etc)  |
     |                             |                         |
     |                             | Check if username exists|
     |                             |------------------------>|
     |                             |<------------------------|
     |                             | (not found - OK)        |
     |                             |                         |
     |                             | Hash password (bcrypt)  |
     |                             |                         |
     |                             | Create user             |
     |                             |------------------------>|
     |                             |<------------------------|
     |                             | (user created)          |
     |                             |                         |
     |                             | Generate JWT tokens     |
     |                             | - Access (15min)        |
     |                             | - Refresh (7 days)      |
     |                             |                         |
     |                             | Store refresh token     |
     |                             |------------------------>|
     |                             |<------------------------|
     |                             |                         |
     |  {success, user, tokens}    |                         |
     |<----------------------------|                         |
     |                             |                         |
     | Save tokens to PlayerPrefs  |                         |
     | Start auto-refresh timer    |                         |
     | Navigate to StartScene      |                         |
     |                             |                         |
```

---

## 2. Login Flow

```
Unity Client                 Backend Server              Database
     |                             |                         |
     |  POST /auth/login           |                         |
     |  {username, password}       |                         |
     |---------------------------->|                         |
     |                             |                         |
     |                             | Find user by username   |
     |                             |------------------------>|
     |                             |<------------------------|
     |                             | (user found)            |
     |                             |                         |
     |                             | Verify password         |
     |                             | bcrypt.compare()        |
     |                             |                         |
     |                             | Generate new JWT tokens |
     |                             |                         |
     |                             | Store refresh token     |
     |                             |------------------------>|
     |                             |<------------------------|
     |                             |                         |
     |                             | Update lastLoginAt      |
     |                             |------------------------>|
     |                             |<------------------------|
     |                             |                         |
     |  {success, user, tokens}    |                         |
     |<----------------------------|                         |
     |                             |                         |
     | Save tokens to PlayerPrefs  |                         |
     | Restore session             |                         |
     | Navigate to StartScene      |                         |
     |                             |                         |
```

---

## 3. Token Refresh Flow (Automatic)

```
Unity Client                 Backend Server              Database
     |                             |                         |
     | [Timer checks expiry]       |                         |
     | Access token expires in     |                         |
     | < 60 seconds                |                         |
     |                             |                         |
     |  POST /auth/refresh         |                         |
     |  {refreshToken}             |                         |
     |---------------------------->|                         |
     |                             |                         |
     |                             | Verify refresh token JWT|
     |                             |                         |
     |                             | Check token in DB       |
     |                             |------------------------>|
     |                             |<------------------------|
     |                             | (found, not revoked)    |
     |                             |                         |
     |                             | Revoke old refresh token|
     |                             |------------------------>|
     |                             |<------------------------|
     |                             |                         |
     |                             | Generate new tokens     |
     |                             |                         |
     |                             | Store new refresh token |
     |                             |------------------------>|
     |                             |<------------------------|
     |                             |                         |
     |  {success, tokens}          |                         |
     |<----------------------------|                         |
     |                             |                         |
     | Update stored tokens        |                         |
     | Continue game session       |                         |
     |                             |                         |
```

---

## 4. Protected Request with 401 Retry

```
Unity Client                 Backend Server              Database
     |                             |                         |
     |  GET /auth/me               |                         |
     |  Authorization: Bearer <token>                        |
     |---------------------------->|                         |
     |                             |                         |
     |                             | Verify access token     |
     |                             | jwt.verify()            |
     |                             | ❌ EXPIRED/INVALID      |
     |                             |                         |
     |  401 Unauthorized           |                         |
     |  {code: INVALID_TOKEN}      |                         |
     |<----------------------------|                         |
     |                             |                         |
     | Detect 401                  |                         |
     | Attempt token refresh       |                         |
     |                             |                         |
     |  POST /auth/refresh         |                         |
     |  {refreshToken}             |                         |
     |---------------------------->|                         |
     |                             |                         |
     |                             | [Refresh flow happens]  |
     |                             |                         |
     |  {success, new tokens}      |                         |
     |<----------------------------|                         |
     |                             |                         |
     | Retry original request      |                         |
     |  GET /auth/me               |                         |
     |  Authorization: Bearer <NEW_TOKEN>                    |
     |---------------------------->|                         |
     |                             |                         |
     |                             | ✅ Token valid          |
     |                             |                         |
     |                             | Get user from DB        |
     |                             |------------------------>|
     |                             |<------------------------|
     |                             |                         |
     |  {success, user}            |                         |
     |<----------------------------|                         |
     |                             |                         |
     | Continue with response      |                         |
     |                             |                         |
```

---

## 5. Logout Flow

```
Unity Client                 Backend Server              Database
     |                             |                         |
     |  POST /auth/logout          |                         |
     |  Authorization: Bearer <token>                        |
     |  {refreshToken}             |                         |
     |---------------------------->|                         |
     |                             |                         |
     |                             | Verify access token     |
     |                             |                         |
     |                             | Find refresh token      |
     |                             |------------------------>|
     |                             |<------------------------|
     |                             |                         |
     |                             | Set isRevoked = true    |
     |                             |------------------------>|
     |                             |<------------------------|
     |                             |                         |
     |  {success: true}            |                         |
     |<----------------------------|                         |
     |                             |                         |
     | Clear PlayerPrefs tokens    |                         |
     | Stop auto-refresh timer     |                         |
     | Navigate to LoginScene      |                         |
     |                             |                         |
```

---

## 6. Multi-Device Session Management

```
Device A (Unity)             Backend Server              Database
     |                             |                         |
     |  POST /auth/login           |                         |
     |  {deviceId: "ABC123"}       |                         |
     |---------------------------->|                         |
     |                             |                         |
     |                             | Create refresh token    |
     |                             | with deviceId="ABC123"  |
     |                             |------------------------>|
     |                             |<------------------------|
     |                             |
     
Device B (Unity)             Backend Server              Database
     |                             |                         |
     |  POST /auth/login           |                         |
     |  (same user)                |                         |
     |  {deviceId: "XYZ789"}       |                         |
     |---------------------------->|                         |
     |                             |                         |
     |                             | Create ANOTHER token    |
     |                             | with deviceId="XYZ789"  |
     |                             |------------------------>|
     |                             |<------------------------|
     
Database now has:
  RefreshToken[1]: userId=..., deviceId="ABC123", isRevoked=false
  RefreshToken[2]: userId=..., deviceId="XYZ789", isRevoked=false
  
Device B logout all:
     |  POST /auth/logout          |                         |
     |  {allDevices: true}         |                         |
     |---------------------------->|                         |
     |                             | Set ALL user's tokens   |
     |                             | isRevoked = true        |
     |                             |------------------------>|
     
Device A (next refresh attempt):
     |  POST /auth/refresh         |                         |
     |  {refreshToken}             |                         |
     |---------------------------->|                         |
     |                             |                         |
     |                             | Check token in DB       |
     |                             |------------------------>|
     |                             |<------------------------|
     |                             | ❌ isRevoked=true       |
     |                             |                         |
     |  401 Token revoked          |                         |
     |<----------------------------|                         |
     |                             |                         |
     | Show "Session expired"      |                         |
     | Return to LoginScene        |                         |
     |                             |                         |
```

---

## 7. Offline Fallback Flow

```
Unity Client                 Backend Server (DOWN)
     |                             |
     |  POST /auth/login           |
     |  {username, password}       |
     |---------------------------✗ connection timeout
     |                             
     | Detect server unavailable   
     | (allowOfflineMode = true)   
     |                             
     | Call AuthManager.Login()    
     | (local PlayerPrefs auth)    
     |                             
     | [Check PlayerPrefs]         
     | Key: "Auth_User_username"   
     | Value: password hash        
     |                             
     | Compare hashes locally      
     | ✅ Match!                   
     |                             
     | Set offline login state     
     | Display "Offline Mode"      
     | Navigate to StartScene      
     |                             
     | [Game runs with limited    
     |  functionality - no server  
     |  sync, no multiplayer]      
     |                             
```

---

## 8. Token Expiry Timeline

```
Time: 0:00      User logs in
                ├─ Access Token issued (expires at 0:15)
                └─ Refresh Token issued (expires at 7 days)

Time: 0:14      Unity checks expiry
                └─ < 60 seconds remaining
                └─ Triggers auto-refresh

Time: 0:14:30   Refresh request sent
                ├─ Old refresh token revoked
                ├─ New access token issued (expires at 0:29:30)
                └─ New refresh token issued (expires at 7 days + 0:14:30)

Time: 0:15      Old access token would expire
                └─ But already refreshed at 0:14!

Time: 0:28:30   Unity checks expiry again
                └─ Triggers another refresh

Time: 7 days    Refresh token expires
                └─ User must login again
```

---

## 9. Database Schema Relationships

```
┌─────────────────┐
│      User       │
│─────────────────│
│ id (PK)         │◄──┐
│ username        │   │
│ passwordHash    │   │
│ email           │   │
│ role            │   │
│ isBanned        │   │
└─────────────────┘   │
         │            │
         │ 1:N        │
         │            │
         ▼            │
┌─────────────────┐   │
│ RefreshToken    │   │
│─────────────────│   │
│ id (PK)         │   │
│ token           │   │
│ userId (FK)     │───┘
│ deviceId        │
│ expiresAt       │
│ isRevoked       │
└─────────────────┘

┌─────────────────┐
│  UserSettings   │◄── 1:1 ───┐
│─────────────────│           │
│ userId (FK)     │───────────┘
│ displaySettings │
│ audioSettings   │
│ controlSettings │
└─────────────────┘

┌─────────────────┐
│  GameSession    │ (Future multiplayer)
│─────────────────│
│ id (PK)         │
│ hostId (FK)     │───┐
│ joinCode        │   │ 1:N
│ state           │   │
│ maxPlayers      │   ▼
└─────────────────┘   ┌─────────────────┐
                      │ SessionPlayer   │
                      │─────────────────│
                      │ sessionId (FK)  │
                      │ userId (FK)     │
                      │ isReady         │
                      └─────────────────┘
```

---

## 10. Error Handling Flow

```
Any Request
     │
     ▼
┌─────────────────┐
│ Rate Limiter    │
└────────┬────────┘
         │ ✅ OK (< 10 req/min)
         ▼
┌─────────────────┐
│ CORS Check      │
└────────┬────────┘
         │ ✅ OK (origin allowed)
         ▼
┌─────────────────┐
│ Body Parser     │
└────────┬────────┘
         │ ✅ Valid JSON
         ▼
┌─────────────────┐
│ Auth Middleware │ (if protected route)
└────────┬────────┘
         │ ✅ Valid token
         ▼
┌─────────────────┐
│ Validator       │ (Zod schema)
└────────┬────────┘
         │ ✅ Valid fields
         ▼
┌─────────────────┐
│ Service Logic   │
└────────┬────────┘
         │
         ├─ ✅ Success → 200/201
         ├─ ❌ Validation → 400
         ├─ ❌ Unauthorized → 401
         ├─ ❌ Not Found → 404
         └─ ❌ Server Error → 500

All errors return:
{
  success: false,
  error: "Human-readable message",
  code: "MACHINE_READABLE_CODE"
}
```

---

These diagrams show the complete flow of the authentication system from multiple perspectives. Reference them when debugging or explaining the system architecture.
