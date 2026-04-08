# Lurk Backend

Node.js + TypeScript authentication backend for the Lurk game.

## 🚀 Quick Start

**Want to test immediately?** See [QUICKSTART.md](QUICKSTART.md) for 5-minute setup.

**Complete testing guide:** See [TESTING.md](TESTING.md) for 26-step comprehensive testing.

## Features

- JWT access/refresh token authentication
- PostgreSQL database with Prisma ORM
- Secure password hashing with bcrypt
- Rate limiting and CORS protection
- Token rotation on refresh
- Multi-device session tracking

## Prerequisites

- Node.js 18+
- PostgreSQL 14+ (or use Docker)
- npm or yarn

## Quick Start

### 1. Install Dependencies

```bash
cd lurk-backend
npm install
```

### 2. Configure Environment

```bash
# Copy the example env file
cp .env.example .env

# Edit .env with your settings:
# - DATABASE_URL: Your PostgreSQL connection string
# - JWT_ACCESS_SECRET: Random secret for access tokens
# - JWT_REFRESH_SECRET: Random secret for refresh tokens
```

Generate secure secrets:
```bash
node -e "console.log(require('crypto').randomBytes(32).toString('hex'))"
```

### 3. Setup Database

**Option A: Local PostgreSQL**

```bash
# Create database
createdb lurk_db

# Update DATABASE_URL in .env:
DATABASE_URL="postgresql://postgres:yourpassword@localhost:5432/lurk_db?schema=public"
```

**Option B: Docker PostgreSQL**

```bash
docker run -d \
  --name lurk-postgres \
  -e POSTGRES_DB=lurk_db \
  -e POSTGRES_USER=postgres \
  -e POSTGRES_PASSWORD=postgres \
  -p 5432:5432 \
  postgres:15
```

### 4. Run Migrations

```bash
# Generate Prisma client
npm run db:generate

# Push schema to database
npm run db:push

# Or run migrations (creates migration files)
npm run db:migrate
```

### 5. Start Server

```bash
# Development (hot reload)
npm run dev

# Production
npm run build
npm start
```

Server runs on `http://localhost:3000`

## API Endpoints

### Health Check
```bash
curl http://localhost:3000/health
```

### Register
```bash
curl -X POST http://localhost:3000/api/auth/register \
  -H "Content-Type: application/json" \
  -d '{
    "username": "player1",
    "password": "secret123",
    "email": "player1@example.com"
  }'
```

**Response:**
```json
{
  "success": true,
  "user": {
    "id": "uuid",
    "username": "player1",
    "email": "player1@example.com",
    "displayName": "player1",
    "role": "PLAYER",
    "createdAt": "2026-02-08T...",
    "lastLoginAt": "2026-02-08T..."
  },
  "accessToken": "eyJ...",
  "refreshToken": "eyJ...",
  "expiresAt": "2026-02-08T..."
}
```

### Login
```bash
curl -X POST http://localhost:3000/api/auth/login \
  -H "Content-Type: application/json" \
  -d '{
    "username": "player1",
    "password": "secret123"
  }'
```

### Refresh Token
```bash
curl -X POST http://localhost:3000/api/auth/refresh \
  -H "Content-Type: application/json" \
  -d '{
    "refreshToken": "eyJ..."
  }'
```

### Get Current User (Protected)
```bash
curl http://localhost:3000/api/auth/me \
  -H "Authorization: Bearer YOUR_ACCESS_TOKEN"
```

### Get Session Status (Protected)
```bash
curl http://localhost:3000/api/auth/session \
  -H "Authorization: Bearer YOUR_ACCESS_TOKEN"
```

### Logout (Protected)
```bash
curl -X POST http://localhost:3000/api/auth/logout \
  -H "Authorization: Bearer YOUR_ACCESS_TOKEN" \
  -H "Content-Type: application/json" \
  -d '{
    "refreshToken": "eyJ..."
  }'
```

Logout from all devices:
```bash
curl -X POST http://localhost:3000/api/auth/logout \
  -H "Authorization: Bearer YOUR_ACCESS_TOKEN" \
  -H "Content-Type: application/json" \
  -d '{
    "allDevices": true
  }'
```

## Error Responses

All errors follow this format:
```json
{
  "success": false,
  "error": "Error message",
  "code": "ERROR_CODE"
}
```

Common error codes:
- `INVALID_TOKEN` - Access token is invalid or expired
- `NO_AUTH_HEADER` - Authorization header missing
- `RATE_LIMIT_EXCEEDED` - Too many requests
- `VALIDATION_FAILED` - Request body validation failed

## Database Inspection

```bash
# Open Prisma Studio (GUI)
npm run db:studio
```

## Project Structure

```
lurk-backend/
├── prisma/
│   └── schema.prisma      # Database schema
├── src/
│   ├── config/
│   │   ├── index.ts       # Environment config
│   │   └── database.ts    # Prisma client
│   ├── middleware/
│   │   ├── auth.middleware.ts
│   │   └── validate.middleware.ts
│   ├── routes/
│   │   └── auth.routes.ts
│   ├── services/
│   │   └── auth.service.ts
│   ├── utils/
│   │   ├── jwt.ts
│   │   └── password.ts
│   ├── validators/
│   │   └── auth.validator.ts
│   └── server.ts          # Entry point
├── package.json
├── tsconfig.json
└── .env.example
```

## Unity Integration

The backend is designed to work with `AuthService.cs` in Unity:

1. Set the backend URL in Unity:
   - Select the AuthService GameObject or let it auto-create
   - Set `Base Url` to `http://localhost:3000/api` (development)
   - For production, use your deployed server URL

2. The Unity client handles:
   - Automatic token refresh before expiry
   - Retry on 401 with token refresh
   - Offline fallback mode

## Production Deployment

1. Set `NODE_ENV=production`
2. Use strong, unique JWT secrets
3. Configure proper CORS origins
4. Use HTTPS
5. Consider Redis for session caching (future)

## Testing

### Automated API Tests
```bash
./test-api.sh
```

Runs 12 automated tests covering all auth endpoints.

### Manual Testing
See [TESTING.md](TESTING.md) for:
- Step-by-step backend testing (Steps 1-10)
- Unity integration testing (Steps 11-22)
- Advanced scenarios (Steps 23-26)
- Troubleshooting guide

### Quick Verification
```bash
# Health check
curl http://localhost:3000/health

# Register and login
curl -X POST http://localhost:3000/api/auth/register \
  -H "Content-Type: application/json" \
  -d '{"username":"test","password":"secret123"}'
```

## Future: Multiplayer Support

The schema includes tables for:
- `GameSession` - Lobby and match tracking
- `SessionPlayer` - Player participation in sessions

These are ready for implementing matchmaking when you add multiplayer.
