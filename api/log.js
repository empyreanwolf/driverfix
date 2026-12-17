// DriverFix log relay. The app POSTs {version, log} here; this function opens a GitHub issue with the
// GitHub token kept in the Vercel environment variable GITHUB_TOKEN (never in the app or the repo).
module.exports = async (req, res) => {
  if (req.method !== 'POST') return res.status(405).json({ error: 'POST only' });
  const token = process.env.GITHUB_TOKEN;
  if (!token) return res.status(500).json({ error: 'relay not configured' });

  let body = req.body;
  if (typeof body === 'string') { try { body = JSON.parse(body); } catch { return res.status(400).json({ error: 'bad json' }); } }
  const log = String((body && body.log) || '');
  const version = String((body && body.version) || '?').replace(/[^0-9.]/g, '').slice(0, 20) || '?';
  if (!log.trim()) return res.status(400).json({ error: 'empty log' });
  if (log.length > 60000) return res.status(413).json({ error: 'log too long' });

  // Redact again on the server, in case an app build skipped it.
  const clean = log
    .replace(/C:\\Users\\[^\\\r\n]+/gi, 'C:\\Users\\<user>')
    .replace(/S\/N\s*[A-Z0-9-]+/gi, 'S/N removed');

  const r = await fetch('https://api.github.com/repos/empyreanwolf/driverfix/issues', {
    method: 'POST',
    headers: {
      Authorization: 'Bearer ' + token,
      Accept: 'application/vnd.github+json',
      'X-GitHub-Api-Version': '2022-11-28',
      'User-Agent': 'driverfix-log-relay',
      'Content-Type': 'application/json',
    },
    body: JSON.stringify({
      title: 'Log from DriverFix v' + version + ' - ' + new Date().toISOString().slice(0, 16).replace('T', ' '),
      body: '```\n' + clean + '\n```',
    }),
  });
  const j = await r.json().catch(() => ({}));
  if (!r.ok) return res.status(502).json({ error: 'github ' + r.status });
  return res.status(200).json({ url: j.html_url });
};
