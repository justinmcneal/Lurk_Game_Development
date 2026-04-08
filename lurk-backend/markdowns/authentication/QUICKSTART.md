# 🚀 Quick Start Guide

Get the authentication system up and running in **5 minutes**.

---

## Prerequisites

- Node.js 18+
- Docker Desktop (easiest) OR PostgreSQL 15+
- Unity 2022.3+

---

## Backend: 3 Steps

### 1. Start Database
```bash
docker run -d --name lurk-postgres \
  -e POSTGRES_DB=lurk_db -e POSTGRES_USER=postgres -e POSTGRES_PASSWORD=postgres \
  -p 5432:5432 postgres:15
```

### 2. Setup Backend
```bash
cd lurk-backend
npm install
npm run db:generate
npm run db:push
```

### 3. Start Server
```bash
npm run dev
```

✅ **Verify:** Open http://localhost:3000/health

---

## Test Backend: 1 Command

```bash
./test-api.sh
```

Expected output:
```
✓ PASS: User registered successfully
✓ PASS: Login successful
✓ PASS: Retrieved current user
...
Passed: 12
Failed: 0
```

---

## Unity: 2 Steps

### 1. Open Project
- Open Unity Hub
- Open `Lurk-V2` project
- Open `LoginScene`

### 2. Test Login
- Press Play (▶️)
- Click "Go to Sign Up"
- Fill in:
  - Username: `testplayer`
  - Password: `password123`
- Click "Sign Up"

✅ **Success:** Scene changes to StartScene

---

## Full Testing

See [TESTING.md](TESTING.md) for complete 26-step testing guide.

---

## Common Issues

### "Cannot connect to database"
```bash
docker ps | grep postgres
# If not running:
docker start lurk-postgres
```

### "Port 3000 in use"
```bash
lsof -i :3000  # Find what's using it
# Then kill it or change PORT in .env
```

### Unity "Cannot connect to server"
1. Check backend is running: `curl http://localhost:3000/health`
2. Check AuthService Base URL is `http://localhost:3000/api`

---

## Next Steps

✅ All working? Now you can:

1. **Create more users** - Test multiplayer-ready system
2. **Deploy backend** - Railway, Heroku, or DigitalOcean
3. **Update Unity URL** - Point to your production server
4. **Add features** - Settings sync, leaderboards, sessions

---

## Quick Commands

```bash
# Reset everything
docker stop lurk-postgres
docker rm lurk-postgres
rm -rf lurk-backend/node_modules

# View database
cd lurk-backend && npm run db:studio

# Check logs
docker logs lurk-postgres  # DB logs
# Backend logs appear in terminal where you ran npm run dev

# Clear Unity auth
# In Unity: Tools → Clear All PlayerPrefs
```

---

**Need help?** Check [TESTING.md](TESTING.md) for detailed troubleshooting.
