// k6 load test script for AuthLab
import http from "k6/http";
import { check, group, sleep } from "k6";
import { Counter, Rate, Trend } from "k6/metrics";
import { randomString } from "https://jslib.k6.io/k6-utils/1.4.0/index.js";

// ---------------------------------------------------------------------------
// Base URL — override with K6_BASE_URL env var when running against staging
// ---------------------------------------------------------------------------
const BASE_URL = __ENV.K6_BASE_URL || "http://localhost:5185";

// ---------------------------------------------------------------------------
// Custom metrics
// ---------------------------------------------------------------------------
const registrationErrors = new Counter("registration_errors");
const loginErrors = new Counter("login_errors");
const verifyErrors = new Counter("verify_errors");
const rateLimitHits = new Counter("rate_limit_hits");
const authFlowDuration = new Trend("auth_flow_duration_ms", true);
const endpointErrorRate = new Rate("endpoint_error_rate");

// ---------------------------------------------------------------------------
// Load stages  (ramp up → sustain → ramp down)
// ---------------------------------------------------------------------------
export const options = {
  stages: [
    { duration: "30s", target: 5 },   // warm-up
    { duration: "1m", target: 20 },   // ramp up
    { duration: "2m", target: 20 },   // sustain peak
    { duration: "30s", target: 50 },  // spike
    { duration: "30s", target: 20 },  // settle
    { duration: "30s", target: 0 },   // ramp down
  ],
  thresholds: {
    // ≥ 95 % of all requests must succeed
    http_req_failed: ["rate<0.05"],
    // p95 response time under 500 ms
    http_req_duration: ["p(95)<500"],
    // keep error rate below 5 %
    endpoint_error_rate: ["rate<0.05"],
    // registration p95 < 800 ms (heavier — hashes password, sends email)
    "http_req_duration{scenario:registration}": ["p(95)<800"],
    // login p95 < 400 ms
    "http_req_duration{scenario:login}": ["p(95)<400"],
    // profile (authed GET) p95 < 200 ms
    "http_req_duration{scenario:profile}": ["p(95)<200"],
  },
};

// ---------------------------------------------------------------------------
// Helpers
// ---------------------------------------------------------------------------
const JSON_HEADERS = { "Content-Type": "application/json" };

function post(path, body, tags = {}) {
  return http.post(`${BASE_URL}${path}`, JSON.stringify(body), {
    headers: JSON_HEADERS,
    tags,
  });
}

function get(path, headers = {}, tags = {}) {
  return http.get(`${BASE_URL}${path}`, { headers, tags });
}

function randomEmail() {
  return `loadtest_${randomString(10)}@example.com`;
}

function isSuccess(res) {
  return res.status >= 200 && res.status < 300;
}

// ---------------------------------------------------------------------------
// Scenario: Registration
// POST /auth/register
// ---------------------------------------------------------------------------
function scenarioRegister() {
  const email = randomEmail();
  const password = "LoadTest@1234";

  const res = post(
    "/auth/register",
    {
      email,
      firstName: "LoadTester",
      password,
      confirmPassword: password,
    },
    { scenario: "registration" }
  );

  const ok = check(res, {
    "register: status 200": (r) => r.status === 200,
    "register: has otpId": (r) => {
      try {
        return JSON.parse(r.body)?.data?.otpId !== undefined;
      } catch {
        return false;
      }
    },
  });

  if (!ok) {
    registrationErrors.add(1);
    endpointErrorRate.add(1);
  } else {
    endpointErrorRate.add(0);
  }

  return { email, password, res };
}

// ---------------------------------------------------------------------------
// Scenario: Login (rate-limited — token bucket, 5 req/IP, refill 1/min)
// POST /auth/login
// ---------------------------------------------------------------------------
function scenarioLogin(email, password) {
  const res = post(
    "/auth/login",
    { email, password },
    { scenario: "login" }
  );

  if (res.status === 429) {
    rateLimitHits.add(1);
    // back off before retrying
    sleep(1);
  }

  const ok = check(res, {
    "login: status 204 (success) or 400 (unverified) or 429 (rate-limited)": (r) =>
      [204, 400, 429].includes(r.status),
  });

  if (!ok) {
    loginErrors.add(1);
    endpointErrorRate.add(1);
  } else {
    endpointErrorRate.add(0);
  }

  // Extract cookies for subsequent authed requests
  const cookies = res.cookies;
  return {
    res,
    accessToken: cookies?.access_token?.[0]?.value ?? null,
    refreshToken: cookies?.refresh_token?.[0]?.value ?? null,
  };
}

// ---------------------------------------------------------------------------
// Scenario: OTP Verify (email confirmation)
// POST /auth/verify
// ---------------------------------------------------------------------------
function scenarioVerify(otpId, otpValue) {
  const res = post(
    "/auth/verify",
    { otpId, otpValue },
    { scenario: "verify" }
  );

  const ok = check(res, {
    "verify: status 200 or 400": (r) => [200, 400].includes(r.status),
  });

  if (!ok) {
    verifyErrors.add(1);
    endpointErrorRate.add(1);
  } else {
    endpointErrorRate.add(0);
  }

  return res;
}

// ---------------------------------------------------------------------------
// Scenario: Forgot Password
// POST /auth/forgot-password
// ---------------------------------------------------------------------------
function scenarioForgotPassword(email) {
  const res = post(
    "/auth/forgot-password",
    { email },
    { scenario: "forgot_password" }
  );

  check(res, {
    "forgot-password: status 200 or 404": (r) => [200, 404].includes(r.status),
  });

  endpointErrorRate.add(isSuccess(res) || res.status === 404 ? 0 : 1);
  return res;
}

// ---------------------------------------------------------------------------
// Scenario: Resend OTP
// POST /auth/resend-otp
// ---------------------------------------------------------------------------
function scenarioResendOtp(email) {
  const res = post(
    "/auth/resend-otp",
    { email },
    { scenario: "resend_otp" }
  );

  check(res, {
    "resend-otp: not 5xx": (r) => r.status < 500,
  });

  endpointErrorRate.add(res.status >= 500 ? 1 : 0);
  return res;
}

// ---------------------------------------------------------------------------
// Scenario: Profile (requires valid Bearer token via cookie)
// GET /auth/profile
// ---------------------------------------------------------------------------
function scenarioProfile(accessToken) {
  let headers = {};
  if (accessToken) {
    headers["Authorization"] = `Bearer ${accessToken}`;
  }

  const res = get("/auth/profile", headers, { scenario: "profile" });

  check(res, {
    "profile: 200 when authed": (r) =>
      accessToken ? r.status === 200 : r.status === 401,
  });

  endpointErrorRate.add(
    accessToken && res.status !== 200 ? 1 : !accessToken && res.status === 401 ? 0 : 0
  );
  return res;
}

// ---------------------------------------------------------------------------
// Scenario: Bad request / validation smoke (should never cause 5xx)
// ---------------------------------------------------------------------------
function scenarioBadRequests() {
  const cases = [
    // empty body
    { path: "/auth/register", body: {} },
    // invalid email
    { path: "/auth/login", body: { email: "not-an-email", password: "x" } },
    // missing fields
    { path: "/auth/forgot-password", body: {} },
    // weak password
    {
      path: "/auth/register",
      body: { email: randomEmail(), firstName: "T", password: "weak", confirmPassword: "weak" },
    },
  ];

  for (const c of cases) {
    const res = post(c.path, c.body, { scenario: "bad_request" });
    check(res, {
      "bad request: no 5xx": (r) => r.status < 500,
    });
    endpointErrorRate.add(res.status >= 500 ? 1 : 0);
  }
}

// ---------------------------------------------------------------------------
// Default function — executed by each VU on every iteration
// ---------------------------------------------------------------------------
export default function () {
  // Distribute VUs across scenarios using __VU (virtual user id)
  const scenario = __VU % 6;

  switch (scenario) {
    // ── 1/6 VUs: Full happy-path registration flow ──────────────────────────
    case 0: {
      const start = Date.now();
      group("auth_flow: register → login", () => {
        const { email, password } = scenarioRegister();
        sleep(0.5);
        // Login will return 400 "Email not confirmed" — expected behaviour
        scenarioLogin(email, password);
      });
      authFlowDuration.add(Date.now() - start);
      break;
    }

    // ── 2/6 VUs: Login attempts (existing seed accounts or expect 400) ───────
    case 1:
      group("login attempts", () => {
        // Use a fixed seed account if set via env, otherwise expect 400
        const email = __ENV.SEED_EMAIL || "seed@example.com";
        const password = __ENV.SEED_PASSWORD || "SeedPassword@1";
        scenarioLogin(email, password);
      });
      break;

    // ── 3/6 VUs: Forgot password flow ────────────────────────────────────────
    case 2:
      group("forgot password flow", () => {
        scenarioForgotPassword(randomEmail());
      });
      break;

    // ── 4/6 VUs: OTP verification with bogus data (expect 400, not 5xx) ─────
    case 3:
      group("otp verify (invalid data)", () => {
        scenarioVerify("00000000-0000-0000-0000-000000000000", "000000");
      });
      break;

    // ── 5/6 VUs: Profile access — unauthenticated (expect 401) ──────────────
    case 4:
      group("profile (unauthenticated)", () => {
        scenarioProfile(null);
      });
      break;

    // ── 6/6 VUs: Validation / bad-request smoke ───────────────────────────────
    case 5:
      group("bad requests smoke", () => {
        scenarioBadRequests();
      });
      break;
  }

  // Simulate realistic think-time between requests
  sleep(Math.random() * 2 + 0.5); // 0.5 – 2.5 s
}

// ---------------------------------------------------------------------------
// setup / teardown hooks
// ---------------------------------------------------------------------------
export function setup() {
  console.log(`🚀  AuthLab load test starting — target: ${BASE_URL}`);

  // Quick smoke test to make sure the server is up before sending real load
  const res = http.get(`${BASE_URL}/auth/profile`);
  if (res.status === 0) {
    throw new Error(
      `❌  Server at ${BASE_URL} is unreachable. Is the API running?`
    );
  }
  console.log(`✅  Server reachable (status ${res.status}). Beginning load.`);
}

export function teardown() {
  console.log("🏁  Load test complete. Check the summary above for results.");
}
