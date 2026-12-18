// DriverFix driver-upload relay. The app POSTs one chunk of a driver zip at a time:
//   {version, name, index, total, data}  (data = base64, at most ~3 MB of zip per call; Vercel limits bodies to 4.5 MB)
// Chunks are written to the quarantine branch "submissions" ONLY, never to main. A person reviews them and
// promotes good drivers to drivers-extra/, so nothing uploaded here reaches any stick by itself.
// Needs GITHUB_TOKEN with Contents: read and write on this repo (kept in Vercel, never in the app).
const REPO = 'empyreanwolf/driverfix';
const BRANCH = 'submissions';
const API = 'https://api.github.com/repos/' + REPO;

function gh(token, path, opts = {}) {
  return fetch(API + path, {
    ...opts,
    headers: {
      Authorization: 'Bearer ' + token,
      Accept: 'application/vnd.github+json',
      'X-GitHub-Api-Version': '2022-11-28',
      'User-Agent': 'driverfix-upload-relay',
      'Content-Type': 'application/json',
    },
  });
}

module.exports = async (req, res) => {
  if (req.method !== 'POST') return res.status(405).json({ error: 'POST only' });
  const token = process.env.GITHUB_TOKEN;
  if (!token) return res.status(500).json({ error: 'relay not configured' });

  let b = req.body;
  if (typeof b === 'string') { try { b = JSON.parse(b); } catch { return res.status(400).json({ error: 'bad json' }); } }
  b = b || {};
  const name = String(b.name || '');
  const index = Number(b.index), total = Number(b.total);
  const data = String(b.data || '');
  if (!/^[A-Za-z0-9][A-Za-z0-9._-]{0,80}\.zip$/.test(name)) return res.status(400).json({ error: 'bad name' });
  if (!Number.isInteger(index) || !Number.isInteger(total) || total < 1 || total > 40 || index < 1 || index > total) return res.status(400).json({ error: 'bad chunk numbers' });
  if (!data || data.length > 4000000 || !/^[A-Za-z0-9+/=]+$/.test(data)) return res.status(400).json({ error: 'bad data' });

  // Make sure the quarantine branch exists (created from main on first use).
  let ref = await gh(token, '/git/ref/heads/' + BRANCH);
  if (ref.status === 404) {
    const main = await gh(token, '/git/ref/heads/main');
    if (!main.ok) return res.status(502).json({ error: 'github ' + main.status });
    const sha = (await main.json()).object.sha;
    const mk = await gh(token, '/git/refs', { method: 'POST', body: JSON.stringify({ ref: 'refs/heads/' + BRANCH, sha }) });
    if (!mk.ok && mk.status !== 422) return res.status(502).json({ error: 'github ' + mk.status });
  } else if (!ref.ok) return res.status(502).json({ error: 'github ' + ref.status });

  const pad = n => String(n).padStart(3, '0');
  const path = 'submissions/' + name + '.part' + pad(index) + 'of' + pad(total);
  const existing = await gh(token, '/contents/' + path + '?ref=' + BRANCH);
  const sha = existing.ok ? (await existing.json()).sha : undefined;
  const put = await gh(token, '/contents/' + path, {
    method: 'PUT',
    body: JSON.stringify({ message: 'driver upload ' + name + ' ' + index + '/' + total, content: data, branch: BRANCH, sha }),
  });
  if (!put.ok) return res.status(502).json({ error: 'github ' + put.status });
  return res.status(200).json({ ok: true, path });
};
