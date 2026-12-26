// Copyright © Erickson Lopez. MIT License.
const fs = require('fs');
const path = require('path');

const MAX_REPORT_AGE_DAYS = 7;

/**
 * Canonical 6 code-bearing packages and their ADR-008 / ADR-064 universal >= 95% gate metadata.
 * All Tiers: high=100, low=98, break=95 (zero exceptions).
 */
const CANONICAL_PROFILES = [
  { name: 'Abstractions', configFile: 'stryker-abstractions-config.json', tier: 'Tier 2', defaults: { high: 100, low: 98, break: 95 } },
  { name: 'DomainPrimitives', configFile: 'stryker-domainprimitives-config.json', tier: 'Tier 2', defaults: { high: 100, low: 98, break: 95 } },
  { name: 'Result', configFile: 'stryker-result-config.json', tier: 'Tier 2', defaults: { high: 100, low: 98, break: 95 } },
  { name: 'Mapster', configFile: 'stryker-mapster-config.json', tier: 'Tier 2', defaults: { high: 100, low: 98, break: 95 } },
  { name: 'Analyzers', configFile: 'stryker-analyzers-config.json', tier: 'Tier 3', defaults: { high: 100, low: 98, break: 95 } },
  { name: 'Generator', configFile: 'stryker-generator-config.json', tier: 'Tier 4', defaults: { high: 100, low: 98, break: 95 } },
];

/**
 * Loads per-package threshold configuration from the 6 canonical stryker-*-config.json files.
 * @param {string} rootDir
 * @returns {Record<string, { high: number, low: number, break: number, tier: string, configFile: string }>}
 */
function loadAllThresholds(rootDir = process.cwd()) {
  const result = {};
  for (const profile of CANONICAL_PROFILES) {
    const configPath = path.join(rootDir, profile.configFile);
    let thresholds = { ...profile.defaults };
    try {
      if (fs.existsSync(configPath)) {
        const config = JSON.parse(fs.readFileSync(configPath, 'utf8'));
        const t = config['stryker-config']?.thresholds || config.thresholds || {};
        thresholds = {
          high: t.high ?? profile.defaults.high,
          low: t.low ?? profile.defaults.low,
          break: t.break ?? profile.defaults.break,
        };
      }
    } catch (err) {
      console.warn(`[WARN] Could not load ${profile.configFile}: ${err.message}`);
    }
    result[profile.name] = {
      ...thresholds,
      tier: profile.tier,
      configFile: profile.configFile,
    };
  }
  return result;
}

/**
 * Loads threshold configuration for a specific canonical package (or minimum break across tiers).
 * @param {string} rootDir
 * @param {string} [packageName]
 * @returns {{ high: number, low: number, break: number }}
 */
function loadThresholds(rootDir = process.cwd(), packageName = null) {
  const all = loadAllThresholds(rootDir);
  if (packageName && all[packageName]) {
    const t = all[packageName];
    return { high: t.high, low: t.low, break: t.break };
  }
  // Aggregate floor when evaluating overall commit status without package breakdown:
  // Use Tier 2 strict thresholds as default gate bar when package is unspecified.
  const abs = all.Abstractions;
  return { high: abs.high, low: abs.low, break: abs.break };
}

/**
 * Parses mutation score from status description string.
 * @param {string} description
 * @returns {number|null}
 */
function parseScoreFromDescription(description) {
  if (!description) return null;
  const match = /(\d+(?:\.\d+)?)\s*%/.exec(description);
  return match ? Number.parseFloat(match[1]) : null;
}

function isVersionPrefixOnlyPropsDiff(patch) {
  if (!patch || typeof patch !== 'string') return false;
  const changedLines = patch
    .split(/\r?\n/)
    .filter(line => (line.startsWith('+') || line.startsWith('-')) && !line.startsWith('+++') && !line.startsWith('---'))
    .map(line => line.slice(1).trim())
    .filter(line => line.length > 0);
  return changedLines.length > 0 && changedLines.every(line => /^<VersionPrefix>[^<]*<\/VersionPrefix>$/.test(line));
}

/**
 * Evaluates a mutation score against thresholds.
 * @param {number|null} score
 * @param {{ high: number, low: number, break: number }} thresholds
 * @returns {{ status: string, passedBreak: boolean }}
 */
function evaluateScore(score, thresholds) {
  if (score === null || score === undefined || Number.isNaN(score)) {
    return { status: '❌ FAILED', passedBreak: false };
  }
  const passedBreak = score >= thresholds.break;
  let status = '❌ FAILED';
  if (score >= thresholds.high) {
    status = '✅ HIGH';
  } else if (score >= thresholds.low) {
    status = '🟡 LOW';
  } else if (score >= thresholds.break) {
    status = '🟠 WARNING';
  }
  return { status, passedBreak };
}

/**
 * Recursively collects all .json files under a directory.
 * @param {string} dir
 * @returns {string[]}
 */
function collectJsonFiles(dir) {
  const results = [];
  if (!fs.existsSync(dir)) return results;
  for (const entry of fs.readdirSync(dir, { withFileTypes: true })) {
    const fullPath = path.join(dir, entry.name);
    if (entry.isDirectory()) {
      results.push(...collectJsonFiles(fullPath));
    } else if (entry.isFile() && entry.name.endsWith('.json') && !entry.name.endsWith('.html.json')) {
      results.push(fullPath);
    }
  }
  return results;
}

/**
 * Parses a Stryker JSON report or summary-<Package>.json file.
 * Returns null if the file is not a valid mutation report.
 * @param {string} filePath
 */
function parseMutationReportFile(filePath) {
  const raw = JSON.parse(fs.readFileSync(filePath, 'utf8'));

  // Case A: summary-<Package>.json generated by record-stryker-result.js
  if (typeof raw.package === 'string' && raw.total_mutants !== undefined) {
    const killed = Number(raw.mutants_killed ?? 0);
    const survived = Number(raw.mutants_survived ?? 0);
    const timeout = Number(raw.mutants_timeout ?? 0);
    const noCoverage = Number(raw.mutants_no_coverage ?? 0);
    const total = Number(raw.total_mutants ?? 0);
    const score = raw.mutation_score !== undefined && raw.mutation_score !== null
      ? Number(raw.mutation_score)
      : (total > 0 ? Math.round((killed / total) * 10000) / 100 : null);

    return {
      packageName: raw.package,
      killed,
      survived,
      timeout,
      noCoverage,
      total,
      mutationScore: score,
      sourceFile: filePath,
    };
  }

  // Case B: Raw Stryker.NET mutation-report.json
  if (raw.files && typeof raw.files === 'object') {
    let killed = 0;
    let survived = 0;
    let timeout = 0;
    let noCoverage = 0;
    let total = 0;

    for (const fileEntry of Object.values(raw.files)) {
      for (const m of (fileEntry.mutants || [])) {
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

    let score = null;
    if (raw.mutationScore !== undefined && raw.mutationScore !== null && !Number.isNaN(Number(raw.mutationScore))) {
      score = Math.round(Number(raw.mutationScore) * 100) / 100;
    } else if (total > 0) {
      score = Math.round((killed / total) * 10000) / 100;
    }

    const projectRoot = String(raw.projectRoot || '');
    const configPath = String(raw.configFile || '');
    const hint = `${path.basename(filePath)} ${filePath} ${projectRoot} ${configPath}`.toLowerCase();
    let inferredPkg = null;
    for (const profile of CANONICAL_PROFILES) {
      if (hint.includes(profile.name.toLowerCase())) {
        inferredPkg = profile.name;
        break;
      }
    }

    return {
      packageName: inferredPkg,
      killed,
      survived,
      timeout,
      noCoverage,
      total,
      mutationScore: score,
      sourceFile: filePath,
    };
  }

  return null;
}

/**
 * Validates real per-package Stryker JSON reports against ADR-008 per-tier thresholds.
 * Fails if any of the 6 canonical packages is missing, has 0 evaluated mutants, or is below break threshold.
 *
 * @param {string} reportsDir
 * @param {string} [rootDir]
 */
function verifyPackageReports(reportsDir, rootDir = process.cwd()) {
  const allThresholds = loadAllThresholds(rootDir);
  const jsonFiles = collectJsonFiles(reportsDir);

  const byPackage = new Map();
  for (const file of jsonFiles) {
    try {
      const parsed = parseMutationReportFile(file);
      if (!parsed || !parsed.packageName) continue;
      if (!allThresholds[parsed.packageName]) continue;
      // Prefer raw Stryker report over summary if both exist, or most recent by mtime
      const existing = byPackage.get(parsed.packageName);
      if (!existing || fs.statSync(file).mtimeMs > fs.statSync(existing.sourceFile).mtimeMs) {
        byPackage.set(parsed.packageName, parsed);
      }
    } catch (err) {
      console.warn(`[WARN] Skipping unreadable JSON report ${file}: ${err.message}`);
    }
  }

  const packages = [];
  const missingPackages = [];
  const failedPackages = [];
  let totalKilled = 0;
  let totalMutants = 0;

  for (const profile of CANONICAL_PROFILES) {
    const th = allThresholds[profile.name];
    const report = byPackage.get(profile.name);

    if (!report) {
      missingPackages.push(profile.name);
      packages.push({
        package: profile.name,
        tier: th.tier,
        present: false,
        mutationScore: null,
        killed: 0,
        total: 0,
        thresholds: { high: th.high, low: th.low, break: th.break },
        status: '❌ MISSING',
        passedBreak: false,
      });
      continue;
    }

    const validMutants = report.total > 0 && report.mutationScore !== null;
    const evalRes = validMutants
      ? evaluateScore(report.mutationScore, th)
      : { status: '❌ FAILED (0 mutants)', passedBreak: false };

    totalKilled += report.killed;
    totalMutants += report.total;

    if (!evalRes.passedBreak) {
      failedPackages.push(profile.name);
    }

    packages.push({
      package: profile.name,
      tier: th.tier,
      present: true,
      mutationScore: report.mutationScore,
      killed: report.killed,
      survived: report.survived,
      timeout: report.timeout,
      noCoverage: report.noCoverage,
      total: report.total,
      thresholds: { high: th.high, low: th.low, break: th.break },
      status: evalRes.status,
      passedBreak: evalRes.passedBreak,
      sourceFile: report.sourceFile,
    });
  }

  const overallScore = totalMutants > 0
    ? Math.round((totalKilled / totalMutants) * 10000) / 100
    : null;

  const passed = missingPackages.length === 0 && failedPackages.length === 0 && totalMutants > 0;

  return {
    passed,
    packages,
    missingPackages,
    failedPackages,
    totalKilled,
    totalMutants,
    overallScore,
  };
}

/**
 * Main verification function invoked from GitHub Actions (publish.yml).
 * Evaluates whether a fresh, valid Stryker mutation test result exists on 'main'.
 * Evaluates the 4 Invariant Conditions and outputs needs_stryker='true' if execution is required:
 *   Condition 1: No prior Stryker run found on 'main'
 *   Condition 2: Stryker report on 'main' is expired (> 7 days TTL)
 *   Condition 3: Production code drift detected in 'src/'
 *   Condition 4: Previous run had failed threshold (< break threshold) or no real numeric score
 *
 * @param {{ github: any, context: any, core: any }} params
 */
async function verifyMutationGate({ github, context, core }) {
  const owner = context.repo.owner;
  const repo = context.repo.repo;
  const targetSha = process.env.TARGET_SHA || context.sha;
  const thresholds = loadThresholds();

  console.log(`============================================================`);
  console.log(`  STRYKER MUTATION TESTING RELEASE GATE VERIFIER`);
  console.log(`============================================================`);
  console.log(`Repository      : ${owner}/${repo}`);
  console.log(`Target Commit   : ${targetSha}`);
  console.log(`Target Branch   : main (Strict Verification)`);
  console.log(`Max Report Age  : ${MAX_REPORT_AGE_DAYS} days`);
  console.log(`Tier 2 Floor    : High: ≥${thresholds.high}%, Low: ≥${thresholds.low}%, Break: ≥${thresholds.break}%`);
  console.log(`============================================================\n`);

  let evaluatedCommit = null;
  let executionDate = null;
  let mutationScore = null;
  let statusState = null;
  let statusDescription = null;

  // 1. Inspect recent commits on 'main' (up to 20 commits) for Stryker commit status
  console.log(`[INFO] Searching recent commits on 'main' for Stryker mutation status...`);
  try {
    const commitsResp = await github.rest.repos.listCommits({
      owner,
      repo,
      sha: 'main',
      per_page: 20,
    });

    for (const commitObj of commitsResp.data) {
      const cSha = commitObj.sha;
      const cStatusResp = await github.rest.repos.getCombinedStatusForRef({
        owner,
        repo,
        ref: cSha,
      });

      const sStatus = (cStatusResp.data.statuses || []).find(
        s => s.context === 'mutation-testing/stryker' || s.context === 'stryker/mutation-score' || s.context === 'stryker/mutation-gate'
      );

      if (sStatus) {
        evaluatedCommit = cSha;
        statusState = sStatus.state;
        statusDescription = sStatus.description;
        executionDate = sStatus.updated_at || sStatus.created_at || commitObj.commit?.committer?.date;
        mutationScore = parseScoreFromDescription(statusDescription);
        break;
      }
    }
  } catch (err) {
    console.log(`[INFO] Could not search commit history on main: ${err.message}`);
  }

  // 2. If not found via commit status, query completed workflow runs of mutation-testing.yml strictly on main.
  //    NOTE: Never fabricate mutationScore = 100.0 from workflow conclusion alone!
  if (!evaluatedCommit && github.rest.actions?.listWorkflowRuns) {
    console.log(`[INFO] Searching completed workflow runs for 'mutation-testing.yml' strictly on 'main'...`);
    try {
      const runsResp = await github.rest.actions.listWorkflowRuns({
        owner,
        repo,
        workflow_id: 'mutation-testing.yml',
        branch: 'main',
        status: 'completed',
        per_page: 10,
      });

      const runs = runsResp.data.workflow_runs || [];
      const successfulRun = runs.find(r => r.conclusion === 'success');
      const selectedRun = successfulRun || runs[0];

      if (selectedRun) {
        evaluatedCommit = selectedRun.head_sha;
        statusState = selectedRun.conclusion === 'success' ? 'success' : 'failure';
        executionDate = selectedRun.updated_at || selectedRun.created_at;
        // Without a numeric commit status or downloaded JSON summary, mutationScore remains null
        // so Condition 4 will require fresh execution rather than fabricating 100.0%.
        mutationScore = null;
      }
    } catch (err) {
      console.log(`[INFO] Could not fetch workflow runs on main: ${err.message}`);
    }
  }

  // ─── Evaluation of the 4 Invariant Conditions ─────────────────────────────
  let needsStryker = false;
  let triggerReason = '';
  let reportAgeDays = null;
  let changedSrcFiles = [];

  // Condition 1: No prior Stryker run found on main
  if (!evaluatedCommit) {
    needsStryker = true;
    triggerReason = "Condition 1 (Absence): No prior Stryker mutation testing run found on 'main'";
    console.log(`[INFO] 🔄 ${triggerReason}. Stryker execution required.`);
  }

  // Condition 2: Freshness Check - Max Report Age (7 Days TTL)
  if (!needsStryker && executionDate) {
    const execTimestamp = new Date(executionDate).getTime();
    if (!isNaN(execTimestamp)) {
      reportAgeDays = (Date.now() - execTimestamp) / (1000 * 60 * 60 * 24);
      if (reportAgeDays > MAX_REPORT_AGE_DAYS) {
        needsStryker = true;
        triggerReason = `Condition 2 (TTL Expiration): Stryker report on 'main' is expired (${reportAgeDays.toFixed(1)} days old > ${MAX_REPORT_AGE_DAYS} days TTL)`;
        console.log(`[INFO] 🔄 ${triggerReason}. Fresh Stryker execution required.`);
      }
    }
  }

  // Condition 3: Production Code Drift (Diff in src/)
  if (!needsStryker && evaluatedCommit !== targetSha && github.rest.repos.compareCommits) {
    try {
      console.log(`[INFO] Checking code drift between evaluated commit (${evaluatedCommit.substring(0, 7)}) and target commit (${targetSha.substring(0, 7)})...`);
      const compareResp = await github.rest.repos.compareCommits({
        owner,
        repo,
        base: evaluatedCommit,
        head: targetSha,
      });

      const files = compareResp.data.files || [];
      changedSrcFiles = files
        .filter(f => {
          const name = f.filename;
          if (name === 'Directory.Build.props' && isVersionPrefixOnlyPropsDiff(f.patch)) {
            return false;
          }
          return (
            name.startsWith('src/') ||
            name.startsWith('tests/') ||
            name.startsWith('Directory.') ||
            name.endsWith('.slnx') ||
            name.endsWith('.sln') ||
            name.startsWith('stryker')
          );
        })
        .map(f => f.filename);

      if (changedSrcFiles.length > 0) {
        needsStryker = true;
        triggerReason = `Condition 3 (Code Drift): ${changedSrcFiles.length} file(s) modified in 'src/', 'tests/', or build configuration since commit ${evaluatedCommit.substring(0, 7)}`;
        console.log(`[INFO] 🔄 ${triggerReason}. Fresh Stryker execution required.`);
      }
    } catch (err) {
      console.warn(`[WARN] Could not compare commits for code drift analysis: ${err.message}`);
    }
  }

  // Condition 4: Missing real numeric score, failed threshold, or non-success state
  if (!needsStryker) {
    if (mutationScore === null || Number.isNaN(mutationScore)) {
      needsStryker = true;
      triggerReason = `Condition 4 (Missing Numeric Score): No numeric Stryker mutation score found for commit ${evaluatedCommit ? evaluatedCommit.substring(0, 7) : 'unknown'}`;
      console.log(`[INFO] 🔄 ${triggerReason}. Re-running Stryker mutation testing.`);
    } else {
      const evaluation = evaluateScore(mutationScore, thresholds);
      if (!evaluation.passedBreak || statusState !== 'success') {
        needsStryker = true;
        triggerReason = `Condition 4 (Gate Failure): Previous Stryker report on 'main' achieved ${mutationScore}% (< break threshold ${thresholds.break}%) or state was '${statusState}'`;
        console.log(`[INFO] 🔄 ${triggerReason}. Re-running Stryker mutation testing.`);
      }
    }
  }

  const canProceedWithoutRunning = !needsStryker;

  if (core && typeof core.setOutput === 'function') {
    core.setOutput('needs_stryker', String(needsStryker));
    core.setOutput('can_proceed', String(canProceedWithoutRunning));
    core.setOutput('evaluated_commit', evaluatedCommit || '');
    core.setOutput('execution_date', executionDate || '');
    core.setOutput('mutation_score', String(mutationScore ?? 0));
  }

  if (core && core.summary) {
    let summary = '';
    if (needsStryker) {
      summary = `
## 🛡️ Stryker Mutation Quality Gate (Conditional Execution Triggered)

| Audit Item | Value |
|---|---|
| **Target Commit** | \`${targetSha.substring(0, 7)}\` |
| **Last Evaluated Commit (main)** | \`${evaluatedCommit ? evaluatedCommit.substring(0, 7) : 'None'}\` |
| **Trigger Reason** | 🔄 **${triggerReason}** |
| **Action** | 🚀 **Executing Stryker Mutation Suite as prerequisite for release** |
`;
    } else {
      const evaluation = evaluateScore(mutationScore, thresholds);
      summary = `
## 🛡️ Stryker Mutation Quality Gate (Release Validation)

| Audit Item | Value |
|---|---|
| **Evaluated Commit SHA (main)** | \`${evaluatedCommit.substring(0, 7)}\` |
| **Execution Date** | ${executionDate || 'N/A'} (${reportAgeDays !== null ? reportAgeDays.toFixed(1) + ' days ago' : 'recent'}) |
| **Max Report Age Limit** | $\\le ${MAX_REPORT_AGE_DAYS}$ days |
| **Production Code Drift** | ✅ Clean (Zero \`src/\` modifications since evaluation) |
| **Mutation Score** | **${mutationScore}%** (${evaluation.status}) |
| **Tier 2 Break Threshold** | $\\ge ${thresholds.break}\\%$ |
| **Gate Status** | ✅ **PASSED (Reusing valid Stryker evidence on main)** |
`;
    }
    await core.summary.addRaw(summary).write();
  }

  return {
    needsStryker,
    canProceed: canProceedWithoutRunning,
    evaluatedCommit,
    mutationScore,
    triggerReason,
  };
}

if (require.main === module) {
  const reportsDir = process.argv[2] || 'StrykerOutput';
  const rootDir = process.argv[3] || process.cwd();
  const result = verifyPackageReports(reportsDir, rootDir);

  console.log('============================================================');
  console.log('  PER-PACKAGE STRYKER MUTATION GATE VERIFICATION');
  console.log('============================================================');
  for (const pkg of result.packages) {
    const scoreStr = pkg.mutationScore !== null ? `${pkg.mutationScore}%` : 'MISSING';
    console.log(
      `  ${pkg.package.padEnd(18)} [${pkg.tier}]  Score: ${scoreStr.padStart(8)}  ` +
      `(${pkg.killed}/${pkg.total}, break >= ${pkg.thresholds.break}%)  ${pkg.status}`
    );
  }
  console.log('------------------------------------------------------------');
  console.log(`  Overall: ${result.overallScore ?? 0}% (${result.totalKilled}/${result.totalMutants})`);
  if (!result.passed) {
    if (result.missingPackages.length > 0) {
      console.error(`  ❌ Missing package reports: ${result.missingPackages.join(', ')}`);
    }
    if (result.failedPackages.length > 0) {
      console.error(`  ❌ Failed package thresholds: ${result.failedPackages.join(', ')}`);
    }
    process.exit(1);
  }
  console.log('  ✅ ALL 6 CANONICAL PACKAGES PASSED ADR-008 THRESHOLDS');
}

module.exports = verifyMutationGate;
module.exports.verifyMutationGate = verifyMutationGate;
module.exports.verifyPackageReports = verifyPackageReports;
module.exports.parseMutationReportFile = parseMutationReportFile;
module.exports.loadThresholds = loadThresholds;
module.exports.loadAllThresholds = loadAllThresholds;
module.exports.parseScoreFromDescription = parseScoreFromDescription;
module.exports.evaluateScore = evaluateScore;
module.exports.CANONICAL_PROFILES = CANONICAL_PROFILES;
module.exports.MAX_REPORT_AGE_DAYS = MAX_REPORT_AGE_DAYS;
