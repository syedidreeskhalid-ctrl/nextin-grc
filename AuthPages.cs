namespace NextinGrc;

/// <summary>Sign-in and sign-up pages. They call the /api/auth endpoints with fetch.</summary>
public static class AuthPages
{
    public const string Login = """
        <!doctype html><html><head><meta charset="utf-8"><title>Log in</title>
        """ + VerifyPage.Style + """
        </head><body><div class="card">
          <h1>Log in</h1>
          <div id="step1">
            <input id="username" placeholder="Username" autocomplete="username">
            <input id="password" type="password" placeholder="Password" autocomplete="current-password">
            <button id="go1">Continue</button>
          </div>
          <div id="step2" style="display:none">
            <p>We emailed a 6-digit code to your address.</p>
            <input id="otp" placeholder="6-digit code" maxlength="6" inputmode="numeric" autocomplete="one-time-code">
            <button id="go2">Log in</button>
            <button id="resend" style="background:#475569">Send a new code</button>
          </div>
          <p id="msg"></p>
          <p><a href="/signup">New here? Create a login</a> &middot; <a href="/verify">Verify my email</a></p>
        </div>
        <script>
          const msg = document.getElementById('msg');
          let pending = null;   // {username, password} while the code is awaited
          function say(text, ok) { msg.className = ok ? 'ok' : 'bad'; msg.textContent = text; }
          async function post(path, body) {
            const r = await fetch(path, {method: 'POST', headers: {'Content-Type': 'application/json'},
                                         body: JSON.stringify(body)});
            const j = await r.json().catch(() => ({}));
            return {ok: r.ok, status: r.status, data: j};
          }
          async function sendCode() {
            const res = await post('/api/auth/login', pending);
            if (res.ok) { say(res.data.message, true); return true; }
            say(res.data.error || 'Log in failed', false);
            return false;
          }
          document.getElementById('go1').onclick = async () => {
            pending = {username: document.getElementById('username').value.trim(),
                       password: document.getElementById('password').value};
            if (await sendCode()) {
              document.getElementById('step1').style.display = 'none';
              document.getElementById('step2').style.display = '';
            }
          };
          document.getElementById('go2').onclick = async () => {
            const res = await post('/api/auth/login/verify',
                                   {username: pending.username, otp: document.getElementById('otp').value.trim()});
            if (res.ok) window.location.href = '/';
            else say(res.data.error || 'Log in failed', false);
          };
          document.getElementById('resend').onclick = () => sendCode();
        </script></body></html>
        """;

    public const string Signup = """
        <!doctype html><html><head><meta charset="utf-8"><title>Create login</title>
        """ + VerifyPage.Style + """
        </head><body><div class="card">
          <h1>Create your login</h1>
          <p>Your SAP user must already exist. Enter its user ID, then choose a username and password.</p>
          <input id="userId" placeholder="SAP user ID (e.g. USR_013)">
          <input id="username" placeholder="Username (3-32 letters, digits, . _ -)" autocomplete="username">
          <input id="password" type="password" placeholder="Password (at least 8 characters)" autocomplete="new-password">
          <button id="go">Create login</button>
          <p id="msg"></p>
          <p>Then verify your email with the code or link we send, and <a href="/login">log in</a>.</p>
        </div>
        <script>
          const msg = document.getElementById('msg');
          document.getElementById('go').onclick = async () => {
            const body = {userId: document.getElementById('userId').value.trim(),
                          username: document.getElementById('username').value.trim(),
                          password: document.getElementById('password').value};
            const r = await fetch('/api/auth/signup', {method: 'POST',
                                  headers: {'Content-Type': 'application/json'}, body: JSON.stringify(body)});
            const j = await r.json().catch(() => ({}));
            msg.className = r.ok ? 'ok' : 'bad';
            msg.textContent = r.ok ? j.message : (j.error || 'Sign-up failed');
          };
        </script></body></html>
        """;
}
