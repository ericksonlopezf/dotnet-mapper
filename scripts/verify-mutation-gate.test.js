// Copyright © Erickson Lopez. MIT License.
const assert = require('assert');
const fs = require('fs');
const os = require('os');
const path = require('path');
const {
  loadThresholds,
  loadAllThresholds,
  parseScoreFromDescription,
  evaluateScore,
  verifyPackageReports,
  verifyMutationGate,
  CANONICAL_PROFILES,
} = require('./verify-mutation-gate');

console.log('Running tests for verify-mutation-gate.js (ADR-008 Per-Tier & 4 Invariant Conditions)...\n');

const describe = (name, fn) => fn();
const it = (name, fn) => fn();

describe('verify-mutation-gate unit tests', () => {
  // Test 1: loadAllThresholds loads exact ADR-008 thresholds from the 6 canonical configs
  it('loadAllThresholds loads ADR-008 per-tier thresholds from canonical configs', () => {
    const repoRoot = path.resolve(__dirname, '..');
    const all = loadAllThresholds(repoRoot);
    assert.strictEqual(Object.keys(all).length, 6, 'Must load all 6 canonical packages');

    for (const pkg of ['Abstractions', 'DomainPrimitives', 'Result', 'Mapster', 'Analyzers', 'Generator']) {
      assert.strictEqual(all[pkg].high, 100, `${pkg} high must be 100`);
      assert.strictEqual(all[pkg].low, 98, `${pkg} low must be 98`);
      assert.strictEqual(all[pkg].break, 95, `${pkg} break must be 95`);
    }

    const absThresholds = loadThresholds(repoRoot, 'Abstractions');
    assert.strictEqual(absThresholds.break, 95);
    console.log('✅ Test 1 Passed: loadAllThresholds loads ADR-064 values (100/98/95) from 6 canonical configs');
  });

  // Test 2: parseScoreFromDescription
  it('parseScoreFromDescription correctly extracts numeric percentage', () => {
    assert.strictEqual(parseScoreFromDescription('Stryker: 96.5% (240/248 killed) - ✅ HIGH'), 96.5);
    assert.strictEqual(parseScoreFromDescription('Stryker: 88.0% - 🟠 WARNING'), 88.0);
    assert.strictEqual(parseScoreFromDescription('Stryker: 74.2% - ❌ FAILED'), 74.2);
    assert.strictEqual(parseScoreFromDescription(null), null);
    assert.strictEqual(parseScoreFromDescription('No percentage here'), null);
    console.log('✅ Test 2 Passed: parseScoreFromDescription correctly extracts numeric percentage');
  });

  // Test 3: evaluateScore
  it('evaluateScore correctly categorizes scores and rejects null/NaN', () => {
    const tier2 = { high: 95, low: 92, break: 88 };
    assert.strictEqual(evaluateScore(96, tier2).status, '✅ HIGH');
    assert.strictEqual(evaluateScore(96, tier2).passedBreak, true);
    assert.strictEqual(evaluateScore(93, tier2).status, '🟡 LOW');
    assert.strictEqual(evaluateScore(93, tier2).passedBreak, true);
    assert.strictEqual(evaluateScore(88, tier2).status, '🟠 WARNING');
    assert.strictEqual(evaluateScore(88, tier2).passedBreak, true);
    assert.strictEqual(evaluateScore(87.9, tier2).status, '❌ FAILED');
    assert.strictEqual(evaluateScore(87.9, tier2).passedBreak, false);
    assert.strictEqual(evaluateScore(null, tier2).passedBreak, false);
    assert.strictEqual(evaluateScore(Number.NaN, tier2).passedBreak, false);
    console.log('✅ Test 3 Passed: evaluateScore categorizes ADR-008 tiers and rejects null/NaN');
  });

  // Test 4: verifyPackageReports validates all 6 real package JSON reports & fails on missing/low
  it('verifyPackageReports enforces all 6 packages present and >= ADR-008 break thresholds', () => {
    const repoRoot = path.resolve(__dirname, '..');
    const tmpDir = fs.mkdtempSync(path.join(os.tmpdir(), 'stryker-gate-test-'));
    try {
      // 4a. Missing all reports -> fails
      const emptyRes = verifyPackageReports(tmpDir, repoRoot);
      assert.strictEqual(emptyRes.passed, false);
      assert.strictEqual(emptyRes.missingPackages.length, 6);

      // 4b. Write valid reports for all 6 canonical packages meeting ADR-008 thresholds
      const sampleScores = {
        Abstractions: { killed: 96, total: 100, score: 96.0 },
        DomainPrimitives: { killed: 48, total: 50, score: 96.0 },
        Result: { killed: 19, total: 20, score: 95.0 },
        Mapster: { killed: 19, total: 20, score: 95.0 },
        Analyzers: { killed: 95, total: 100, score: 95.0 },
        Generator: { killed: 960, total: 1000, score: 96.0 },
      };
      for (const p of CANONICAL_PROFILES) {
        const s = sampleScores[p.name];
        fs.writeFileSync(
          path.join(tmpDir, `summary-${p.name}.json`),
          JSON.stringify({
            package: p.name,
            mutants_killed: s.killed,
            total_mutants: s.total,
            mutation_score: s.score,
          })
        );
      }
      const passRes = verifyPackageReports(tmpDir, repoRoot);
      assert.strictEqual(passRes.passed, true, 'All 6 packages meeting ADR-008 thresholds must pass');
      assert.strictEqual(passRes.missingPackages.length, 0);
      assert.strictEqual(passRes.failedPackages.length, 0);

      // 4c. Drop Generator below 80% -> must fail
      fs.writeFileSync(
        path.join(tmpDir, 'summary-Generator.json'),
        JSON.stringify({
          package: 'Generator',
          mutants_killed: 790,
          total_mutants: 1000,
          mutation_score: 79.0,
        })
      );
      const failGenRes = verifyPackageReports(tmpDir, repoRoot);
      assert.strictEqual(failGenRes.passed, false);
      assert.deepStrictEqual(failGenRes.failedPackages, ['Generator']);

      // 4d. Zero mutants in Result -> must fail (never fake 100%)
      fs.writeFileSync(
        path.join(tmpDir, 'summary-Generator.json'),
        JSON.stringify({
          package: 'Generator',
          mutants_killed: 960,
          total_mutants: 1000,
          mutation_score: 96.0,
        })
      );
      fs.writeFileSync(
        path.join(tmpDir, 'summary-Result.json'),
        JSON.stringify({
          package: 'Result',
          mutants_killed: 0,
          total_mutants: 0,
          mutation_score: 100.0,
        })
      );
      const zeroMutantsRes = verifyPackageReports(tmpDir, repoRoot);
      assert.strictEqual(zeroMutantsRes.passed, false);
      assert.deepStrictEqual(zeroMutantsRes.failedPackages, ['Result']);
    } finally {
      fs.rmSync(tmpDir, { recursive: true, force: true });
    }
    console.log('✅ Test 4 Passed: verifyPackageReports enforces all 6 packages and ADR-008 thresholds');
  });
});

(async () => {
  // Test 5: verifyMutationGate with valid fresh evidence on main
  {
    const mockContext = {
      repo: { owner: 'ericksonlopezf', repo: 'dotnet-mapper' },
      sha: 'fresh1234567890'
    };

    const freshDate = new Date().toISOString();

    const mockGithub = {
      rest: {
        repos: {
          listCommits: async () => ({
            data: [{ sha: 'fresh1234567890' }]
          }),
          getCombinedStatusForRef: async ({ ref }) => {
            if (ref === 'fresh1234567890') {
              return {
                data: {
                  statuses: [
                    {
                      context: 'mutation-testing/stryker',
                      state: 'success',
                      description: 'Score: 95.5% (6/6 packages passed) - ✅ HIGH',
                      updated_at: freshDate,
                      target_url: 'https://github.com/ericksonlopezf/dotnet-mapper/actions/runs/12345'
                    }
                  ]
                }
              };
            }
            return { data: { statuses: [] } };
          }
        }
      }
    };

    const outputs = {};
    const mockCore = {
      setOutput: (k, v) => { outputs[k] = v; }
    };

    const res = await verifyMutationGate({ github: mockGithub, context: mockContext, core: mockCore });
    assert.strictEqual(res.needsStryker, false, 'Should not need Stryker when valid evidence exists');
    assert.strictEqual(res.canProceed, true, 'Should allow publication without re-running Stryker');
    assert.strictEqual(outputs.needs_stryker, 'false');
    assert.strictEqual(outputs.can_proceed, 'true');
    console.log('✅ Test 5 Passed: verifyMutationGate reuses valid fresh Stryker evidence on main');
  }

  // Test 6: Workflow run without numeric score MUST NOT fabricate 100.0 -> triggers needs_stryker = true
  {
    const mockContext = {
      repo: { owner: 'ericksonlopezf', repo: 'dotnet-mapper' },
      sha: 'runonly123'
    };

    const freshDate = new Date().toISOString();

    const mockGithub = {
      rest: {
        repos: {
          listCommits: async () => ({ data: [{ sha: 'runonly123' }] }),
          getCombinedStatusForRef: async () => ({ data: { statuses: [] } }),
        },
        actions: {
          listWorkflowRuns: async () => ({
            data: {
              workflow_runs: [{
                id: 42,
                head_sha: 'runonly123',
                conclusion: 'success',
                updated_at: freshDate,
                html_url: 'https://github.com/ericksonlopezf/dotnet-mapper/actions/runs/42',
              }]
            }
          })
        }
      }
    };

    const outputs = {};
    const mockCore = { setOutput: (k, v) => { outputs[k] = v; } };

    const res = await verifyMutationGate({ github: mockGithub, context: mockContext, core: mockCore });
    assert.strictEqual(res.mutationScore, null, 'Must never fabricate 100.0 from workflow run conclusion');
    assert.strictEqual(res.needsStryker, true, 'Missing numeric score must trigger Stryker');
    assert.strictEqual(res.canProceed, false);
    console.log('✅ Test 6 Passed: No synthetic 100.0 fallback when numeric score is absent');
  }

  // Test 7: Condition 1 - No prior run on main -> needs_stryker = true
  {
    const mockContext = {
      repo: { owner: 'ericksonlopezf', repo: 'dotnet-mapper' },
      sha: 'notfound123'
    };

    const mockGithub = {
      rest: {
        repos: {
          listCommits: async () => ({ data: [] }),
        },
        actions: {
          listWorkflowRuns: async () => ({ data: { workflow_runs: [] } })
        }
      }
    };

    const outputs = {};
    const mockCore = {
      setOutput: (k, v) => { outputs[k] = v; }
    };

    const res = await verifyMutationGate({ github: mockGithub, context: mockContext, core: mockCore });
    assert.strictEqual(res.needsStryker, true, 'Condition 1: Must trigger Stryker when no evidence is found');
    assert.strictEqual(res.canProceed, false);
    assert.strictEqual(outputs.needs_stryker, 'true');
    assert.strictEqual(outputs.can_proceed, 'false');
    console.log('✅ Test 7 Passed: Condition 1 (No Prior Run) triggers needs_stryker');
  }

  // Test 8: Condition 2 - Expired report (> 7 days TTL) -> needs_stryker = true
  {
    const mockContext = {
      repo: { owner: 'ericksonlopezf', repo: 'dotnet-mapper' },
      sha: 'expired123'
    };

    const oldDate = new Date(Date.now() - 26 * 24 * 60 * 60 * 1000).toISOString();

    const mockGithub = {
      rest: {
        repos: {
          listCommits: async () => ({
            data: [{ sha: 'expired123' }]
          }),
          getCombinedStatusForRef: async () => ({
            data: {
              statuses: [
                {
                  context: 'mutation-testing/stryker',
                  state: 'success',
                  description: 'Score: 95.0% - ✅ HIGH',
                  updated_at: oldDate,
                  target_url: 'https://github.com/ericksonlopezf/dotnet-mapper/actions/runs/999'
                }
              ]
            }
          })
        }
      }
    };

    const outputs = {};
    const mockCore = {
      setOutput: (k, v) => { outputs[k] = v; }
    };

    const res = await verifyMutationGate({ github: mockGithub, context: mockContext, core: mockCore });
    assert.strictEqual(res.needsStryker, true, 'Condition 2: Expired report must trigger Stryker');
    assert.strictEqual(res.canProceed, false);
    assert.strictEqual(outputs.needs_stryker, 'true');
    assert.strictEqual(outputs.can_proceed, 'false');
    console.log('✅ Test 8 Passed: Condition 2 (TTL Expired) triggers needs_stryker');
  }

  // Test 9: Condition 3 - Production code drift in src/ -> needs_stryker = true
  {
    const mockContext = {
      repo: { owner: 'ericksonlopezf', repo: 'dotnet-mapper' },
      sha: 'targetSha789'
    };

    const freshDate = new Date().toISOString();

    const mockGithub = {
      rest: {
        repos: {
          listCommits: async () => ({
            data: [{ sha: 'baseSha123' }]
          }),
          getCombinedStatusForRef: async () => ({
            data: {
              statuses: [
                {
                  context: 'mutation-testing/stryker',
                  state: 'success',
                  description: 'Score: 95.0% - ✅ HIGH',
                  updated_at: freshDate,
                  target_url: 'https://github.com/ericksonlopezf/dotnet-mapper/actions/runs/1000'
                }
              ]
            }
          }),
          compareCommits: async () => ({
            data: {
              files: [
                { filename: 'src/EricksonLopez.Mapper.Generator/CodeEmitter.cs' },
                { filename: 'README.md' }
              ]
            }
          })
        }
      }
    };

    const outputs = {};
    const mockCore = {
      setOutput: (k, v) => { outputs[k] = v; }
    };

    const res = await verifyMutationGate({ github: mockGithub, context: mockContext, core: mockCore });
    assert.strictEqual(res.needsStryker, true, 'Condition 3: Code drift in src/ must trigger Stryker');
    assert.strictEqual(res.canProceed, false);
    assert.strictEqual(outputs.needs_stryker, 'true');
    console.log('✅ Test 9 Passed: Condition 3 (Production Code Drift) triggers needs_stryker');
  }

  // Test 10: Condition 4 - Prior run below break threshold (< 88%) -> needs_stryker = true
  {
    const mockContext = {
      repo: { owner: 'ericksonlopezf', repo: 'dotnet-mapper' },
      sha: 'failedScore123'
    };

    const freshDate = new Date().toISOString();

    const mockGithub = {
      rest: {
        repos: {
          listCommits: async () => ({
            data: [{ sha: 'failedScore123' }]
          }),
          getCombinedStatusForRef: async () => ({
            data: {
              statuses: [
                {
                  context: 'mutation-testing/stryker',
                  state: 'failure',
                  description: 'Score: 84.4% (< 88%) - ❌ FAILED',
                  updated_at: freshDate,
                  target_url: 'https://github.com/ericksonlopezf/dotnet-mapper/actions/runs/1001'
                }
              ]
            }
          })
        }
      }
    };

    const outputs = {};
    const mockCore = {
      setOutput: (k, v) => { outputs[k] = v; }
    };

    const res = await verifyMutationGate({ github: mockGithub, context: mockContext, core: mockCore });
    assert.strictEqual(res.needsStryker, true, 'Condition 4: Failed threshold must trigger Stryker');
    assert.strictEqual(res.canProceed, false);
    assert.strictEqual(outputs.needs_stryker, 'true');
    console.log('✅ Test 10 Passed: Condition 4 (Score Regression / Gate Failure) triggers needs_stryker');
  }

  // Test 11: VersionPrefix-only bump in Directory.Build.props does NOT trigger Condition 3 drift
  {
    const mockContext = {
      repo: { owner: 'ericksonlopezf', repo: 'dotnet-mapper' },
      sha: 'releaseCommitSha'
    };
    const freshDate = new Date().toISOString();
    const mockGithub = {
      rest: {
        repos: {
          listCommits: async () => ({ data: [{ sha: 'logicalSha' }] }),
          getCombinedStatusForRef: async () => ({
            data: {
              statuses: [{
                context: 'mutation-testing/stryker',
                state: 'success',
                description: 'Score: 98.5% (6/6 packages passed) - LOW',
                updated_at: freshDate,
                target_url: 'https://github.com/ericksonlopezf/dotnet-mapper/actions/runs/1002'
              }]
            }
          }),
          compareCommits: async () => ({
            data: {
              files: [
                { filename: '.release-please-manifest.json', patch: '@@ -1,3 +1,3 @@\n-  ".": "2.0.0"\n+  ".": "3.0.0"' },
                { filename: 'Directory.Build.props', patch: '@@ -1,5 +1,5 @@\n-    <VersionPrefix>2.0.0</VersionPrefix>\n+    <VersionPrefix>3.0.0</VersionPrefix>' }
              ]
            }
          })
        }
      }
    };
    const outputs = {};
    const mockCore = { setOutput: (k, v) => { outputs[k] = v; } };
    const res = await verifyMutationGate({ github: mockGithub, context: mockContext, core: mockCore });
    assert.strictEqual(res.needsStryker, false);
    assert.strictEqual(res.canProceed, true);
    console.log('✅ Test 11 Passed: VersionPrefix-only bump in Directory.Build.props reuses valid Stryker evidence');
  }

  console.log('\n🎉 ALL 11 QUALITY GATE TESTS PASSED!\n');
})();
