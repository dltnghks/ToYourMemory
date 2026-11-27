const fs = require('node:fs');
const path = require('node:path');

function buildDashboard(outputDirectory) {
  const template = fs.readFileSync(path.join(__dirname, 'Dashboard.html'), 'utf8');
  const mapData = fs.readFileSync(path.join(__dirname, 'chap01-map.png')).toString('base64');
  const html = template.replace(/<\?!= includePlaytestDashboard_\('(DashboardModel|DashboardClient)'\); \?>/g,
    (_, name) => fs.readFileSync(path.join(__dirname, name + '.html'), 'utf8'))
    .replace('__CHAP01_MAP_DATA__', mapData);
  if (html.includes('<?')) throw new Error('Unresolved Apps Script template.');
  const directory = path.resolve(outputDirectory || path.join(__dirname, '../../../Artifacts/PlaytestDashboard'));
  fs.mkdirSync(directory, { recursive: true });
  const output = path.join(directory, 'index.html');
  fs.writeFileSync(output, html.replace(/\r?\n/g, '\r\n'), 'utf8');
  const appsScriptDirectory = path.join(directory, 'Api');
  fs.mkdirSync(appsScriptDirectory, { recursive: true });
  const server = ['Code.gs', 'Dashboard.gs'].map(name => fs.readFileSync(path.join(__dirname, name), 'utf8')).join('\n\n');
  fs.writeFileSync(path.join(appsScriptDirectory, 'Code.gs'), server.replace(/\r?\n/g, '\r\n'), 'utf8');
  return output;
}

if (require.main === module) console.log(buildDashboard(process.argv[2]));
module.exports = { buildDashboard };
