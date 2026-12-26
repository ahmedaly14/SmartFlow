namespace SmartFlow.API.Infrastructure;

/// <summary>
/// Swagger UI loaded from a CDN and pointed at the built-in OpenAPI document. Paste the accessToken returned by
/// POST /api/v1/auth/login into the box and every "Try it out" call is sent with it. Development only.
/// </summary>
public static class SwaggerPage
{
    public const string Html = """
        <!doctype html>
        <html lang="en"><head><meta charset="utf-8"><title>SmartFlow API</title>
        <link rel="stylesheet" href="https://cdn.jsdelivr.net/npm/swagger-ui-dist@5/swagger-ui.css">
        <style>body{margin:0}.bar{display:flex;gap:8px;align-items:center;padding:10px 16px;background:#10292b;color:#fff;font:14px sans-serif}
        .bar input{flex:1;padding:6px 8px;border-radius:4px;border:0;font:13px monospace}.bar button{padding:6px 12px}</style></head>
        <body>
        <div class="bar"><b>SmartFlow API</b><input id="t" placeholder="Paste accessToken here (no 'Bearer ' prefix)"><button id="s">Use token</button></div>
        <div id="ui"></div>
        <script src="https://cdn.jsdelivr.net/npm/swagger-ui-dist@5/swagger-ui-bundle.js"></script>
        <script>
          const box = document.getElementById('t'); box.value = localStorage.getItem('sf_jwt') || '';
          document.getElementById('s').onclick = () => localStorage.setItem('sf_jwt', box.value.trim());
          SwaggerUIBundle({ url: '/openapi/v1.json', dom_id: '#ui', persistAuthorization: true,
            requestInterceptor: r => { const t = localStorage.getItem('sf_jwt'); if (t) r.headers['Authorization'] = 'Bearer ' + t; return r; } });
        </script></body></html>
        """;
}
