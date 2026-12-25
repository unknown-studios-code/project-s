// The record of a /start-task run: its tasks, what each still has to pass, and what was decided on the way. It outlives a
// compaction or a resumed session, and the Stop hook reads it to keep a run from ending early.
import { existsSync, mkdirSync, readFileSync, renameSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { hashWork } from '../playtest/builds.mjs';
import { projectRoot } from '../unity/_lib.mjs';

export const recordFile = join(projectRoot, 'Library/StartTask/run.json');

// What every task passes, in the order a run reaches it. A gate about the work holds only for the exact work it was passed
// with: a change to the code opens it again, until the merge closes the task.
export const gates = [
  { name: 'planned', isAboutWork: false, asks: 'the GDD and the related tasks are updated, and every criterion has a proof in the game' },
  { name: 'fails-first', isAboutWork: false, asks: 'the new scenario or test failed before the code existed' },
  { name: 'checks', isAboutWork: true, asks: 'npm run check and both test suites pass' },
  { name: 'verified', isAboutWork: true, asks: 'the verifier played it and confirmed every criterion' },
  { name: 'architecture', isAboutWork: true, asks: 'the architecture reviewer said OK' },
  { name: 'reviewed', isAboutWork: true, asks: 'the bug review has no finding left' },
  { name: 'playtest', isAboutWork: true, asks: 'every judged scenario passed over three runs' },
  { name: 'merged', isAboutWork: false, asks: 'GitHub reports the pull request as merged' },
  { name: 'notion', isAboutWork: false, asks: 'the pages are Done, read back' },
];

export function readRecord() {
  return existsSync(recordFile) ? JSON.parse(readFileSync(recordFile, 'utf8')) : null;
}

export function writeRecord(record) {
  mkdirSync(dirname(recordFile), { recursive: true });
  // Written beside it first, so that a run cut short here never leaves half a record.
  writeFileSync(`${recordFile}.new`, `${JSON.stringify(record, null, 2)}\n`);
  renameSync(`${recordFile}.new`, recordFile);
}

/** The gates a task has not passed, or passed with other work than the project holds now. */
export function openGates(task, work) {
  const isMerged = Boolean(task.passed.merged);
  return gates.filter(({ name, isAboutWork }) => {
    const pass = task.passed[name];
    return !pass || (isAboutWork && !isMerged && pass.work !== work);
  });
}

/** Whether nothing about a task is open any more. A merged task's work gates stay passed, so this needs no hash. */
export const isDelivered = (task) => Boolean(task.passed.merged) && openGates(task, '').length === 0;

/** What keeps a run from ending, a line for each task: nothing when it may. A parked task waits for the developer. */
export function findOpenWork(record) {
  if (!record || record.status !== 'running') {
    return [];
  }
  const work = hashWork();
  const tasks = Object.entries(record.tasks).filter(([, task]) => !task.question);
  const open = tasks.map(([id, task]) => ({ id, open: openGates(task, work) })).filter((task) => task.open.length > 0);
  if (open.length === 0) {
    // Only a run with nothing parked has to be finished: a parked task picks it up again.
    return Object.values(record.tasks).some(({ question }) => question) ? [] : ['every task is delivered: npm run task:record -- finish, then report'];
  }
  return open.map((task) => `${task.id}: ${task.open.map(({ name }) => name).join(', ')}. Next: ${task.open[0].asks}`);
}
