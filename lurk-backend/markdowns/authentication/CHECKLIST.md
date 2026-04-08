# Testing Checklist

Quick reference checklist for testing the authentication system.

---

## Pre-Test Setup

- [ ] Node.js 18+ installed
- [ ] Docker Desktop installed OR PostgreSQL 15+ running
- [ ] Unity 2022.3+ installed
- [ ] Terminal/Command Prompt ready
- [ ] Backend code downloaded

---

## Backend Tests (15 min)

### Setup
- [ ] PostgreSQL running on port 5432
- [ ] Environment file configured (`.env`)
- [ ] Dependencies installed (`npm install`)
- [ ] Database schema pushed (`npm run db:push`)
- [ ] Server started (`npm run dev`)
- [ ] Health check passes (http://localhost:3000/health)

### Automated Tests
- [ ] Run `./test-api.sh`
- [ ] All 12 tests pass
- [ ] No errors in terminal

### Manual API Tests
- [ ] Can register new user
- [ ] Duplicate registration fails
- [ ] Can login with correct credentials
- [ ] Login fails with wrong password
- [ ] Can access `/auth/me` with token
- [ ] `/auth/me` fails without token
- [ ] Can check session status
- [ ] Can refresh access token
- [ ] Old refresh token is revoked
- [ ] Can logout
- [ ] Revoked token cannot refresh

---

## Unity Tests (15 min)

### Setup
- [ ] LoginScene opens
- [ ] AuthService configured (base URL: `http://localhost:3000/api`)
- [ ] Backend server still running

### Registration Flow
- [ ] Can register new account from Unity
- [ ] Loading indicator appears
- [ ] Scene transitions to StartScene
- [ ] Console shows login success
- [ ] Backend terminal shows POST request

### Session Persistence
- [ ] Stop Play Mode
- [ ] Enter Play Mode again
- [ ] LoginScene skips to StartScene automatically
- [ ] Console shows "Session restored"

### Login Flow
- [ ] Can logout from game
- [ ] LoginScene appears
- [ ] Can login with existing account
- [ ] Invalid credentials show error
- [ ] Error disappears after 3 seconds

### Token Management
- [ ] Token auto-refreshes (wait or test with shortened expiry)
- [ ] Console shows "Token refreshed successfully"
- [ ] Backend shows POST /auth/refresh request

### Offline Fallback
- [ ] Stop backend server
- [ ] Try to register in Unity
- [ ] Offline mode message appears
- [ ] Can use local authentication
- [ ] Game loads with offline account

---

## Integration Tests (10 min)

### Database Verification
- [ ] Open Prisma Studio (`npm run db:studio`)
- [ ] User table shows registered users
- [ ] RefreshToken table shows active tokens
- [ ] Revoked tokens have `isRevoked = true`

### Multi-Device Simulation
- [ ] Login creates refresh token with deviceId
- [ ] Multiple logins create multiple tokens
- [ ] Logout all devices revokes all tokens

### Security Tests
- [ ] Rate limiting works (spam requests)
- [ ] Invalid tokens are rejected
- [ ] Expired tokens cannot be used
- [ ] CORS headers present

---

## Performance Benchmarks

Expected response times:

- [ ] `/auth/register` < 300ms
- [ ] `/auth/login` < 300ms
- [ ] `/auth/refresh` < 60ms
- [ ] `/auth/me` < 40ms
- [ ] `/auth/logout` < 50ms

---

## Common Issues Resolved

If tests fail, check:

- [ ] PostgreSQL is running (`docker ps`)
- [ ] Port 3000 is not in use (`lsof -i :3000`)
- [ ] `.env` file exists and has correct values
- [ ] Database migrations applied (`npm run db:push`)
- [ ] Unity base URL matches backend URL
- [ ] Firewall not blocking connections

---

## Test Data Cleanup

After testing:

- [ ] Stop backend server (Ctrl+C)
- [ ] Stop PostgreSQL container (`docker stop lurk-postgres`)
- [ ] (Optional) Remove test data:
  ```bash
  npm run db:push -- --force-reset
  ```
- [ ] Clear Unity PlayerPrefs (Tools → Clear All PlayerPrefs)

---

## Production Readiness

Before deploying:

- [ ] Change JWT secrets to random values
- [ ] Set `NODE_ENV=production`
- [ ] Configure proper CORS origins
- [ ] Set up HTTPS/SSL
- [ ] Test with production database
- [ ] Update Unity base URL to production
- [ ] Test token refresh in production
- [ ] Verify rate limiting in production
- [ ] Set up monitoring/logging
- [ ] Create backup strategy

---

## Score

**Backend Setup:** _____ / 6
**Automated Tests:** _____ / 3
**Manual API Tests:** _____ / 11
**Unity Setup:** _____ / 3
**Unity Registration:** _____ / 5
**Unity Login:** _____ / 4
**Token Management:** _____ / 2
**Offline Fallback:** _____ / 3
**Integration Tests:** _____ / 4
**Security Tests:** _____ / 4
**Performance:** _____ / 5

**Total:** _____ / 50

**Pass Rate:** ≥ 45/50 (90%)

---

**✓ All checks passed?** Your authentication system is ready for production!
