// Copyright © Erickson Lopez. MIT License.
const fs = require('fs');
const path = require('path');

const TIER_DEFAULTS = {
  Abstractions: { high: 100, low: 98, break: 95 },
  DomainPrimitives: { high: 100, low: 98, break: 95 },
  Result: { high: 100, low: 98, break: 95 },
  Mapster: { high: 100, low: 98, break: 95 },
  Analyzers: { high: 100, low: 98, break: 95 },
  Generator: { high: 100, low: 98, break: 95 },
};

function loadThresholds(configPath, pkgName) {
  const fallback = TIER_DEFAULTS[pkgName] || { high: 100, low: 98, break: 95 };
  try {
    if (configPath && fs.existsSync(configPath)) {
      const config = JSON.parse(fs.readFileSync(configPath, 'utf8'));
      const t = config['stryker-config']?.thresholds || config.thresholds || {};
      return {
        high: t.high ?? fallback.high,
        low: t.low ?? fallback.low,
        break: t.break ?? fallback.break,
      };
    }
  } catch (err) {
    console.warn(`Could not parse ${configPath}: ${err.message}`);
  }
  return fallback;
}

function findJsonReports(dir) {
  let results = [];
  if (!fs.existsSync(dir)) return results;
  const entries = fs.readdirSync(dir, { withFileTypes: true });
  for (const entry of entries) {
    const full = path.join(dir, entry.name);
    if (entry.isDirectory()) {
      results = results.concat(findJsonReports(full));
    } else if (entry.name.endsWith('.json') && !entry.name.endsWith('.html.json') && !entry.name.endsWith('metadata.json') && !entry.name.startsWith('summary-')) {
      results.push(full);
    }
  }
  return results;
}

function main() {
  const targetDir = process.argv[2] || 'StrykerOutput/ci';
  const pkgName = process.argv[3] || 'Abstractions';
  const configFile = process.argv[4] || `stryker-${pkgName.toLowerCase()}-config.json`;

  const thresholds = loadThresholds(configFile, pkgName);
  let score = 0;
  let killed = 0;
  let survived = 0;
  let timeout = 0;
  let noCoverage = 0;
  let total = 0;
  let foundReport = false;

  const jsonFiles = findJsonReports(targetDir).sort((a, b) => fs.statSync(b).mtimeMs - fs.statSync(a).mtimeMs);
  if (jsonFiles.length > 0) {
    try {
      const data = JSON.parse(fs.readFileSync(jsonFiles[0], 'utf8'));
      const files = data.files || {};
      for (const f of Object.values(files)) {
        for (const m of (f.mutants || [])) {
          const st = String(m.status || '').toLowerCase();
          if (st === 'killed') {
            killed++;
            total++;
          } else if (st === 'timeout') {
            timeout++;
            killed++;
            total++;
          } else if (st === 'survived') {
            survived++;
            total++;
          } else if (st === 'nocoverage') {
            noCoverage++;
            total++;
          }
        }
      }
      if (data.mutationScore !== undefined && data.mutationScore !== null && !Number.isNaN(Number(data.mutationScore))) {
        score = Math.round(Number(data.mutationScore) * 100) / 100;
      } else if (total > 0) {
        score = Math.round((killed / total) * 10000) / 100;
      } else {
        score = 0;
      }
      foundReport = true;
    } catch (err) {
      console.warn(`Error parsing ${jsonFiles[0]}: ${err.message}`);
    }
  }

  const passedGate = foundReport && total > 0 && score >= thresholds.break;
  let statusLabel = '❌ FAILED';
  if (foundReport && total > 0) {
    if (score >= thresholds.high) statusLabel = '✅ HIGH';
    else if (score >= thresholds.low) statusLabel = '🟡 LOW';
    else if (score >= thresholds.break) statusLabel = '🟠 WARNING';
    else statusLabel = '❌ FAILED';
  }

  const sha = process.env.GITHUB_SHA || 'unknown';
  const repo = process.env.GITHUB_REPOSITORY || '';
  const runId = process.env.GITHUB_RUN_ID || '';
  const serverUrl = process.env.GITHUB_SERVER_URL || 'https://github.com';
  const runUrl = repo && runId ? `${serverUrl}/${repo}/actions/runs/${runId}` : '';

  const metadata = {
    package: pkgName,
    commit_sha: sha,
    execution_date: new Date().toISOString(),
    mutation_score: score,
    mutants_killed: killed,
    mutants_survived: survived,
    mutants_timeout: timeout,
    mutants_no_coverage: noCoverage,
    total_mutants: total,
    threshold_high: thresholds.high,
    threshold_low: thresholds.low,
    threshold_break: thresholds.break,
    status: statusLabel,
    passed_break: passedGate,
    run_url: runUrl
  };

  fs.mkdirSync('StrykerOutput', { recursive: true });
  fs.writeFileSync(path.join('StrykerOutput', `summary-${pkgName}.json`), JSON.stringify(metadata, null, 2));

  const stepSummaryPath = process.env.GITHUB_STEP_SUMMARY;
  if (stepSummaryPath) {
    const summary = `
## 🛡️ Stryker Mutation Testing Results — ${pkgName}

| Metric | Value |
|--------|-------|
| **Mutation Score** | **${score}%** |
| **Mutants Killed** | ${killed} |
| **Mutants Survived** | ${survived} |
| **Mutants Timeout** | ${timeout} |
| **No Coverage** | ${noCoverage} |
| **Total Mutants** | ${total} |
| **Threshold High** | ≥${thresholds.high}% |
| **Threshold Low** | ≥${thresholds.low}% |
| **Threshold Break** | ≥${thresholds.break}% |
| **Status** | ${statusLabel} |
| **Commit SHA** | \`${sha.substring(0, 7)}\` |
| **Execution date** | ${metadata.execution_date} |
`;
    fs.appendFileSync(stepSummaryPath, summary);
  }

  const outputPath = process.env.GITHUB_OUTPUT;
  if (outputPath) {
    fs.appendFileSync(outputPath, `score=${score}\n`);
    fs.appendFileSync(outputPath, `passed_gate=${passedGate}\n`);
    fs.appendFileSync(outputPath, `status=${statusLabel}\n`);
    fs.appendFileSync(outputPath, `killed=${killed}\n`);
    fs.appendFileSync(outputPath, `total=${total}\n`);
  }

  console.log(`[${pkgName}] Stryker Score: ${score}% (${killed}/${total}) - ${statusLabel}`);
  if (!passedGate) {
    process.exitCode = 1;
  }
}

main();
