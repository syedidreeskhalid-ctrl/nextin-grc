using System.Net;

namespace NextinGrc;

/// <summary>Small HTML pages for the verification link and the OTP form.</summary>
public static class VerifyPage
{
    internal const string Style = """
        <style>
          body{font-family:system-ui,Segoe UI,sans-serif;background:#0f172a;color:#e2e8f0;
               display:flex;min-height:100vh;align-items:center;justify-content:center;margin:0}
          .card{background:#1e293b;padding:2rem 2.5rem;border-radius:12px;max-width:420px;width:90%}
          h1{margin-top:0;font-size:1.4rem}
          input,button{width:100%;padding:.7rem;margin:.4rem 0;border-radius:8px;border:1px solid #475569;
                       background:#0f172a;color:#e2e8f0;font-size:1rem;box-sizing:border-box}
          button{background:#2563eb;border:0;cursor:pointer}
          .ok{color:#4ade80}.bad{color:#f87171}
        </style>
        """;

    public static string Message(string title, string text, bool ok) =>
        $"<!doctype html><html><head><meta charset=\"utf-8\"><title>{WebUtility.HtmlEncode(title)}</title>{Style}</head>" +
        $"<body><div class=\"card\"><h1 class=\"{(ok ? "ok" : "bad")}\">{WebUtility.HtmlEncode(title)}</h1>" +
        $"<p>{WebUtility.HtmlEncode(text)}</p></div></body></html>";

    public const string Form = """
        <!doctype html><html><head><meta charset="utf-8"><title>Verify email</title>
        """ + Style + """
        </head><body><div class="card">
          <h1>Verify your email</h1>
          <input id="uid" placeholder="User ID (e.g. USR_013)">
          <input id="otp" placeholder="6-digit code" maxlength="6" inputmode="numeric">
          <button id="go">Verify</button>
          <button id="resend" style="background:#475569">Send a new code</button>
          <p id="msg"></p>
        </div>
        <script>
          const msg = document.getElementById('msg');
          async function call(path, body) {
            const uid = encodeURIComponent(document.getElementById('uid').value.trim());
            const r = await fetch('/api/users/' + uid + path, {
              method: 'POST', headers: {'Content-Type': 'application/json'},
              body: body ? JSON.stringify(body) : undefined });
            const j = await r.json();
            msg.className = r.ok ? 'ok' : 'bad';
            msg.textContent = r.ok ? (j.message || 'Done') : (j.error || 'Error');
          }
          document.getElementById('go').onclick =
            () => call('/verification/verify', {otp: document.getElementById('otp').value.trim()});
          document.getElementById('resend').onclick = () => call('/verification/send');
        </script></body></html>
        """;
}
