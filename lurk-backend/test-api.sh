#!/bin/bash

# Lurk Backend API Test Script
# Tests all authentication endpoints automatically

set -e  # Exit on error

echo "======================================"
echo "   Lurk Backend Authentication Test"
echo "======================================"
echo ""

# Configuration
BASE_URL="http://localhost:3000"
API_URL="$BASE_URL/api"

# Colors
GREEN='\033[0;32m'
RED='\033[0;31m'
YELLOW='\033[1;33m'
NC='\033[0m' # No Color

# Test results
PASSED=0
FAILED=0

# Helper functions
print_test() {
    echo ""
    echo "→ Test: $1"
}

print_success() {
    echo -e "${GREEN}✓ PASS${NC}: $1"
    ((PASSED++))
}

print_fail() {
    echo -e "${RED}✗ FAIL${NC}: $1"
    ((FAILED++))
}

print_info() {
    echo -e "${YELLOW}ℹ INFO${NC}: $1"
}

# Check if server is running
print_test "Server Health Check"
if curl -s "$BASE_URL/health" > /dev/null; then
    print_success "Server is running"
else
    print_fail "Server is not running. Start it with: npm run dev"
    exit 1
fi

# Generate random test user
TIMESTAMP=$(date +%s)
USERNAME="testuser_$TIMESTAMP"
PASSWORD="password123"
EMAIL="test_$TIMESTAMP@example.com"

# Test 1: Register
print_test "POST /auth/register"
REGISTER_RESPONSE=$(curl -s -X POST "$API_URL/auth/register" \
  -H "Content-Type: application/json" \
  -d "{\"username\":\"$USERNAME\",\"password\":\"$PASSWORD\",\"email\":\"$EMAIL\"}")

if echo "$REGISTER_RESPONSE" | grep -q '"success":true'; then
    print_success "User registered successfully"
    ACCESS_TOKEN=$(echo "$REGISTER_RESPONSE" | grep -o '"accessToken":"[^"]*' | sed 's/"accessToken":"//')
    REFRESH_TOKEN=$(echo "$REGISTER_RESPONSE" | grep -o '"refreshToken":"[^"]*' | sed 's/"refreshToken":"//')
    USER_ID=$(echo "$REGISTER_RESPONSE" | grep -o '"id":"[^"]*' | sed 's/"id":"//' | head -1)
    print_info "User ID: ${USER_ID:0:8}..."
else
    print_fail "Registration failed"
    echo "$REGISTER_RESPONSE"
    exit 1
fi

# Test 2: Duplicate registration (should fail)
print_test "POST /auth/register (duplicate - should fail)"
DUP_RESPONSE=$(curl -s -X POST "$API_URL/auth/register" \
  -H "Content-Type: application/json" \
  -d "{\"username\":\"$USERNAME\",\"password\":\"$PASSWORD\"}")

if echo "$DUP_RESPONSE" | grep -q '"success":false'; then
    print_success "Duplicate registration correctly rejected"
else
    print_fail "Duplicate registration should have failed"
fi

# Test 3: Login
print_test "POST /auth/login"
LOGIN_RESPONSE=$(curl -s -X POST "$API_URL/auth/login" \
  -H "Content-Type: application/json" \
  -d "{\"username\":\"$USERNAME\",\"password\":\"$PASSWORD\"}")

if echo "$LOGIN_RESPONSE" | grep -q '"success":true'; then
    print_success "Login successful"
    ACCESS_TOKEN=$(echo "$LOGIN_RESPONSE" | grep -o '"accessToken":"[^"]*' | sed 's/"accessToken":"//')
    REFRESH_TOKEN=$(echo "$LOGIN_RESPONSE" | grep -o '"refreshToken":"[^"]*' | sed 's/"refreshToken":"//')
else
    print_fail "Login failed"
    echo "$LOGIN_RESPONSE"
fi

# Test 4: Login with wrong password (should fail)
print_test "POST /auth/login (wrong password - should fail)"
WRONG_PASS_RESPONSE=$(curl -s -X POST "$API_URL/auth/login" \
  -H "Content-Type: application/json" \
  -d "{\"username\":\"$USERNAME\",\"password\":\"wrongpassword\"}")

if echo "$WRONG_PASS_RESPONSE" | grep -q '"success":false'; then
    print_success "Wrong password correctly rejected"
else
    print_fail "Wrong password should have failed"
fi

# Test 5: Get current user (protected)
print_test "GET /auth/me"
ME_RESPONSE=$(curl -s "$API_URL/auth/me" \
  -H "Authorization: Bearer $ACCESS_TOKEN")

if echo "$ME_RESPONSE" | grep -q '"success":true'; then
    print_success "Retrieved current user"
    FETCHED_USERNAME=$(echo "$ME_RESPONSE" | grep -o '"username":"[^"]*' | sed 's/"username":"//')
    print_info "Username: $FETCHED_USERNAME"
else
    print_fail "Failed to get current user"
    echo "$ME_RESPONSE"
fi

# Test 6: Get current user without token (should fail)
print_test "GET /auth/me (no token - should fail)"
NO_TOKEN_RESPONSE=$(curl -s "$API_URL/auth/me")

if echo "$NO_TOKEN_RESPONSE" | grep -q '"code":"NO_AUTH_HEADER"'; then
    print_success "Missing token correctly rejected"
else
    print_fail "Request without token should have failed"
fi

# Test 7: Get session
print_test "GET /auth/session"
SESSION_RESPONSE=$(curl -s "$API_URL/auth/session" \
  -H "Authorization: Bearer $ACCESS_TOKEN")

if echo "$SESSION_RESPONSE" | grep -q '"isAuthenticated":true'; then
    print_success "Session status retrieved"
else
    print_fail "Failed to get session"
    echo "$SESSION_RESPONSE"
fi

# Test 8: Refresh token
print_test "POST /auth/refresh"
REFRESH_RESPONSE=$(curl -s -X POST "$API_URL/auth/refresh" \
  -H "Content-Type: application/json" \
  -d "{\"refreshToken\":\"$REFRESH_TOKEN\"}")

if echo "$REFRESH_RESPONSE" | grep -q '"success":true'; then
    print_success "Token refreshed"
    NEW_ACCESS_TOKEN=$(echo "$REFRESH_RESPONSE" | grep -o '"accessToken":"[^"]*' | sed 's/"accessToken":"//')
    NEW_REFRESH_TOKEN=$(echo "$REFRESH_RESPONSE" | grep -o '"refreshToken":"[^"]*' | sed 's/"refreshToken":"//')
    print_info "New tokens issued (rotation working)"
else
    print_fail "Token refresh failed"
    echo "$REFRESH_RESPONSE"
fi

# Test 9: Use old refresh token (should fail)
print_test "POST /auth/refresh (old token - should fail)"
OLD_TOKEN_RESPONSE=$(curl -s -X POST "$API_URL/auth/refresh" \
  -H "Content-Type: application/json" \
  -d "{\"refreshToken\":\"$REFRESH_TOKEN\"}")

if echo "$OLD_TOKEN_RESPONSE" | grep -q '"success":false'; then
    print_success "Old refresh token correctly revoked"
else
    print_fail "Old refresh token should have been revoked"
fi

# Test 10: Logout
print_test "POST /auth/logout"
LOGOUT_RESPONSE=$(curl -s -X POST "$API_URL/auth/logout" \
  -H "Authorization: Bearer $NEW_ACCESS_TOKEN" \
  -H "Content-Type: application/json" \
  -d "{\"refreshToken\":\"$NEW_REFRESH_TOKEN\"}")

if echo "$LOGOUT_RESPONSE" | grep -q '"success":true'; then
    print_success "Logout successful"
else
    print_fail "Logout failed"
    echo "$LOGOUT_RESPONSE"
fi

# Test 11: Use revoked token (should fail)
print_test "POST /auth/refresh (revoked token - should fail)"
REVOKED_TOKEN_RESPONSE=$(curl -s -X POST "$API_URL/auth/refresh" \
  -H "Content-Type: application/json" \
  -d "{\"refreshToken\":\"$NEW_REFRESH_TOKEN\"}")

if echo "$REVOKED_TOKEN_RESPONSE" | grep -q '"success":false'; then
    print_success "Revoked token correctly rejected"
else
    print_fail "Revoked token should have failed"
fi

# Test 12: Validation test (short username)
print_test "POST /auth/register (validation - should fail)"
VALIDATION_RESPONSE=$(curl -s -X POST "$API_URL/auth/register" \
  -H "Content-Type: application/json" \
  -d '{"username":"ab","password":"password123"}')

if echo "$VALIDATION_RESPONSE" | grep -q '"error":"Validation failed"'; then
    print_success "Validation working (short username rejected)"
else
    print_fail "Validation should have rejected short username"
fi

# Summary
echo ""
echo "======================================"
echo "           Test Summary"
echo "======================================"
echo -e "Passed: ${GREEN}$PASSED${NC}"
echo -e "Failed: ${RED}$FAILED${NC}"
echo ""

if [ $FAILED -eq 0 ]; then
    echo -e "${GREEN}✓ All tests passed!${NC}"
    exit 0
else
    echo -e "${RED}✗ Some tests failed!${NC}"
    exit 1
fi
