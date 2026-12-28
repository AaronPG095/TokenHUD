#!/usr/bin/env node
// Opt-in runtime hook handler for Codex CLI & Claude Code (SessionStart, UserPromptSubmit, PreToolUse, PostToolUse, Stop).
// Zero external dependencies; Node.js 22+ only.
// Exits 0 to allow, 2 to block with concise stderr feedback.

import { execFileSync, spawn, spawnSync } from 'node:child_process';
import { appendFileSync, existsSync, readdirSync, readFileSync } from 'node:fs';
import { basename, dirname, join, relative, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const STATIC_WORKFLOW_FILES = [
  'scripts/workflow-manifest.json',
  'scripts/adw.mjs',
  'scripts/ticket.mjs',
  'scripts/ticket.test.mjs',
  'scripts/hooks/adw-hook.mjs',
  'scripts/ticket.config.json',
  'scripts/ticket.config.example.json',
  'scripts/sync.mjs',
  'scripts/sync-repos.ps1',
  'scripts/install.ps1',
  'scripts/install.sh',
  'docs/plans/_template.plan.md',
  'docs/dev-workflow/setup-other-repos.md',
  '.agents/skills/quick-review/SKILL.md',
  '.claude/skills/quick-review/SKILL.md',
  '.agents/skills/dev-workflow/SKILL.md',
  '.claude/skills/dev-workflow/SKILL.md',
  '.agents/skills/agentic-workflow/SKILL.md',
  '.claude/skills/agentic-workflow/SKILL.md',
  '.agents/skills/response-style/SKILL.md',
  '.claude/skills/response-style/SKILL.md',
  '.github/pull_request_template.md',
  '.github/workflows/ci.yml',
  '.github/workflows/plan-check.yml',
  '.github/workflows/ticket-done.yml',
  'AGENTS.md',
  'CLAUDE.md',
];

function buildWorkflowFileSet(root) {
  const set = new Set(STATIC_WORKFLOW_FILES);
  const manifestPath = join(root, 'scripts', 'workflow-manifest.json');
  if (existsSync(manifestPath)) {
    try {
      const m = JSON.parse(readFileSync(manifestPath, 'utf8'));
      for (const list of [m.copy, m.prefix, m.branches]) {
        if (Array.isArray(list)) {
          for (const p of list) set.add(String(p));
        }
      }
    } catch {}
  }
  return set;
}

function resolveRepoRoot() {
  try {
    return execFileSync('git', ['rev-parse', '--show-toplevel'], {
      encoding: 'utf8',
      stdio: ['ignore', 'pipe', 'pipe'],
    }).trim();
  } catch {
    return process.cwd();
  }
}

function readConfig(root) {
  const cfgPath = join(root, 'scripts', 'ticket.config.json');
  if (!existsSync(cfgPath)) return {};
  try {
    return JSON.parse(readFileSync(cfgPath, 'utf8'));
  } catch {
    return {};
  }
}

function gitOut(root, args) {
  try {
    return execFileSync('git', args, {
      cwd: root,
      encoding: 'utf8',
      stdio: ['ignore', 'pipe', 'pipe'],
    }).trim();
  } catch {
    return '';
  }
}

function recordHookBlock(root, mode, reason) {
  try {
    const gitDir = gitOut(root, ['rev-parse', '--absolute-git-dir']);
    if (!gitDir) return;
    const { ADW_CLIENT, CODEX_THREAD_ID, CLAUDE_CODE } = process.env;
    const client = ADW_CLIENT || (CODEX_THREAD_ID ? 'Codex' : CLAUDE_CODE ? 'Claude' : 'Unknown');
    const branch = gitOut(root, ['rev-parse', '--abbrev-ref', 'HEAD']) || 'unknown';
    const event = { ts: new Date().toISOString(), mode, client, branch, reason };
    appendFileSync(join(gitDir, 'adw-telemetry.jsonl'), `${JSON.stringify(event)}\n`, 'utf8');
  } catch {
    // Telemetry must not change hook enforcement.
  }
}

function block(root, mode, reason) {
  console.error(`[adw-hook] BLOCKED: ${reason}`);
  recordHookBlock(root, mode, reason);
  return 2;
}

function toRelPosix(root, filePath) {
  if (!filePath) return '';
  const abs = resolve(root, String(filePath));
  return relative(root, abs).replace(/\\/g, '/');
}

function isWorkflowPath(relPath, workflowSet) {
  if (!relPath) return false;
  return (
    workflowSet.has(relPath) ||
    /^\.github\/workflows\/[^/]+\.ya?ml$/i.test(relPath)
  );
}

function isPlanningDoc(relPath) {
  return (
    relPath === 'docs/ROADMAP.md' ||
    relPath === 'docs/_ROADMAP.template.md' ||
    relPath.startsWith('docs/plans/') ||
    relPath.startsWith('docs/architecture/') ||
    relPath.startsWith('docs/decisions/')
  );
}

function listActivePlans(root, plansDir = 'docs/plans') {
  const dir = join(root, plansDir);
  if (!existsSync(dir)) return [];
  const active = [];
  for (const entry of readdirSync(dir, { withFileTypes: true })) {
    if (!entry.isFile() || !entry.name.endsWith('.plan.md') || entry.name.startsWith('_')) {
      continue;
    }
    const full = join(dir, entry.name);
    const body = readFileSync(full, 'utf8');
    if (!/^status:\s*in-progress\s*$/im.test(body)) continue;
    const branchMatch = body.match(/^branch:\s*(.+)\s*$/im);
    active.push({
      rel: `${plansDir.replace(/\\/g, '/')}/${entry.name}`,
      full,
      branch: branchMatch ? branchMatch[1].trim() : '',
      body,
    });
  }
  return active;
}

/**
 * Resolve active plans scoped to the current branch:
 * 1. Exact `p.branch === curBranch` matches if any exist.
 * 2. Otherwise unbranched (`!p.branch`) plans.
 * Never returns plans pinned to a different branch.
 */
function resolveBranchScopedPlans(active, curBranch) {
  if (!curBranch || curBranch === 'unknown') return active.filter((p) => !p.branch);
  const exact = active.filter((p) => p.branch === curBranch);
  if (exact.length > 0) return exact;
  return active.filter((p) => !p.branch);
}

function extractCheckboxLines(text) {
  return String(text || '')
    .split(/\r?\n/)
    .filter((line) => /^\s*-\s*\[[ xX]\]\s/.test(line));
}

function arraysEqual(a, b) {
  return a.length === b.length && a.every((v, i) => v === b[i]);
}

function readStdinText() {
  try {
    return readFileSync(0, 'utf8');
  } catch {
    return '';
  }
}

function extractPayloadFields(payload) {
  const toolName = String(
    payload.tool_name || payload.toolName || payload.tool?.name || '',
  ).trim();
  const rawInput =
    payload.tool_input ??
    payload.toolInput ??
    payload.input ??
    payload.tool?.input ??
    payload;
  const input = typeof rawInput === 'object' && rawInput !== null ? rawInput : {};
  const filePath =
    input.file_path ||
    input.filePath ||
    input.path ||
    input.TargetFile ||
    input.target_file ||
    '';
  const command =
    input.command || input.CommandLine || input.cmd || input.command_line || '';
  const edits = Array.isArray(input.edits) ? input.edits : null;
  const oldStr =
    input.old_string ?? input.oldString ?? input.Target ?? input.target ?? null;
  const newStr =
    input.new_string ??
    input.newString ??
    input.Replacement ??
    input.replacement ??
    null;
  const fullContent =
    input.content ?? input.CodeContent ?? input.code_content ?? null;
  const patchText =
    typeof rawInput === 'string'
      ? rawInput
      : String(input.patch || input.input || input.diff || '');

  return { toolName, input, filePath, command, edits, oldStr, newStr, fullContent, patchText };
}

const DEFAULT_CODEX_TOKEN_POLICY = Object.freeze({
  enabled: true,
  maxOutputTokens: 2000,
  minEmptyPollMs: 15000,
});

function codexTokenPolicy(cfg) {
  const configured = cfg.hooks?.codexTokenPolicy || {};
  const maxOutputTokens = Number(configured.maxOutputTokens);
  const minEmptyPollMs = Number(configured.minEmptyPollMs);
  return {
    enabled: configured.enabled !== false,
    maxOutputTokens:
      Number.isSafeInteger(maxOutputTokens) && maxOutputTokens > 0
        ? maxOutputTokens
        : DEFAULT_CODEX_TOKEN_POLICY.maxOutputTokens,
    minEmptyPollMs:
      Number.isSafeInteger(minEmptyPollMs) && minEmptyPollMs >= DEFAULT_CODEX_TOKEN_POLICY.minEmptyPollMs
        ? minEmptyPollMs
        : DEFAULT_CODEX_TOKEN_POLICY.minEmptyPollMs,
  };
}

function isRecognizedBulkyInspection(command) {
  const text = String(command || '').trim();
  if (!text) return false;
  // Only inspect a single direct command. Mixed commands, pipelines, and redirects
  // can have side effects or combine unrelated work, so never reroute those wholesale.
  if (/(?:&&|\|\||[;|\r\n<>])/.test(text)) return false;
  const commandText = text.replace(/^&\s+/, ''); // PowerShell invocation operator.
  if (/[&`]/.test(commandText) || /\$\(/.test(commandText)) return false;

  const gitMatch = commandText.match(
    /^(?:git(?:\.exe|\.cmd)?)\s+(?:(?:-C)\s+(?:"[^"]+"|'[^']+'|\S+)\s+)?(diff|show)\b(.*)$/i,
  );
  if (gitMatch) {
    const args = gitMatch[2];
    // Output redirection writes a file; keep it outside the inspection redirect.
    if (/(?:^|\s)(?:--output(?:=|\s)|-o(?:=|\s))/i.test(args)) return false;

    const patchFlag =
      /(?:^|\s)(?:-p\d*|-u\d*|--patch(?:-[\w-]+)?|--binary|--raw|--word-diff(?:=[\w-]+)?)(?=\s|=|$)/i;
    if (patchFlag.test(args)) return true;
    return !/(?:^|\s)(?:--stat|--name-only|--numstat|--check)(?=\s|=|$)/i.test(args);
  }

  const readMatch = commandText.match(/^(?:cat|type|Get-Content|gc)\s+(.+)$/i);
  if (!readMatch) return false;
  let pathArg = readMatch[1].trim();
  pathArg = pathArg.replace(/^(?:(?:-Path|-LiteralPath|-Raw)\s+)+/i, '').trim();
  if ((pathArg.startsWith('"') && pathArg.endsWith('"')) ||
      (pathArg.startsWith("'") && pathArg.endsWith("'"))) {
    pathArg = pathArg.slice(1, -1);
  } else if (/\s/.test(pathArg)) {
    return false;
  }
  return /\.(?:c|cc|cpp|h|hpp|js|jsx|mjs|cjs|ts|tsx|py|go|rs|java|md|json|ya?ml)$/i.test(pathArg);
}

function codexInspectionBlockReason(toolName, input, policy) {
  if (!policy.enabled || !isCodexRuntimeHook() || toolName !== 'Bash') {
    return null;
  }
  const command = String(input.command || '').trim();
  const isSkillRead = /^(?:cat|type|Get-Content|gc)\b/i.test(command);
  const skillFileCount = (command.match(/\bSKILL\.md\b/gi) || []).length;
  if (isSkillRead && skillFileCount >= 3) return 'This command reads multiple SKILL.md files. Read one targeted skill at a time.';
  if (isSkillRead && skillFileCount === 1) return null;
  if (!isRecognizedBulkyInspection(command)) return null;
  return 'This broad inspection has no verifiable output cap. Use Context Gatekeeper: repo_map → symbol_outline → read_symbol, or run_compact → fetch_chunk.';
}

function extractApplyPatchChanges(patchText) {
  if (!patchText || !patchText.includes('*** ')) return [];
  const changes = [];
  let current = null;
  for (const line of String(patchText).split(/\r?\n/)) {
    const header = line.match(/^\*\*\*\s+(?:Update|Add|Delete)\s+File:\s*(.+?)\s*$/);
    if (header) {
      if (current) changes.push(current);
      current = { filePath: header[1].trim(), touchesCheckboxes: false };
      continue;
    }
    if (current && /^[+-]\s*-\s*\[[ xX]\]\s/.test(line)) {
      current.touchesCheckboxes = true;
    }
  }
  if (current) changes.push(current);
  return changes;
}

function touchesPlanCheckboxes(root, filePath, { edits, oldStr, newStr, fullContent }) {
  if (edits) {
    for (const ed of edits) {
      const o = ed.old_string ?? ed.oldString ?? '';
      const n = ed.new_string ?? ed.newString ?? '';
      if (o !== n && (extractCheckboxLines(o).length || extractCheckboxLines(n).length)) {
        return true;
      }
    }
  }
  if (oldStr !== null || newStr !== null) {
    const o = String(oldStr ?? '');
    const n = String(newStr ?? '');
    if (o !== n && (extractCheckboxLines(o).length || extractCheckboxLines(n).length)) {
      return true;
    }
  }
  if (fullContent !== null) {
    const abs = resolve(root, String(filePath));
    if (existsSync(abs)) {
      const existingCheckboxes = extractCheckboxLines(readFileSync(abs, 'utf8'));
      const incomingCheckboxes = extractCheckboxLines(fullContent);
      if (!arraysEqual(existingCheckboxes, incomingCheckboxes)) {
        return true;
      }
    }
  }
  return false;
}

function detectsProtectedPush(root, cmd, protectedBranches) {
  const m = String(cmd || '').match(/\bgit\b(?:\s+-\S+(?:\s+\S+)?)*\s+push\b(.*)$/i);
  if (!m) return null;
  if (/GIT_ALLOW_PROTECTED_PUSH=1/.test(cmd)) return null;
  const argsStr = m[1] || '';
  const tokens = argsStr
    .trim()
    .split(/\s+/)
    .filter((t) => t && !t.startsWith('-'));
  for (const tok of tokens.slice(1)) {
    const target = tok.includes(':') ? tok.split(':').pop() : tok;
    const cleanTarget = target.replace(/^refs\/heads\//, '');
    if (protectedBranches.includes(cleanTarget)) {
      return cleanTarget;
    }
  }
  if (tokens.length <= 1) {
    const curBranch = gitOut(root, ['rev-parse', '--abbrev-ref', 'HEAD']);
    if (protectedBranches.includes(curBranch)) return curBranch;
  }
  return null;
}

function handlePreTool(root, cfg, payload) {
  const { toolName, input, filePath, command, edits, oldStr, newStr, fullContent, patchText } =
    extractPayloadFields(payload);
  const workflowSet = buildWorkflowFileSet(root);
  const plansDir = cfg.plansDir || 'docs/plans';
  const curBranch = gitOut(root, ['rev-parse', '--abbrev-ref', 'HEAD']);
  const protectedBranches = cfg.protectedBranches || ['main', 'master', 'develop'];
  const active = resolveBranchScopedPlans(listActivePlans(root, plansDir), curBranch);
  const onProtected = Boolean(curBranch && protectedBranches.includes(curBranch));

  const touched = [];
  if (filePath) {
    touched.push({
      filePath,
      touchesCheckboxes: touchesPlanCheckboxes(root, filePath, {
        edits,
        oldStr,
        newStr,
        fullContent,
      }),
    });
  }
  for (const patchChange of extractApplyPatchChanges(patchText)) {
    touched.push(patchChange);
  }

  for (const item of touched) {
    const rel = toRelPosix(root, item.filePath);
    if (!rel) continue;

    // 1. Block direct checkbox edits in active .plan.md files
    if (rel.endsWith('.plan.md') && !basename(rel).startsWith('_') && item.touchesCheckboxes) {
      return block(root, 'pre-tool',
        `Direct edits to plan checkboxes in ${rel} are disallowed. Use \`node scripts/ticket.mjs tick|defer|split\` instead.`,
      );
    }

    // 2. Block workflow file edits when no matching active in-progress plan exists on current branch
    if (isWorkflowPath(rel, workflowSet)) {
      if (!active.length || onProtected) {
        return block(root, 'pre-tool',
          `Editing workflow file ${rel} requires an active \`in-progress\` plan on the current feature branch. Scaffold, ticket, and start a plan first.`,
        );
      }
    }

    // 3. Strict source-file plan gate
    const strictGate = cfg.hooks?.strictPlanGate !== false;
    const noPlanBypass = process.env.ADW_NO_PLAN === '1';
    if (strictGate && !noPlanBypass && !isPlanningDoc(rel) && !isWorkflowPath(rel, workflowSet)) {
      if (onProtected || !active.length) {
        return block(root, 'pre-tool',
          `Editing ${rel} requires a feature branch and an active \`in-progress\` plan (branch: ${curBranch || 'unknown'}). Run \`adw new\` -> \`create\` -> \`start\`, or set ADW_NO_PLAN=1 for trivial no-plan edits.`,
        );
      }
    }
  }

  // 4. Block direct git push to protected branches
  if (command) {
    const blockedBranch = detectsProtectedPush(root, command, protectedBranches);
    if (blockedBranch) {
      return block(root, 'pre-tool',
        `Direct \`git push\` to protected branch "${blockedBranch}" is disallowed by AI-Dev-Workflow.`,
      );
    }
  }

  // Keep the existing plan/write and protected-push guards authoritative first.
  const inspectionBlock = codexInspectionBlockReason(toolName, input, codexTokenPolicy(cfg));
  if (inspectionBlock) return block(root, 'pre-tool', inspectionBlock);

  return 0;
}

function handlePostTool(root, cfg, payload, strict) {
  const enabled =
    Boolean(cfg.hooks?.postToolVerify) ||
    Boolean(payload.runVerify) ||
    process.env.ADW_HOOK_POST_VERIFY === '1';
  if (!enabled) return 0;

  const { filePath, patchText } = extractPayloadFields(payload);
  const patchChanges = extractApplyPatchChanges(patchText);
  if (!filePath && !patchChanges.length) return 0;

  const verifyCfg = cfg.verify || {};
  const cmd = verifyCfg.fast || verifyCfg.test || cfg.verifyCommand || '';
  if (!cmd) return 0;

  const res = spawnSync(cmd, {
    cwd: root,
    shell: true,
    encoding: 'utf8',
    env: { ...process.env, CI: '1' },
  });
  if (res.status !== 0) {
    const combined = ((res.stdout || '') + (res.stderr || '')).trim();
    const tail = combined.split(/\r?\n/).filter(Boolean).slice(-8).join('\n');
    console.error(`[adw-hook] post-tool verify failed (\`${cmd}\`):\n${tail}`);
    if (strict || cfg.hooks?.postToolStrict) {
      recordHookBlock(root, 'post-tool', `post-tool verify failed (${cmd})`);
      return 2;
    }
    return 0;
  }
  return 0;
}

function handleStop(root, cfg) {
  const plansDir = cfg.plansDir || 'docs/plans';
  const curBranch = gitOut(root, ['rev-parse', '--abbrev-ref', 'HEAD']);
  const protectedBranches = cfg.protectedBranches || ['main', 'master', 'develop'];
  if (protectedBranches.includes(curBranch)) return 0;

  const active = resolveBranchScopedPlans(listActivePlans(root, plansDir), curBranch);
  if (!active.length) return 0;

  const matching = active[0];

  const localTicket = join(root, 'scripts', 'ticket.mjs');
  const siblingTicket = resolve(dirname(fileURLToPath(import.meta.url)), '..', 'ticket.mjs');
  const checkRes = existsSync(localTicket)
    ? spawnSync(process.execPath, [localTicket, 'check', matching.rel], { cwd: root, encoding: 'utf8' })
    : existsSync(siblingTicket)
      ? spawnSync(process.execPath, [siblingTicket, 'check', matching.rel], { cwd: root, encoding: 'utf8' })
      : spawnSync(process.platform === 'win32' ? 'adw.cmd' : 'adw', ['check', matching.rel], { cwd: root, encoding: 'utf8', shell: process.platform === 'win32' });
  if (checkRes.status === 0 || (checkRes.error && checkRes.error.code === 'ENOENT')) return 0;

  const statusShort = gitOut(root, ['status', '--short']);
  const dirtyNonPlan = statusShort
    .split(/\r?\n/)
    .map((l) => l.trim())
    .filter((l) => l && !l.endsWith('.plan.md'));

  const logMatch = matching.body.match(/## Progress log\r?\n([\s\S]*?)(?=\r?\n##\s|$)/i);
  const logLines = (logMatch ? logMatch[1] : '')
    .split(/\r?\n/)
    .map((l) => l.trim())
    .filter((l) => l && !l.startsWith('<!--'));
  const lastLog = logLines[logLines.length - 1] || '';
  const hasHandoff = /\(handoff\):/i.test(lastLog);

  if (dirtyNonPlan.length && !hasHandoff) {
    return block(root, 'stop',
      `Active plan ${matching.rel} has ${dirtyNonPlan.length} unlogged dirty file(s) and failing \`check\`. Run \`node scripts/ticket.mjs handoff ...\` or close out the plan before stopping.`,
    );
  }
  if (!hasHandoff) {
    return block(root, 'stop',
      `Active plan ${matching.rel} is not closed out and has no latest handoff entry. Run \`node scripts/ticket.mjs handoff ...\` or finish closing out.`,
    );
  }
  return 0;
}

function handleSessionStart(root, cfg) {
  if (!existsSync(join(root, 'scripts', 'ticket.config.json'))) {
    if (!existsSync(join(root, '.git'))) return 0;
    let agents = '';
    try {
      agents = readFileSync(join(root, 'AGENTS.md'), 'utf8');
    } catch (error) {
      if (error.code !== 'ENOENT') return 0;
    }
    if (!/^[ \t]*## Development process\b/im.test(agents)) {
      console.log(
        '[adw] ADW Bootstrap Notice: run `adw init` to set up this repository. ' +
        'Ask the user which adjacent tools to wire in (Context-Gatekeeper-MCP, Local-LLM-Router-Proxy, ' +
        'MCP-Audit, Durable-Workflow-Engine, adw-mcp).',
      );
    }
    return 0;
  }
  const plansDir = cfg.plansDir || 'docs/plans';
  const curBranch = gitOut(root, ['rev-parse', '--abbrev-ref', 'HEAD']) || 'unknown';
  const protectedBranches = cfg.protectedBranches || ['main', 'master', 'develop'];
  const active = resolveBranchScopedPlans(listActivePlans(root, plansDir), curBranch);
  const planLine = active.length
    ? `Active plan: ${active[0].rel}`
    : 'Active plan: NONE — MUST investigate read-only, propose plan + offer grill-me/grill-me-list/continue, and get approval before editing code.';
  const branchNote = protectedBranches.includes(curBranch)
    ? `${curBranch} (PROTECTED — create feature branch before editing)`
    : curBranch;
  console.log(
    `[adw] Repo: ${basename(root)} | Branch: ${branchNote}\n` +
      `[adw] ${planLine}\n` +
      `[adw] Hard rules: never hand-edit .plan.md checkboxes (use tick/defer); never commit/push directly to ${protectedBranches.join('/')}; follow response-style (concise answer-first GFM, clickable file:// basename links, no filler).`,
  );
  const tokenPolicy = codexTokenPolicy(cfg);
  if (tokenPolicy.enabled && isCodexRuntimeHook()) {
    console.log(
      `[adw] Codex context: compact broad reads with Context Gatekeeper (repo_map → symbol_outline → read_symbol; run_compact → fetch_chunk). For functions.exec, set max_output_tokens <= ${tokenPolicy.maxOutputTokens} and yield_time_ms to 15000+; for functions.wait, wait only on active work with yield_time_ms >= ${tokenPolicy.minEmptyPollMs}. This hook observes canonical Bash commands; desktop functions.exec/functions.wait interception is unverified.`,
    );
  }
  if (
    process.env.CI !== '1' &&
    process.env.ADW_NO_OPEN !== '1' &&
    !process.env.NODE_TEST_CONTEXT &&
    cfg.editor?.autoOpen !== false
  ) {
    const targets = [];
    if (active.length) targets.push(active[0].full);
    const rmFull = join(root, cfg.versioning?.roadmapPath || 'docs/ROADMAP.md');
    if (existsSync(rmFull)) targets.push(rmFull);
    if (targets.length) {
      const editorCmd = process.env.ADW_EDITOR || cfg.editor?.command || '';
      if (editorCmd) {
        try {
          const c = spawn(editorCmd, ['--reuse-window', ...targets], {
            cwd: root,
            detached: true,
            stdio: 'ignore',
            shell: process.platform === 'win32',
          });
          c.unref();
        } catch {}
      }
    }
  }
  return 0;
}

function handlePromptGuard(root, cfg) {
  const plansDir = cfg.plansDir || 'docs/plans';
  const curBranch = gitOut(root, ['rev-parse', '--abbrev-ref', 'HEAD']) || 'unknown';
  const protectedBranches = cfg.protectedBranches || ['main', 'master', 'develop'];
  const active = resolveBranchScopedPlans(listActivePlans(root, plansDir), curBranch);
  if (protectedBranches.includes(curBranch) || !active.length) {
    console.log(
      `[adw] No active in-progress plan on "${curBranch}" — do NOT edit code until a plan is approved (offer grill-me / grill-me-list / continue first).\n` +
        `[adw] Response style: answer-first GFM, clickable file:// basename links, clarify before guessing, no filler.`,
    );
  } else {
    console.log(
      `[adw] Active plan: ${active[0].rel} (${curBranch}) — use tick/defer (never hand-edit checkboxes) and follow response-style.`,
    );
  }
  return 0;
}

const args = process.argv.slice(2);
const clientArgIndex = args.indexOf('--client');
const hookClient = clientArgIndex >= 0 ? String(args[clientArgIndex + 1] || '').toLowerCase() : '';
const mode = (args.find((a) => !a.startsWith('--')) || '').toLowerCase();
const strict = args.includes('--strict');

function isCodexRuntimeHook() {
  if (hookClient === 'codex' || hookClient === 'claude') return hookClient === 'codex';
  if (process.env.CLAUDE_CODE) return false;
  return Boolean(process.env.CODEX_THREAD_ID) || process.env.ADW_CLIENT?.toLowerCase() === 'codex';
}

if (!['pre-tool', 'post-tool', 'stop', 'session-start', 'prompt-guard'].includes(mode)) {
  console.error(
    'usage: node scripts/hooks/adw-hook.mjs <pre-tool|post-tool|stop|session-start|prompt-guard> [--strict]',
  );
  process.exit(1);
}

const root = resolveRepoRoot();
if (!existsSync(join(root, 'scripts', 'ticket.config.json'))) {
  if (mode === 'session-start') process.exit(handleSessionStart(root, {}));
  process.exit(0);
}

const cfg = readConfig(root);
const rawStdin = readStdinText().trim();
let payload = {};
if (rawStdin) {
  try {
    payload = JSON.parse(rawStdin);
  } catch (err) {
    const reason = `malformed JSON stdin (${err.message})`;
    console.error(`[adw-hook] warning: ${reason}`);
    if (strict) recordHookBlock(root, mode, 'malformed JSON stdin');
    process.exit(strict ? 2 : 0);
  }
}

let code = 0;
if (mode === 'pre-tool') code = handlePreTool(root, cfg, payload);
else if (mode === 'post-tool') code = handlePostTool(root, cfg, payload, strict);
else if (mode === 'stop') code = handleStop(root, cfg);
else if (mode === 'session-start') code = handleSessionStart(root, cfg);
else if (mode === 'prompt-guard') code = handlePromptGuard(root, cfg);

process.exit(code);
